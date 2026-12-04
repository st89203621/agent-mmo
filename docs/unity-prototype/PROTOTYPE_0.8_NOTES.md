# Lunhui Online 0.8.0 prototype

This Android ARM64 debug build focuses on the two mobile presentation issues in the appearance and adventure flows.

## Changes

- The adventure movement control is rendered as a circular disc with a circular touch filter. Touches in the four visual corners are ignored.
- The appearance editor now leaves a large face portrait unobstructed, supports drag and left/right rotation controls, shows Chinese labels and live slider values, and keeps the layout usable on a phone in landscape mode.
- Portrait framing follows the imported character head bone, so female eyes, cheeks, hair, and face details remain visible when the preview camera changes.
- The Unity project and Android player settings are version `0.8.0` with Android version code `8`.

## Build

- APK: `unity-client/Builds/Android/LunhuiOnline-0.8.0-FaceJoystick.apk`
- Target: Android 8.0+ (`minSdkVersion 26`), ARM64, IL2CPP
- Size: 58,615,065 bytes
- SHA-256: `461B44C934EDDB4BA796187F24F30A8AE225898C96FCC0B683EEE48E17941C0E`

The APK is intentionally kept out of Git because the Unity repository ignores generated builds. The file is present in the workspace at the path above.

## Validation

The editor validation run covered 50 screenshots and 89 interaction checks at the supported landscape resolutions, with zero reported errors. The APK hash above was calculated from the generated file after the build completed.
