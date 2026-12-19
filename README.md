# NextDroid

An independent Android ARM64 port of *Digimon World – Next Order* based on the PS Vita edition. The goal is to make the game comfortable to play on a phone, with touch controls, local saves and an English interface.

**Source and documentation only.** This repository contains selected port components, technical indexes and tests. It does not include an APK, a complete Unity project, the game's extracted scripts, game archives, translations, DLC payloads, artwork, audio, videos, keys or saves. A standalone game cannot be built from this repository.

## What changed from the Vita version

| Feature | Android implementation |
| --- | --- |
| Movement | Push the left stick to its outer edge to sprint in the field, about 45% faster than walking. The enhanced PC edition inspired this behavior. |
| Camera | Hold L or R to orbit in the field. Use SELECT + L to zoom out, SELECT + R to zoom in or release SELECT alone to recenter. The right stick controls both axes. |
| Controls | Touch buttons, dual analog sticks and physical controller support. |
| Saves | Five manual slots, up to five previous versions per slot and a Load option in the Digivice. |
| Graphics | Replacement shaders for terrain, characters, effects and UI. The reference resolution is 1440 × 816. |
| Frame rate | The normal target is 30 FPS. Enable 60 FPS on the startup screen to try the experimental mode. The app remembers the choice when you press Play. |
| English text | Adaptive text sizing and locale-independent timing for dialogue, camera movement and scripted transitions. |

## Why Vita?

The Vita edition already targeted a handheld device with limited memory and rendering capacity. Its Unity 5.2.4f1 assets gave us a practical starting point for the Android runtime in Unity 2022.3.62f3. The project adapts older mesh data, replaces incompatible shaders and prepares media on the device. We did not benchmark the Vita and PC editions against each other.

## First launch on a compatible private build

Only the English-patched configuration is supported. Use your own authorized files. Keep about 5 GB free in addition to the input files.

1. Choose the English-patched ZIP containing the supported PCSH00261 patch and add-on files.
2. Choose the readable **PCSG00792** folder from your Vita3K installation. The installer needs `Media/StreamingAssets/DigimonSoundR.cpk` and the 16 USM files under `Media/StreamingAssets/Movies`.
3. Keep the app open while it prepares the audio and videos. Choose your frame rate and press **Play**.

The tested ZIP alone lacks readable media. The installer does not decrypt files or install PKG packages. You do not need to place files in Android/data manually. If the Downloads view hides a transferred ZIP, browse to its folder through internal storage.

## Tested devices

| Device | GPU | System | Observations |
| --- | --- | --- | --- |
| Samsung Galaxy A72 SM-A725M, Snapdragon 720G, 6 GB RAM | Adreno 618 | Android 14 | The v22 tutorial and ExE were playable. This phone stayed on v23. |
| 2312DRA50G | Adreno 710 | Android 16 | The v24 installer prepared all media. On v25, the player confirmed that dialogue and camera timing recovered. Unity reported 57.4 FPS entering the initial map and 60.0 FPS in the following 15 seconds with 60 FPS enabled. |

**Only Adreno GPUs have been tested.** Performance on Mali, PowerVR and other GPUs is unknown. The private build targets ARM64 and requires Android 8 or newer. These are short tests, not a full playthrough. Two white panels in Care have also appeared on new saves. The experimental 60 FPS mode may affect battery life and frame-dependent behavior.

## Project files

- [Technical guide and tests](docs/technical.md)
- [Repository scope and third-party dependencies](NOTICE.md)
- [Android installer](android/) and [Unity components](port/)

NextDroid is an unofficial fan project. Game names and trademarks belong to their respective owners.
