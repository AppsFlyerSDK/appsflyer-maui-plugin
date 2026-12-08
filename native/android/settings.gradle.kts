pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}

dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        // AppsFlyer's public CloudFront proxy in front of CodeArtifact; no credentials needed.
        exclusiveContent {
            forRepository { maven("https://art.af-sdk.io/android/maven/") }
            filter { includeGroup("com.appsflyer") }
        }
        google()
        mavenCentral()
    }
}

rootProject.name = "appsflyer-maui-android"
include(":shim")
