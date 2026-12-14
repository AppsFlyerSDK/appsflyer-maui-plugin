# AppsFlyer .NET MAUI Plugin — Feature Diagrams

Generated from the `depends_on` metadata in each `F-NNN` file. `A --> B` means A depends on B.

## 1. Declared Feature Dependencies

Edges to F-003 (C# to Native JSON-RPC Transport) are omitted for readability: every runtime feature except the build tooling sends its calls through F-003. The full list, including F-003 edges, is in the dependency table below.

```mermaid
flowchart LR
    subgraph cat_sdkCore ["sdkCore"]
        F001["F-001 · SDK Initialization"]:::sdkCore
        F002["F-002 · SDK Start (Launch and Sessions)"]:::sdkCore
        F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
        F004["F-004 · Native-to-C# Event Routing and Replay"]:::sdkCore
        F005["F-005 · Plugin Metadata Reporting (setPluginInfo)"]:::sdkCore
        F006["F-006 · MAUI Host Integration and Lifecycle Queue (UseAppsFlyer)"]:::sdkCore
        F007["F-007 · Stop / Resume SDK"]:::sdkCore
        F008["F-008 · Session-Ready Listener"]:::sdkCore
        F009["F-009 · Native SDK Version Retrieval"]:::sdkCore
        F010["F-010 · Debug Logging and Log Level"]:::sdkCore
        F011["F-011 · Custom Host Configuration"]:::sdkCore
        F012["F-012 · Minimum Time Between Sessions"]:::sdkCore
        F013["F-013 · Android Manual Session Logging"]:::sdkCore
        F014["F-014 · Android Launcher Activity Data Collection"]:::sdkCore
        F015["F-015 · Error Model (AppsFlyerException)"]:::sdkCore
    end
    subgraph cat_privacyAndIdentity ["privacyAndIdentity"]
        F016["F-016 · Customer User ID"]:::privacyAndIdentity
        F017["F-017 · AppsFlyer UID"]:::privacyAndIdentity
        F018["F-018 · Custom Install ID"]:::privacyAndIdentity
        F019["F-019 · TCF Consent Data Collection"]:::privacyAndIdentity
        F020["F-020 · Manual Consent (GDPR / DMA)"]:::privacyAndIdentity
        F021["F-021 · Anonymize User"]:::privacyAndIdentity
        F022["F-022 · User PII (Email, Phone, Name, Facebook Login)"]:::privacyAndIdentity
        F023["F-023 · Advertising ID Opt-Out"]:::privacyAndIdentity
        F024["F-024 · Android Device Identifiers (Android ID, IMEI, OAID)"]:::privacyAndIdentity
        F025["F-025 · Android Network Data Opt-Out"]:::privacyAndIdentity
        F026["F-026 · Android App Set ID Opt-Out"]:::privacyAndIdentity
        F027["F-027 · iOS Device Data Controls (IDFV, Device Name)"]:::privacyAndIdentity
        F028["F-028 · Partner Sharing Filter"]:::privacyAndIdentity
        F029["F-029 · Partner Data"]:::privacyAndIdentity
    end
    subgraph cat_measurement ["measurement"]
        F030["F-030 · In-App Events"]:::measurement
        F031["F-031 · Ad Revenue"]:::measurement
        F032["F-032 · Currency Code"]:::measurement
        F033["F-033 · Additional Custom Data"]:::measurement
        F034["F-034 · Location Logging"]:::measurement
        F035["F-035 · Uninstall Measurement"]:::measurement
        F036["F-036 · Push Notification Measurement"]:::measurement
        F037["F-037 · Android Out-of-Store Source"]:::measurement
        F038["F-038 · Android Preinstall Attribution"]:::measurement
        F039["F-039 · Android Update Flag"]:::measurement
        F040["F-040 · Android App ID Override"]:::measurement
        F041["F-041 · Android Attribution ID"]:::measurement
        F042["F-042 · Apple Ads Attribution Opt-Out"]:::measurement
        F043["F-043 · SKAdNetwork Opt-Out"]:::measurement
        F044["F-044 · iOS Device Language"]:::measurement
    end
    subgraph cat_purchaseValidation ["purchaseValidation"]
        F045["F-045 · Validate and Log In-App Purchase"]:::purchaseValidation
        F046["F-046 · iOS Receipt Validation Sandbox"]:::purchaseValidation
    end
    subgraph cat_deepLinking ["deepLinking"]
        F047["F-047 · Conversion Data (Install Attribution Callback)"]:::deepLinking
        F048["F-048 · Unified Deep Linking (UDL)"]:::deepLinking
        F049["F-049 · iOS URL and User-Activity Forwarding"]:::deepLinking
        F050["F-050 · Manual Deferred Deep Linking"]:::deepLinking
        F051["F-051 · Perform Deep Linking (Manual URL Resolution)"]:::deepLinking
        F052["F-052 · Deep Link Timeout"]:::deepLinking
        F053["F-053 · Resolve Wrapped Deep Link URLs"]:::deepLinking
        F054["F-054 · Append Parameters to Deep Link URLs"]:::deepLinking
        F055["F-055 · Push Notification Deep Link Path"]:::deepLinking
        F056["F-056 · Facebook Deferred App Links"]:::deepLinking
        F057["F-057 · OneLink Custom Domains"]:::deepLinking
        F058["F-058 · App Invite OneLink Template"]:::deepLinking
        F059["F-059 · Invite Link Generation"]:::deepLinking
        F060["F-060 · Invite Logging"]:::deepLinking
        F061["F-061 · Cross-Promotion"]:::deepLinking
    end
    subgraph cat_buildAndPackaging ["buildAndPackaging"]
        F062["F-062 · RPC Schema and Facade Code Generation"]:::buildAndPackaging
        F063["F-063 · Android Binding and Java Shim"]:::buildAndPackaging
        F064["F-064 · iOS Binding and Static XCFrameworks"]:::buildAndPackaging
        F065["F-065 · NuGet Packaging and Release Pipeline"]:::buildAndPackaging
        F066["F-066 · Samples, Smoke and E2E Harness"]:::buildAndPackaging
    end
    F001 --> F005
    F002 --> F001
    F004 --> F003
    F005 --> F003
    F006 --> F001
    F008 --> F004
    F014 --> F001
    F014 --> F006
    F015 --> F003
    F047 --> F004
    F048 --> F004
    F049 --> F001
    F049 --> F006
    F050 --> F048
    F051 --> F048
    F052 --> F048
    F055 --> F036
    F059 --> F058
    F065 --> F063
    F065 --> F064
    F066 --> F001
    F066 --> F002
    classDef sdkCore fill:#4C6EF5,color:#fff
    classDef privacyAndIdentity fill:#12B886,color:#fff
    classDef measurement fill:#E8590C,color:#fff
    classDef purchaseValidation fill:#F59F00,color:#fff
    classDef deepLinking fill:#E64980,color:#fff
    classDef buildAndPackaging fill:#7048E8,color:#fff
```

## 2. Build and First-Launch Workflow

What happens from app startup to the first attributed session, with the features involved.

```mermaid
sequenceDiagram
    participant App as MAUI app
    participant Host as UseAppsFlyer (F-006)
    participant SDK as AppsFlyerSdk
    participant Bridge as RpcBridge (F-003)
    participant Native as Native RPC bridge
    App->>Host: builder.UseAppsFlyer()
    Host->>SDK: register DI singleton + ILogger
    Note over Host: Android OnCreate / iOS FinishedLaunching, OpenUrl, ContinueUserActivity
    Host->>SDK: RunAfterInit(CollectDataFromLauncherActivity / HandleLaunchOptions / HandleOpenUrl) (F-014, F-049)
    Note over SDK: queued until the first successful Init
    App->>SDK: RegisterConversionListener / RegisterDeepLinkListener / RegisterSessionReadyListener (F-047, F-048, F-008)
    SDK->>Bridge: register* RPCs
    App->>SDK: optional pre-start setters (CUID F-016, consent F-020, DisableAutomaticDeferredDeepLink F-050)
    App->>SDK: Init(devKey, appId) (F-001)
    SDK->>Bridge: setPluginInfo("xamarin", version) (F-005)
    Bridge->>Native: setPluginInfo
    SDK->>Bridge: init (Android) / initialize (iOS)
    Bridge->>Native: init
    SDK-->>Host: _initialized set, queued lifecycle RPCs run in order
    App->>SDK: Start() (F-002)
    Bridge->>Native: start
    Native-->>Bridge: onConversionDataSuccess / onDeepLinking / onSessionReady events (F-004)
    Bridge-->>App: ConversionDataReceived / DeepLinkReceived / SessionReady (native callback thread, replay once)
```

Build side: `schema/appsflyer-plugins-rpc-schema.json` → `tools/RpcCodegen` → `src/AppsFlyer.Maui/Generated` (F-062); the Android binding builds the shim AAR and pulls the Maven bridge and SDK (F-063); the iOS binding links the committed static XCFrameworks (F-064); `make pack` and the RC / release workflows publish three NuGet packages (F-065), verified on devices by the sample apps and E2E plans (F-066).

## 3. Dependency Table

| Feature | Depends on | Depended on by |
|---------|------------|----------------|
| F-001 · SDK Initialization | F-003, F-005 | F-002, F-006, F-014, F-049, F-066 |
| F-002 · SDK Start (Launch and Sessions) | F-001, F-003 | F-066 |
| F-003 · C# to Native JSON-RPC Transport | — | F-001, F-002, F-004, F-005, F-007, F-008, F-009, F-010, F-011, F-012, F-013, F-015, F-016, F-017, F-018, F-019, F-020, F-021, F-022, F-023, F-024, F-025, F-026, F-027, F-028, F-029, F-030, F-031, F-032, F-033, F-034, F-035, F-036, F-037, F-038, F-039, F-040, F-041, F-042, F-043, F-044, F-045, F-046, F-047, F-048, F-053, F-054, F-056, F-057, F-058, F-060, F-061 |
| F-004 · Native-to-C# Event Routing and Replay | F-003 | F-008, F-047, F-048 |
| F-005 · Plugin Metadata Reporting (setPluginInfo) | F-003 | F-001 |
| F-006 · MAUI Host Integration and Lifecycle Queue (UseAppsFlyer) | F-001 | F-014, F-049 |
| F-007 · Stop / Resume SDK | F-003 | — |
| F-008 · Session-Ready Listener | F-003, F-004 | — |
| F-009 · Native SDK Version Retrieval | F-003 | — |
| F-010 · Debug Logging and Log Level | F-003 | — |
| F-011 · Custom Host Configuration | F-003 | — |
| F-012 · Minimum Time Between Sessions | F-003 | — |
| F-013 · Android Manual Session Logging | F-003 | — |
| F-014 · Android Launcher Activity Data Collection | F-001, F-006 | — |
| F-015 · Error Model (AppsFlyerException) | F-003 | — |
| F-016 · Customer User ID | F-003 | — |
| F-017 · AppsFlyer UID | F-003 | — |
| F-018 · Custom Install ID | F-003 | — |
| F-019 · TCF Consent Data Collection | F-003 | — |
| F-020 · Manual Consent (GDPR / DMA) | F-003 | — |
| F-021 · Anonymize User | F-003 | — |
| F-022 · User PII (Email, Phone, Name, Facebook Login) | F-003 | — |
| F-023 · Advertising ID Opt-Out | F-003 | — |
| F-024 · Android Device Identifiers (Android ID, IMEI, OAID) | F-003 | — |
| F-025 · Android Network Data Opt-Out | F-003 | — |
| F-026 · Android App Set ID Opt-Out | F-003 | — |
| F-027 · iOS Device Data Controls (IDFV, Device Name) | F-003 | — |
| F-028 · Partner Sharing Filter | F-003 | — |
| F-029 · Partner Data | F-003 | — |
| F-030 · In-App Events | F-003 | — |
| F-031 · Ad Revenue | F-003 | — |
| F-032 · Currency Code | F-003 | — |
| F-033 · Additional Custom Data | F-003 | — |
| F-034 · Location Logging | F-003 | — |
| F-035 · Uninstall Measurement | F-003 | — |
| F-036 · Push Notification Measurement | F-003 | F-055 |
| F-037 · Android Out-of-Store Source | F-003 | — |
| F-038 · Android Preinstall Attribution | F-003 | — |
| F-039 · Android Update Flag | F-003 | — |
| F-040 · Android App ID Override | F-003 | — |
| F-041 · Android Attribution ID | F-003 | — |
| F-042 · Apple Ads Attribution Opt-Out | F-003 | — |
| F-043 · SKAdNetwork Opt-Out | F-003 | — |
| F-044 · iOS Device Language | F-003 | — |
| F-045 · Validate and Log In-App Purchase | F-003 | — |
| F-046 · iOS Receipt Validation Sandbox | F-003 | — |
| F-047 · Conversion Data (Install Attribution Callback) | F-003, F-004 | — |
| F-048 · Unified Deep Linking (UDL) | F-003, F-004 | F-050, F-051, F-052 |
| F-049 · iOS URL and User-Activity Forwarding | F-001, F-006 | — |
| F-050 · Manual Deferred Deep Linking | F-048 | — |
| F-051 · Perform Deep Linking (Manual URL Resolution) | F-048 | — |
| F-052 · Deep Link Timeout | F-048 | — |
| F-053 · Resolve Wrapped Deep Link URLs | F-003 | — |
| F-054 · Append Parameters to Deep Link URLs | F-003 | — |
| F-055 · Push Notification Deep Link Path | F-036 | — |
| F-056 · Facebook Deferred App Links | F-003 | — |
| F-057 · OneLink Custom Domains | F-003 | — |
| F-058 · App Invite OneLink Template | F-003 | F-059 |
| F-059 · Invite Link Generation | F-058 | — |
| F-060 · Invite Logging | F-003 | — |
| F-061 · Cross-Promotion | F-003 | — |
| F-062 · RPC Schema and Facade Code Generation | — | — |
| F-063 · Android Binding and Java Shim | — | F-065 |
| F-064 · iOS Binding and Static XCFrameworks | — | F-065 |
| F-065 · NuGet Packaging and Release Pipeline | F-063, F-064 | — |
| F-066 · Samples, Smoke and E2E Harness | F-001, F-002 | — |
