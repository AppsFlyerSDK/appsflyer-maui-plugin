SHELL := /usr/bin/env bash
.SHELLFLAGS := -euo pipefail -c
.DEFAULT_GOAL := help

# Force user-local SDK (ambient DOTNET/DOTNET_ROOT often point at /usr/local/share/dotnet with SDK 9 only).
ifneq ($(wildcard $(HOME)/.dotnet/dotnet),)
export DOTNET_ROOT := $(HOME)/.dotnet
DOTNET := $(DOTNET_ROOT)/dotnet
else
$(info ~/.dotnet/dotnet not found; falling back to PATH)
DOTNET := dotnet
endif
export ANDROID_HOME ?= $(HOME)/Library/Android/sdk
# Stable Gradle cache (avoids cold AGP caches when agents/sandbox use a temp home).
export GRADLE_USER_HOME ?= $(HOME)/.gradle
export PATH := $(if $(DOTNET_ROOT),$(DOTNET_ROOT):)$(ANDROID_HOME)/platform-tools:$(ANDROID_HOME)/emulator:$(PATH)
CONFIGURATION ?= Debug
SLN := AppsFlyer.Maui.sln
FEED := artifacts/local-feed
TESTAPP := samples/AppsFlyerTestApp/AppsFlyer.Maui.Samples.AppsFlyerTestApp.csproj
QA_APP := samples/AppsFlyer.Maui.QA/AppsFlyer.Maui.QA.csproj
TEST_RESULTS := tests/AppsFlyer.Maui.Tests/TestResults
ANDROID_APP_ID := com.appsflyer.xamarinsample
IOS_APP_ID := com.appsflyer.Sample-NuGet-Xamarin
AVD ?= Medium_Phone_API_36.1
ANDROID_APK := samples/AppsFlyerTestApp/bin/$(CONFIGURATION)/net10.0-android/$(ANDROID_APP_ID)-Signed.apk
IOS_APP := samples/AppsFlyerTestApp/bin/$(CONFIGURATION)/net10.0-ios26.0/iossimulator-arm64/AppsFlyer.Maui.Samples.AppsFlyerTestApp.app
SMOKE_TIMEOUT ?= 180
SMOKE_LOGS := artifacts/smoke
# true (default): pack assemblies into APK for adb install / e2e. false: faster IDE-style Debug (not for raw adb).
EMBED_ASSEMBLIES ?= true
export EMBED_ASSEMBLIES
ANDROID_BUILD_PROPS := -p:EmbedAssembliesIntoApk=$(EMBED_ASSEMBLIES)
# Expects $$log; waits for RESULT, rewrites $$log to AF_SMOKE lines only, fails unless PASS.
SMOKE_WAIT = for _ in $$(seq 1 $(SMOKE_TIMEOUT)); do grep -q 'AF_SMOKE RESULT=' "$$log" && break; sleep 1; done; \
	(grep -o 'AF_SMOKE .*' "$$log" || true) | tr -d '\r' | tee "$$log.tmp"; mv "$$log.tmp" "$$log"; \
	grep -q 'AF_SMOKE RESULT=PASS' "$$log" || { echo "Smoke failed or no RESULT within $(SMOKE_TIMEOUT)s (log: $$log)"; exit 1; }
# Source .env for AF_* (iOS: SIMCTL_CHILD_*; Android: SampleEnv).
SMOKE_LOAD_ENV = test -f .env || { echo 'Missing .env; copy .env.example to .env'; exit 1; }; set -a; . ./.env; set +a
# QA E2E: Makefile owns rebuild-vs-skip via source fingerprint (FORCE_BUILD=1 / SKIP_BUILD=1 override).
E2E_PLAN ?= .af-e2e/test-plan.json
E2E_STAMP_DIR := artifacts/e2e
E2E_QA_APK := samples/AppsFlyer.Maui.QA/bin/$(CONFIGURATION)/net10.0-android/com.appsflyer.engagement-Signed.apk
E2E_QA_IOS_APP := samples/AppsFlyer.Maui.QA/bin/$(CONFIGURATION)/net10.0-ios26.0/iossimulator-arm64/AppsFlyer.Maui.QA.app
# Runner never --build: we build above when the fingerprint changes.
E2E_RUN = $(SMOKE_LOAD_ENV); bash scripts/af-scenario-runner.sh --plan $(E2E_PLAN) --platform
# Fingerprint QA + plugin sources (skips bin/obj). $$$$ → shell $$E2E_BINDINGS after make expansion.
E2E_FP = { \
	find samples/AppsFlyer.Maui.QA samples/shared src/AppsFlyer.Maui $$$$E2E_BINDINGS \
		\( -path '*/bin/*' -o -path '*/obj/*' \) -prune -o \
		-type f \( -name '*.cs' -o -name '*.csproj' -o -name '*.targets' -o -name '*.props' \
			-o -name '*.xml' -o -name '*.plist' -o -name '*.svg' -o -name '*.json' \) -print; \
	printf '%s\n' .af-e2e/test-plan.json; \
	test -f samples/AppsFlyer.Maui.QA/.env && printf '%s\n' samples/AppsFlyer.Maui.QA/.env; \
	test -f .env && printf '%s\n' .env; \
	} | LC_ALL=C sort -u | xargs shasum 2>/dev/null; printf 'EMBED=%s CFG=%s\n' "$(EMBED_ASSEMBLIES)" "$(CONFIGURATION)"
# Local tool from .config/dotnet-tools.json (pinned); restore before use.
ROSLYNATOR := $(DOTNET) tool run roslynator
# Ubuntu CI has no android/ios workloads; AppsFlyer.Maui.csproj honors AFCiNet10.
CI_PROPS := -p:AFCiNet10=true
ROSLYNATOR_IGNORE := CA1859 CA1861 CA1873 CA2016 CA1822 SYSLIB1045 RCS1110 RCS1163 RCS1021
ROSLYNATOR_FLAGS := --exclude '**/Generated/**' '**/obj/**' --ignore-compiler-diagnostics --ignored-diagnostics $(ROSLYNATOR_IGNORE) --severity-level info

.PHONY: help build test pack sample-android sample-ios \
	android-device ios-sim run-android run-ios smoke-android smoke-ios e2e-android e2e-ios e2e-all \
	clean update-schema alinter ci ci-lint ci-build ci-test

help: ## Show this help menu
	@grep -E '^[a-zA-Z0-9_-]+:.*?## .*$$' $(MAKEFILE_LIST) | sort | awk 'BEGIN {FS = ":.*?## "}; {printf "\033[36m%-20s\033[0m %s\n", $$1, $$2}'

build: ## Build the solution (CONFIGURATION=Debug by default; pass CONFIGURATION=Release)
	$(DOTNET) build $(SLN) -c $(CONFIGURATION)

test: ## Run Android shim JVM tests and C# tests with coverage (results in tests/AppsFlyer.Maui.Tests/TestResults)
	cd native/android && ./gradlew :shim:testDebugUnitTest
	rm -rf $(TEST_RESULTS)
	$(DOTNET) test tests/AppsFlyer.Maui.Tests \
		--configuration Release \
		--logger "trx;LogFileName=test-results.trx" \
		--results-directory $(TEST_RESULTS) \
		--collect:"XPlat Code Coverage" \
		--settings tests/AppsFlyer.Maui.Tests/coverage.runsettings \
		--verbosity normal

pack: ## Pack Maui + bindings into artifacts/local-feed, then prove AppsFlyer.Maui restores from it (net10.0)
	rm -rf $(FEED) && mkdir -p $(FEED)
	for p in AppsFlyer.Maui.Bindings.iOS AppsFlyer.Maui.Bindings.Android AppsFlyer.Maui; do $(DOTNET) pack src/$$p/$$p.csproj -c Release -o $(FEED); done
	rm -rf artifacts/packproof && mkdir -p artifacts/packproof
	echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup><ItemGroup><PackageReference Include="AppsFlyer.Maui" Version="$$(Version)" /></ItemGroup></Project>' > artifacts/packproof/PackProof.csproj
	$(DOTNET) build artifacts/packproof --packages artifacts/packproof/packages -s $(FEED) -s https://api.nuget.org/v3/index.json

sample-android: ## Build AppsFlyerTestApp for Android (EMBED_ASSEMBLIES=true|false, default true)
	$(DOTNET) build $(TESTAPP) -f net10.0-android -c $(CONFIGURATION) $(ANDROID_BUILD_PROPS)

sample-ios: ## Build AppsFlyerTestApp for iOS simulator (net10.0-ios26.0)
	$(DOTNET) build $(TESTAPP) -f net10.0-ios26.0 -c $(CONFIGURATION)

android-device: ## Boot AVD $(AVD) unless an emulator is already running
	@if ! adb devices | grep -qE 'emulator-[0-9]+\s+device'; then \
		echo "Starting AVD $(AVD)..."; \
		nohup $(ANDROID_HOME)/emulator/emulator -avd $(AVD) -no-audio -no-snapshot-load >/tmp/maui-avd.log 2>&1 & \
		for i in $$(seq 1 90); do \
			boot=$$(adb shell getprop sys.boot_completed 2>/dev/null | tr -d '\r'); \
			[ "$$boot" = "1" ] && exit 0; \
			sleep 2; \
		done; \
		echo "Emulator did not boot; see /tmp/maui-avd.log"; exit 1; \
	fi

ios-sim: ## Boot the first available iPhone simulator unless one is already booted
	@if ! xcrun simctl list devices booted | grep -q '(Booted)'; then \
		UDID=$$(xcrun simctl list devices available | sed -n 's/.*iPhone[^(]*(\([A-F0-9-]*\)).*/\1/p' | head -1); \
		[ -n "$$UDID" ] || { echo "No iOS simulator found"; exit 1; }; \
		echo "Booting simulator $$UDID..."; \
		xcrun simctl boot "$$UDID" || true; \
		open -a Simulator || true; \
		xcrun simctl bootstatus "$$UDID" -b; \
	fi

run-android: sample-android android-device ## Build, install, and launch AppsFlyerTestApp on an Android emulator
	adb install -r "$(ANDROID_APK)"
	adb shell am force-stop $(ANDROID_APP_ID) || true
	COMPONENT=$$(adb shell cmd package resolve-activity --brief $(ANDROID_APP_ID) | tail -n 1); \
		adb shell am start -W -n "$$COMPONENT"
	@echo "Watch logs: adb logcat -s AFTestApp:I DOTNET:I"

run-ios: sample-ios ios-sim ## Build, install, and launch AppsFlyerTestApp on a booted iOS simulator
	@test -d "$(IOS_APP)" || { echo "Missing $(IOS_APP)"; exit 1; }
	xcrun simctl install booted "$(IOS_APP)"
	xcrun simctl launch --console-pty booted $(IOS_APP_ID) || xcrun simctl launch booted $(IOS_APP_ID)

smoke-android: $(if $(SKIP_BUILD),,sample-android) android-device ## Smoke test on Android: Init, GetSdkVersion, one SDK event (SKIP_BUILD=1 reuses the APK)
	@$(SMOKE_LOAD_ENV); \
	test -f "$(ANDROID_APK)" || { echo "Missing $(ANDROID_APK); run make sample-android"; exit 1; }; \
	adb install -r "$(ANDROID_APK)" >/dev/null; \
	adb shell am force-stop $(ANDROID_APP_ID) || true; \
	mkdir -p $(SMOKE_LOGS); log=$(SMOKE_LOGS)/android.log; rm -f "$$log"; \
	adb logcat -c || true; \
	adb logcat -v raw -s AFTestApp:I >"$$log" 2>&1 & logcat_pid=$$!; \
	trap 'kill $$logcat_pid 2>/dev/null || true; adb shell am force-stop $(ANDROID_APP_ID) || true' EXIT; \
	COMPONENT=$$(adb shell cmd package resolve-activity --brief $(ANDROID_APP_ID) | tail -n 1 | tr -d '\r'); \
	adb shell am start -W -n "$$COMPONENT" --es af_smoke 1 >/dev/null; \
	$(SMOKE_WAIT)

smoke-ios: $(if $(SKIP_BUILD),,sample-ios) ios-sim ## Smoke test on iOS simulator: Init, GetSdkVersion, one SDK event (SKIP_BUILD=1 reuses the .app)
	@$(SMOKE_LOAD_ENV); \
	test -d "$(IOS_APP)" || { echo "Missing $(IOS_APP); run make sample-ios"; exit 1; }; \
	mkdir -p $(SMOKE_LOGS); log=$(SMOKE_LOGS)/ios.log; rm -f "$$log"; \
	xcrun simctl install booted "$(IOS_APP)"; \
	trap 'xcrun simctl terminate booted $(IOS_APP_ID) >/dev/null 2>&1 || true' EXIT; \
	SIMCTL_CHILD_AF_SMOKE=1 \
	SIMCTL_CHILD_AF_DEV_KEY="$$AF_DEV_KEY" \
	SIMCTL_CHILD_AF_APPLE_APP_ID="$$AF_APPLE_APP_ID" \
	xcrun simctl launch --terminate-running-process \
		--stdout="$(CURDIR)/$$log" --stderr="$(CURDIR)/$$log" booted $(IOS_APP_ID) >/dev/null; \
	$(SMOKE_WAIT)

e2e-android: android-device ## E2E QA on Android (auto-skip rebuild if sources unchanged; FORCE_BUILD=1 / SKIP_BUILD=1)
	@mkdir -p $(E2E_STAMP_DIR); \
	E2E_BINDINGS=src/AppsFlyer.Maui.Bindings.Android; \
	fp=$$({ $(E2E_FP); } | shasum | awk '{print $$1}'); \
	stamp=$(E2E_STAMP_DIR)/android.fp; \
	apk="$(E2E_QA_APK)"; \
	need=1; \
	if [ -n "$(SKIP_BUILD)" ]; then need=0; \
	elif [ -n "$(FORCE_BUILD)" ]; then need=1; \
	elif [ -f "$$apk" ] && [ -f "$$stamp" ] && [ "$$fp" = "$$(cat "$$stamp")" ]; then need=0; \
	fi; \
	if [ "$$need" = 1 ]; then \
		echo "e2e-android: build (EMBED_ASSEMBLIES=$(EMBED_ASSEMBLIES); FORCE_BUILD=$(if $(FORCE_BUILD),1,0))"; \
		$(DOTNET) build $(QA_APP) -f net10.0-android -c $(CONFIGURATION) $(ANDROID_BUILD_PROPS); \
		echo "$$fp" > "$$stamp"; \
	else \
		echo "e2e-android: sources unchanged → skip build (FORCE_BUILD=1 to rebuild)"; \
	fi
	@$(E2E_RUN) android

e2e-ios: ios-sim ## E2E QA on iOS (auto-skip rebuild if sources unchanged; FORCE_BUILD=1 / SKIP_BUILD=1)
	@mkdir -p $(E2E_STAMP_DIR); \
	E2E_BINDINGS=src/AppsFlyer.Maui.Bindings.iOS; \
	fp=$$({ $(E2E_FP); } | shasum | awk '{print $$1}'); \
	stamp=$(E2E_STAMP_DIR)/ios.fp; \
	app="$(E2E_QA_IOS_APP)"; \
	need=1; \
	if [ -n "$(SKIP_BUILD)" ]; then need=0; \
	elif [ -n "$(FORCE_BUILD)" ]; then need=1; \
	elif [ -d "$$app" ] && [ -f "$$stamp" ] && [ "$$fp" = "$$(cat "$$stamp")" ]; then need=0; \
	fi; \
	if [ "$$need" = 1 ]; then \
		echo "e2e-ios: build (FORCE_BUILD=$(if $(FORCE_BUILD),1,0))"; \
		$(DOTNET) build $(QA_APP) -f net10.0-ios26.0 -c $(CONFIGURATION); \
		echo "$$fp" > "$$stamp"; \
	else \
		echo "e2e-ios: sources unchanged → skip build (FORCE_BUILD=1 to rebuild)"; \
	fi
	@$(E2E_RUN) ios

e2e-all: e2e-android ## E2E on Android, then iOS (serial even with -j; both builds share obj/)
	@$(MAKE) --no-print-directory e2e-ios

update-schema: ## Pull the RPC schema into schema/ (the next build regenerates RpcMap; run make test after)
	@bash tools/RpcCodegen/update-schema.sh

# ignore-compiler-diagnostics: multi-TFM + bindings confuse Roslynator's compile; make build already owns CS*.
# ignored-diagnostics: CA perf / GeneratedRegex / lifecycle unused params / binding-obj namespace noise.
alinter: ## Lint C# with Roslynator style + sample (pinned via .config/dotnet-tools.json; https://github.com/dotnet/roslynator)
	$(DOTNET) tool restore
	$(DOTNET) restore $(SLN)
	$(ROSLYNATOR) analyze $(SLN) $(ROSLYNATOR_FLAGS)

# Branch CI without Android/iOS SDKs (GH runs these as three parallel jobs).
ci-lint: ## CI lint: Roslynator on net10.0 projects
	$(DOTNET) tool restore
	$(DOTNET) restore tests/AppsFlyer.Maui.Tests/AppsFlyer.Maui.Tests.csproj $(CI_PROPS)
	$(ROSLYNATOR) analyze \
		src/AppsFlyer.Maui/AppsFlyer.Maui.csproj \
		tests/AppsFlyer.Maui.Tests/AppsFlyer.Maui.Tests.csproj \
		tools/RpcCodegen/RpcCodegen.csproj \
		--properties TargetFramework=net10.0 AFCiNet10=true \
		$(ROSLYNATOR_FLAGS)

ci-build: ## CI build: AppsFlyer.Maui + RpcCodegen (net10.0 only; no platform workloads)
	$(DOTNET) build src/AppsFlyer.Maui/AppsFlyer.Maui.csproj -c Release $(CI_PROPS)
	$(DOTNET) build tools/RpcCodegen/RpcCodegen.csproj -c Release $(CI_PROPS)

ci-test: ## CI test: C# unit tests (TRX under artifacts/test)
	rm -rf artifacts/test
	$(DOTNET) test tests/AppsFlyer.Maui.Tests \
		-c Release \
		--verbosity minimal \
		--logger "trx;LogFileName=test-results.trx" \
		--results-directory artifacts/test \
		$(CI_PROPS)

ci: ci-lint ci-build ci-test ## Local: lint, build, and test (net10.0)

clean: ## Remove bin, obj, and pack artifacts
	rm -rf artifacts
	find . -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} +
