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
export PATH := $(DOTNET_ROOT):$(HOME)/Library/Android/sdk/platform-tools:$(HOME)/Library/Android/sdk/emulator:$(PATH)
export ANDROID_HOME ?= $(HOME)/Library/Android/sdk
CONFIGURATION ?= Debug
SLN := AppsFlyer.Maui.sln
FEED := artifacts/local-feed
TESTAPP := samples/AppsFlyerTestApp/AppsFlyer.Maui.Samples.AppsFlyerTestApp.csproj
PACKPROOF := samples/PackProof/PackProof.csproj
GRADLE := ./gradlew
APP_ID := com.appsflyer.maui.sample.testapp
AVD ?= Medium_Phone_API_36.1
ANDROID_APK := samples/AppsFlyerTestApp/bin/$(CONFIGURATION)/net10.0-android/$(APP_ID)-Signed.apk
IOS_APP := samples/AppsFlyerTestApp/bin/$(CONFIGURATION)/net10.0-ios26.0/iossimulator-arm64/AppsFlyer.Maui.Samples.AppsFlyerTestApp.app

.PHONY: help restore build build-release test pack sample-android sample-ios packproof \
	run-android run-ios clean update-schema

help: ## Show this help menu
	@grep -E '^[a-zA-Z0-9_-]+:.*?## .*$$' $(MAKEFILE_LIST) | sort | awk 'BEGIN {FS = ":.*?## "}; {printf "\033[36m%-20s\033[0m %s\n", $$1, $$2}'

restore: ## Restore the solution
	$(DOTNET) restore $(SLN)

build: ## Build the solution (Debug)
	$(DOTNET) build $(SLN) -c $(CONFIGURATION)

build-release: ## Build the solution (Release)
	$(DOTNET) build $(SLN) -c Release

test: ## Run Android shim JVM unit tests
	cd native/android && $(GRADLE) :shim:testDebugUnitTest

pack: ## Pack Maui + bindings into artifacts/local-feed
	mkdir -p $(FEED)
	$(DOTNET) pack src/AppsFlyer.Maui.Bindings.iOS/AppsFlyer.Maui.Bindings.iOS.csproj -c Release -o $(FEED)
	$(DOTNET) pack src/AppsFlyer.Maui.Bindings.Android/AppsFlyer.Maui.Bindings.Android.csproj -c Release -o $(FEED)
	$(DOTNET) pack src/AppsFlyer.Maui/AppsFlyer.Maui.csproj -c Release -o $(FEED)

sample-android: ## Build AppsFlyerTestApp for Android (embedded assemblies)
	@test -f .env || { echo 'Missing .env; copy .env.example to .env'; exit 1; }
	$(DOTNET) build $(TESTAPP) -f net10.0-android -c $(CONFIGURATION) -p:EmbedAssembliesIntoApk=true

sample-ios: ## Build AppsFlyerTestApp for iOS simulator (net10.0-ios26.0)
	@test -f .env || { echo 'Missing .env; copy .env.example to .env'; exit 1; }
	$(DOTNET) build $(TESTAPP) -f net10.0-ios26.0 -c $(CONFIGURATION)

packproof: ## Restore/build PackProof from local feed (net10.0)
	$(DOTNET) restore $(PACKPROOF)
	$(DOTNET) build $(PACKPROOF) -c Release -f net10.0

run-android: sample-android ## Build, install, and launch AppsFlyerTestApp on an Android emulator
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
	adb install -r "$(ANDROID_APK)"
	adb shell am force-stop $(APP_ID) || true
	COMPONENT=$$(adb shell cmd package resolve-activity --brief $(APP_ID) | tail -n 1); \
		adb shell am start -W -n "$$COMPONENT"
	@echo "Watch logs: adb logcat -s AFTestApp:I DOTNET:I"

run-ios: sample-ios ## Build, install, and launch AppsFlyerTestApp on a booted iOS simulator
	@UDID=$$(xcrun simctl list devices booted | sed -n 's/.*(\([A-F0-9-]*\)).*Booted.*/\1/p' | head -1); \
	if [ -z "$$UDID" ]; then \
		UDID=$$(xcrun simctl list devices available | sed -n 's/.*iPhone[^(]*(\([A-F0-9-]*\)).*/\1/p' | head -1); \
		[ -n "$$UDID" ] || { echo "No iOS simulator found"; exit 1; }; \
		echo "Booting simulator $$UDID..."; \
		xcrun simctl boot "$$UDID" || true; \
		open -a Simulator; \
		xcrun simctl bootstatus "$$UDID" -b; \
	fi; \
	test -d "$(IOS_APP)" || { echo "Missing $(IOS_APP)"; exit 1; }; \
	xcrun simctl install "$$UDID" "$(IOS_APP)"; \
	xcrun simctl launch --console-pty "$$UDID" $(APP_ID) || xcrun simctl launch "$$UDID" $(APP_ID)

update-schema: ## Pull RPC schema, run RpcCodegen, build net10.0
	@bash tools/RpcCodegen/update-schema.sh
	$(DOTNET) build src/AppsFlyer.Maui/AppsFlyer.Maui.csproj -c $(CONFIGURATION) -f net10.0

clean: ## Remove bin, obj, and pack artifacts
	rm -rf artifacts
	find . -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} +
