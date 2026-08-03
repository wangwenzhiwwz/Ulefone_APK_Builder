# Retail Showcase APK Builder

A Windows GUI tool that turns a product image into a standalone Android retail-display APK. It was created for Ulefone and RugOne showroom devices, while also supporting custom brands and icons.

## Features

- JPG/PNG product-image preview
- Ulefone and RugOne icon presets
- Custom app icon support
- Automatic, portrait, or landscape orientation
- Fit-center, center-crop, or stretch image scaling
- Custom background color
- Optional immersive fullscreen and keep-screen-awake behavior
- Custom Android package ID, version code, version name, output filename, and output folder
- Deterministic package IDs when automatic naming is used
- No network or storage permissions in generated APKs
- Chinese Windows desktop interface and live Gradle build log

## Requirements

### Building the Windows application

- Windows 10/11 x64
- .NET 8 SDK

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### Generating Android APKs

The published executable expects these folders beside it:

```text
APK生成工具.exe
android-tools/
  gradle/
  jdk/
  sdk/
logos/
template/
```

Use JDK 17, Gradle 8.9, Android SDK Platform 35, and Build Tools 35.0.0. The repository intentionally excludes those third-party binaries.

## Generated application behavior

The Android template contains one activity and one image. Generated APKs are signed with the Android debug certificate for showroom sideloading. Use a private release keystore before distributing through an app store.

## License

MIT. Brand logos remain trademarks of their respective owners and are included only as convenient presets.
