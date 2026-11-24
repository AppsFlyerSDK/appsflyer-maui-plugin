plugins {
    id("com.android.library")
}

android {
    namespace = "com.appsflyer.maui"
    compileSdk = 35

    defaultConfig {
        minSdk = 23
        consumerProguardFiles("consumer-rules.pro")
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    // Envelope unit tests live under repo tests/ so C# and native agents share one tree.
    sourceSets.getByName("test").java.srcDir("../../../tests/android-shim/src/test/java")

    testOptions {
        unitTests.isReturnDefaultValues = true
    }
}

dependencies {
    // Bridge stays 7.0.13; pin SDK above the bridge's transitive 7.0.1.
    api("com.appsflyer:af-android-plugin-bridge:7.0.13")
    api("com.appsflyer:af-android-sdk:7.0.4")

    // Real org.json for JVM tests — android.jar stubs throw from every method.
    testImplementation("org.json:json:20240303")
    testImplementation("junit:junit:4.13.2")
}
