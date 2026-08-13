pluginManagement {
    repositories {
        val localRepository = System.getenv("ULEFONE_MAVEN_REPO")
        if (!localRepository.isNullOrBlank()) maven { url = uri(localRepository) }
        google(); mavenCentral(); gradlePluginPortal()
    }
}
dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        val localRepository = System.getenv("ULEFONE_MAVEN_REPO")
        if (!localRepository.isNullOrBlank()) maven { url = uri(localRepository) }
        google(); mavenCentral()
    }
}
rootProject.name = "UlefoneAPKBuilder"
include(":app")
