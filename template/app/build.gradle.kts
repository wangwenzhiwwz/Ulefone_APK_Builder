plugins { id("com.android.application") }

android {
    namespace = "com.ulefone.retailshowcase"
    compileSdk = 35
    buildToolsVersion = "35.0.0"
    defaultConfig {
        applicationId = "__APPLICATION_ID__"
        minSdk = 23
        targetSdk = 35
        versionCode = __VERSION_CODE__
        versionName = "__VERSION_NAME__"
        manifestPlaceholders["orientation"] = "__ORIENTATION__"
    }
    buildTypes {
        release {
            isMinifyEnabled = false
            signingConfig = signingConfigs.getByName("debug")
        }
    }
}
