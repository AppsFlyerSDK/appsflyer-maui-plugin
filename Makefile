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
export PATH := $(if $(DOTNET_ROOT),$(DOTNET_ROOT):)$(ANDROID_HOME)/platform-tools:$(ANDROID_HOME)/emulator:$(PATH)
CONFIGURATION ?= Debug
SLN := AppsFlyer.Maui.sln
FEED := artifacts/local-feed
TESTAPP := samples/AppsFlyerTestApp/AppsFlyer.Maui.Samples.AppsFlyerTestApp.csproj
GRADLE := ./gradlew
TEST_RESULTS := tests/AppsFlyer.Maui.Tests/TestResults
ANDROID_APP_ID := com.appsflyer.xamarinsample
IOS_APP_ID := com.appsflyer.Sample-NuGet-Xamarin
AVD ?= Medium_Phone_API_36.1
ANDROID_APK := samples/AppsFlyerTestApp/bin/$(CONFIGURATION)/net10.0-android/$(ANDROID_APP_ID)-Signed.apk
IOS_APP := samples/AppsFlyerTestApp/bin/$(CONFIGURATION)/net10.0-ios26.0/iossimulator-arm64/AppsFlyer.Maui.Samples.AppsFlyerTestApp.app
IOS_BOOTED_UDID := xcrun simctl list devices booted | sed -n 's/.*(\([A-F0-9-]*\)).*Booted.*/\1/p' | head -1
SMOKE_TIMEOUT ?= 180
SMOKE_LOGS := artifacts/smoke
# Expects $$log; waits for the in-app RESULT marker, prints only AF_SMOKE lines, fails unless PASS.
SMOKE_WAIT = for _ in $$(seq 1 $(SMOKE_TIMEOUT)); do grep -q 'AF_SMOKE RESULT=' "$$log" && break; sleep 1; done; \
	grep -o 'AF_SMOKE .*' "$$log" | tr -d '\r' || true; \
	grep -q 'AF_SMOKE RESULT=PASS' "$$log" || { echo "Smoke failed or no RESULT within $(SMOKE_TIMEOUT)s (full log: $$log)"; exit 1; }
# Local tool from .config/dotnet-tools.json (pinned); restore before use.
ROSLYNATOR := $(DOTNET) tool run roslynator
# Ubuntu CI has no android/ios workloads; AppsFlyer.Maui.csproj honors AFCiNet10.
CI_PROPS := -p:AFCiNet10=true
ROSLYNATOR_IGNORE := CA1859 CA1861 CA1873 CA2016 CA1822 SYSLIB1045 RCS1110 RCS1163 RCS1021

.PHONY: help restore build test pack sample-android sample-ios \
	android-device ios-sim run-android run-ios smoke-android smoke-ios clean update-schema \
	alinter ci ci-lint ci-build ci-test

help: ## Show this help menu
	@grep -E '^[a-zA-Z0-9_-]+:.*?## .*$$' $(MAKEFILE_LIST) | sort | awk 'BEGIN {FS = ":.*?## "}; {printf "\033[36m%-20s\033[0m %s\n", $$1, $$2}'

restore: ## Restore the solution
	$(DOTNET) restore $(SLN)

build: ## Build the solution (CONFIGURATION=Debug by default; pass CONFIGURATION=Release)
	$(DOTNET) build $(SLN) -c $(CONFIGURATION)

test: ## Run Android shim JVM tests and C# tests with coverage (results in tests/AppsFlyer.Maui.Tests/TestResults)
	cd native/android && $(GRADLE) :shim:testDebugUnitTest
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
	$(DOTNET) pack src/AppsFlyer.Maui.Bindings.iOS/AppsFlyer.Maui.Bindings.iOS.csproj -c Release -o $(FEED)
	$(DOTNET) pack src/AppsFlyer.Maui.Bindings.Android/AppsFlyer.Maui.Bindings.Android.csproj -c Release -o $(FEED)
	$(DOTNET) pack src/AppsFlyer.Maui/AppsFlyer.Maui.csproj -c Release -o $(FEED)
	rm -rf artifacts/packproof && mkdir -p artifacts/packproof
	echo '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup><ItemGroup><PackageReference Include="AppsFlyer.Maui" Version="$$(Version)" /></ItemGroup></Project>' > artifacts/packproof/PackProof.csproj
	$(DOTNET) restore artifacts/packproof --packages artifacts/packproof/packages -s $(FEED) -s https://api.nuget.org/v3/index.json
	$(DOTNET) build artifacts/packproof --no-restore

sample-android: ## Build AppsFlyerTestApp for Android (embedded assemblies)
	@test -f .env || { echo 'Missing .env; copy .env.example to .env'; exit 1; }
	$(DOTNET) build $(TESTAPP) -f net10.0-android -c $(CONFIGURATION)

sample-ios: ## Build AppsFlyerTestApp for iOS simulator (net10.0-ios26.0)
	@test -f .env || { echo 'Missing .env; copy .env.example to .env'; exit 1; }
	$(DOTNET) build $(TESTAPP) -f net10.0-ios26.0 -c $(CONFIGURATION)

android-device: ## Boot AVD $(AVD) unless an emulator is already running
	@if ! adb devices | grep -qE 'emulator-[0-9]+\s+device'; then \
		echo "Starting AVD $(AVD)..."; \
		nohup $(ANDROID_HOME)/emulator/emulator -avd $(AVD) -no-audio -no-snapshot-load >/tmp/maui-avd.log 2>&1 & \
		for i in $$(seq 1 90); do \
			boot=$$(adb shell getprop sys.boot_completed 2>/dev/null | tr -d '\r'); \
			[ "$$boot" = "1" ] && break; \
			sleep 2; \
		done; \
		boot=$$(adb shell getprop sys.boot_completed 2>/dev/null | tr -d '\r'); \
		[ "$$boot" = "1" ] || { echo "Emulator did not boot; see /tmp/maui-avd.log"; exit 1; }; \
	fi

ios-sim: ## Boot the first available iPhone simulator unless one is already booted
	@if [ -z "$$($(IOS_BOOTED_UDID))" ]; then \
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
	@UDID=$$($(IOS_BOOTED_UDID)); \
	test -d "$(IOS_APP)" || { echo "Missing $(IOS_APP)"; exit 1; }; \
	xcrun simctl install "$$UDID" "$(IOS_APP)"; \
	xcrun simctl launch --console-pty "$$UDID" $(IOS_APP_ID) || xcrun simctl launch "$$UDID" $(IOS_APP_ID)

smoke-android: $(if $(SKIP_BUILD),,sample-android) android-device ## Smoke test on Android: Init, GetSdkVersion, one SDK event (SKIP_BUILD=1 reuses the APK)
	@test -f "$(ANDROID_APK)" || { echo "Missing $(ANDROID_APK); run make sample-android"; exit 1; }
	adb install -r "$(ANDROID_APK)" >/dev/null
	adb shell am force-stop $(ANDROID_APP_ID) || true
	@mkdir -p $(SMOKE_LOGS); log=$(SMOKE_LOGS)/android.log; \
	adb logcat -c || true; \
	adb logcat -v raw -s AFTestApp:I >"$$log" 2>&1 & logcat_pid=$$!; \
	trap 'kill $$logcat_pid 2>/dev/null || true; adb shell am force-stop $(ANDROID_APP_ID) || true' EXIT; \
	COMPONENT=$$(adb shell cmd package resolve-activity --brief $(ANDROID_APP_ID) | tail -n 1 | tr -d '\r'); \
	adb shell am start -W -n "$$COMPONENT" --es af_smoke 1 >/dev/null; \
	$(SMOKE_WAIT)

smoke-ios: $(if $(SKIP_BUILD),,sample-ios) ios-sim ## Smoke test on iOS simulator: Init, GetSdkVersion, one SDK event (SKIP_BUILD=1 reuses the .app)
	@test -d "$(IOS_APP)" || { echo "Missing $(IOS_APP); run make sample-ios"; exit 1; }
	@UDID=$$($(IOS_BOOTED_UDID)); \
	mkdir -p $(SMOKE_LOGS); log=$(SMOKE_LOGS)/ios.log; rm -f "$$log" "$(SMOKE_LOGS)/ios-stderr.log"; \
	xcrun simctl install "$$UDID" "$(IOS_APP)"; \
	trap 'xcrun simctl terminate "$$UDID" $(IOS_APP_ID) >/dev/null 2>&1 || true' EXIT; \
	SIMCTL_CHILD_AF_SMOKE=1 xcrun simctl launch --terminate-running-process \
		--stdout="$(CURDIR)/$$log" --stderr="$(CURDIR)/$(SMOKE_LOGS)/ios-stderr.log" "$$UDID" $(IOS_APP_ID) >/dev/null; \
	$(SMOKE_WAIT)

update-schema: ## Pull the RPC schema into schema/ (the next build regenerates RpcMap; run make test after)
	@bash tools/RpcCodegen/update-schema.sh

alinter: ## Lint C# with Roslynator style + sample (pinned via .config/dotnet-tools.json; https://github.com/dotnet/roslynator)
	$(DOTNET) tool restore
	$(DOTNET) restore $(SLN)
	# ignore-compiler-diagnostics: multi-TFM + bindings confuse Roslynator's compile; make build already owns CS*.
	# ignored-diagnostics: CA perf / GeneratedRegex / lifecycle unused params / binding-obj namespace noise.
	$(ROSLYNATOR) analyze $(SLN) \
		--exclude '**/Generated/**' '**/obj/**' \
		--ignore-compiler-diagnostics \
		--ignored-diagnostics $(ROSLYNATOR_IGNORE) \
		--severity-level info

# Branch CI without Android/iOS SDKs (GH runs these as three parallel jobs).
ci-lint: ## CI lint: Roslynator on net10.0 projects
	$(DOTNET) tool restore
	$(DOTNET) restore tests/AppsFlyer.Maui.Tests/AppsFlyer.Maui.Tests.csproj $(CI_PROPS)
	$(ROSLYNATOR) analyze \
		src/AppsFlyer.Maui/AppsFlyer.Maui.csproj \
		tests/AppsFlyer.Maui.Tests/AppsFlyer.Maui.Tests.csproj \
		tools/RpcCodegen/RpcCodegen.csproj \
		--properties TargetFramework=net10.0 AFCiNet10=true \
		--exclude '**/Generated/**' '**/obj/**' \
		--ignore-compiler-diagnostics \
		--ignored-diagnostics $(ROSLYNATOR_IGNORE) \
		--severity-level info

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
