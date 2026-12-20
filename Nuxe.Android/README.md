# Nuxe for Android

This is an Android port of [Nuxe](../README.md), a gamedata unpacker for FromSoftware
games. It reuses the desktop app's core logic (`Nuxe/Operations`, `Nuxe/Util`) verbatim
and adds a native Android UI on top of it.

## What works on Android

- **Unpack** — extract all individual game files from BinderLight archives
  (`dvdbnd.bhd/bdt`, `Data.bhd/bdt`, …), with optional separate output directory,
  regex filter, and overwrite options.
- **Restore** — delete unpacked files and restore the `_backup` directory.
- **Decrypt** — decrypt encrypted binder headers to `*-dec.bhd5`.
- **Auto-detection** — pick a game folder and Nuxe identifies the game automatically
  (or choose the game type manually from the spinner, which also enables options that
  need manual selection, like decrypt).

**Not included: exe patching.** Patching rewrites a PC executable so it loose-loads
files; there is no equivalent on Android, and the game data itself is what you unpack
here. (Console/PC game data — PS3, X360, Switch, PC — can all be unpacked on-device.)

## Requirements

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- The Android workload: `dotnet workload install android`
- Android SDK + JDK 17 (Android Studio, or let the build install the SDK — see below)
- This repo's submodules, for the game configs and binder keys:
  ```
  git submodule update --init
  ```

## Building

```bash
# One-time: install the Android SDK (or point AndroidSdkDirectory at an existing one)
dotnet build Nuxe.Android/Nuxe.Android.csproj \
    -t:InstallAndroidDependencies \
    -p:AndroidSdkDirectory="$ANDROID_HOME" \
    -p:AcceptAndroidSDKLicenses=true

# Debug build (Fast Deployment: assemblies are pushed at deploy time, not
# packaged — pass EmbedAssembliesIntoApk=true for a standalone-installable APK,
# which is what CI does for its debug artifact)
dotnet build Nuxe.Android/Nuxe.Android.csproj -p:EmbedAssembliesIntoApk=true

# Release APK
dotnet publish Nuxe.Android/Nuxe.Android.csproj -c Release -f net10.0-android -p:AndroidPackageFormat=apk
```

The APK lands under `Nuxe.Android/bin/Release/net10.0-android/`. Install it with
`adb install` or copy it to the device and open it.

Game configs and binder keys (`dist/res`) are bundled into the APK automatically as
assets and extracted to the app's internal storage on first launch. After changing
`dist/res`, bump `ResFormatVersion` in `Nuxe.Android/ResInstaller.cs` (and
`ApplicationVersion` in the csproj if you want the launcher version to change) so
existing installs re-extract.

## Usage

1. On first launch, grant **All files access** when prompted (Android 11+). Nuxe
   reads and writes game files directly, like a file manager — the Storage Access
   Framework alone cannot address arbitrary folders with plain file I/O. On Android
   10 and older, the normal storage permission is used instead.
2. **Browse** to your game directory. It must be on this device's storage
   (internal or SD card) — cloud providers (Drive etc.) are not supported. Game data
   can be copied to the phone/tablet from a PC, e.g. an extracted Switch/PS3/PC
   install.
3. Pick the game type, or leave it on **Auto-detect**.
4. Press **Unpack**. Progress appears in the status area; **Abort** cancels.
   Files extract next to the game data (or into a separate directory if you enable
   that option), with backups under `_backup/` when unpacking in place.

## Notes

- `MANAGE_EXTERNAL_STORAGE` means this app would not pass Google Play review as-is;
  it is intended for sideloading, like most modding tools.
- Unpacking writes tens of thousands of small files; internal storage is faster than
  an SD card, and unpacking to a separate directory on the same volume is the
  smoothest option.
- The desktop app remains the way to patch executables; see the
  [main readme](../dist/Readme.txt) for full usage instructions.
