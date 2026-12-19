# Rights and dependencies

This source snapshot contains selected NextDroid components and technical file indexes. The indexes contain identifiers, byte ranges, sizes and checksums. No game payloads or third-party libraries are bundled in this repository. Game data, translations and trademarks remain subject to their respective owners' rights.

No open-source license has been selected for the project code. This notice does not grant permission to redistribute the game or private build. See [GitHub's licensing guide](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/customizing-your-repository/licensing-a-repository).

## External components used during development

| Component | Scope and reference |
| --- | --- |
| Unity 2022.3 and runtime | Private build only. See the [Unity Editor Software Terms](https://unity.com/legal/editor-terms-of-service/software). |
| FFmpegKit Full GPL 2.2.3 | The private build enables GPL, version 3 and libx264. See the [artifact metadata](https://repo.maven.apache.org/maven2/com/antonkarpenko/ffmpeg-kit-full-gpl/2.2.3/ffmpeg-kit-full-gpl-2.2.3.pom), [FFmpeg licensing notes](https://www.ffmpeg.org/legal.html) and [GPLv3](https://www.gnu.org/licenses/gpl-3.0.en.html). |
| Kotlin standard library 1.8.22 | External Apache 2.0 dependency. See the [Kotlin FAQ](https://kotlinlang.org/docs/faq.html). |
| Android SDK, Gradle and R8 | External build tools. See the [technical guide](docs/technical.md) for versions. |
| Mono, FFmpeg CLI and PyAV | External test tools. |

## Distribution boundary

The private v25 APK includes compiled game logic, Unity metadata, an illustrated launcher icon with unverified rights, native libraries and third-party SDKs including Unity Ads and Google Play Billing. Requiring external game files does not remove these components. The APK is excluded from this repository. This list is not a complete software bill of materials or clearance for binary distribution.

Keep private builds, game files, extracted sources, player data, signing keys and local test outputs outside this repository. Do not attach them to issues or releases.
