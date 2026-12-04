# Lunhui Online 0.6 Prototype

This iteration targets Android phones and is built with Unity/Tuanjie 2022.3.

## Playable systems

- Face customization: face width, jaw, chin, eye size, eye spacing, nose, height, four hairstyles, and color palettes.
- Three careers with separate combat strengths and female/male character presentation.
- Six connected realms with cherry town, maple forest, coast, mech base, Three Kingdoms citadel, and dragon arena themes.
- Local real-time combat with attack, skill, ultimate, dodge, healing, pet assist, telegraphs, rewards, and save persistence.
- Short hit-combo window with visible multiplier feedback and Android haptic confirmation for successful touch actions.
- Transport-neutral ioGame session boundary with an offline loopback implementation for safe migration to External/Broker.
- Five boss encounters with imported models, unique attack shapes, rage phases, attack animation, and death/revive behavior.
- Photo mode with orbit and pinch-style camera zoom.

## External assets

- Quaternius Ultimate Monsters, CC0: https://quaternius.com/packs/ultimatemonsters.html
- Quaternius Ultimate Animated Animals, CC0: https://quaternius.com/packs/ultimateanimatedanimals.html
- Kenney Particle Pack, CC0: https://kenney.nl/assets/particle-pack
- Poly Haven environment materials, CC0: https://polyhaven.com/license

Asset archives and local license files are kept under `unity-client/Artifacts/ArtSources` and `unity-client/Assets/_Game/Art`.

## Validation

`Artifacts/CustomBossValidation/validation.json` contains 48 screenshots and 82 automated interaction checks. The report passed with zero errors. The 0.5 combat additions are covered by the next build validation.

## Android build

The test APK is `unity-client/Builds/Android/LunhuiOnline-CustomBossPrototype.apk`. It is a local debug-signed ARM64 build for Android 8.0 and newer.
