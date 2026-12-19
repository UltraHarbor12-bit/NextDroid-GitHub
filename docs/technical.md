# Technical guide

## Startup and storage

SetupActivity runs before Unity. Android's document picker grants access to the selected ZIP and directory. A worker thread reads both through ContentResolver and writes into the app's external files directory, which Unity exposes as persistentDataPath.

| Index | Contents | Use |
| --- | --- | --- |
| files.tsv | 46 paths, sizes and SHA-256 digests | Identify the supported patch and 18 DLC folders. |
| media.tsv | 17 paths, sizes and SHA-256 digests | Check the sound archive and the movies before conversion. |
| audio.tsv | 4,364 output names, offsets and lengths | Locate individual audio cues in the user's sound archive. |

Installer streams allowlisted ZIP entries into `.nd-stage`. It checks sizes and hashes, rejects duplicates and bounds decompression. During replacement, `.nd-old` holds the previous rePatch and reAddcont folders. Recovery rolls back an interrupted replacement on the next launch. The installer does not replace savedata.

Media reads HCA cues, converts them to Ogg Vorbis and separates the video and audio streams in each USM file. FFmpegKit produces H.264 MP4 files with AAC where audio is present. Completed files go into `app/Media/StreamingAssets/Audio` and `Movies`. If Android stops the process, select the source folder again. Startup checks patch sizes and looks for converted outputs larger than 200 bytes. These quick checks cannot detect every form of corruption.

## Runtime

- NextDroidBootstrap sets the resolution, frame target and native paths. NextDroidTouchOverlay maps touch and controller input.
- The private runtime mounts add-ons and patched data. NextDroidBundleUpgrader adapts static mesh batching and obsolete GUI components in memory. NextDroidShaderResolver selects replacement shaders for the scene and material.
- NextDroidAudioBridge indexes OGG cues by sheet and name. NextDroidTextFit and CharacterWidthAdjustment fit English labels.
- NextDroidScriptNumber reads decimal points consistently regardless of the phone's locale. The private game integration uses it at 36 parsing sites. Interpreting 0.5 seconds as 5 seconds used to delay camera tweens and dialogue transitions on some phones.
- The launcher passes 60 or 0 through the nextdroid.maxRefresh intent extra. Zero selects the normal profile. In experimental mode LateUpdate restores the 60 FPS target after scene changes. Monitor22 records frame rate, target, time scale and scene every 15 seconds.

## Saves

The first slot retains `savedata/slot_0.dat`. Slots two through five use separate folders named manual2 through manual5. Each has its own history22 directory for up to five previous versions. Shared settings remain in `savedata/slot_3.dat`. Close the game before backing up the entire savedata directory. Uninstalling or clearing app storage can remove saves and prepared data.

## Private build integration

The integration script expects a working private Unity v25 Android Gradle export with launcher and unityLibrary modules and the port components already integrated. The public source tree does not supply that export. Use a separate private working directory. The tested toolchain used Unity 2022.3.62f3, SDK 34, JDK 17, Gradle 7.5.1 and Android Gradle Plugin 7.4.2.

Obtain the exact [FFmpegKit Full GPL 2.2.3 AAR](https://repo.maven.apache.org/maven2/com/antonkarpenko/ffmpeg-kit-full-gpl/2.2.3/ffmpeg-kit-full-gpl-2.2.3.aar), [Kotlin standard library 1.8.22](https://repo.maven.apache.org/maven2/org/jetbrains/kotlin/kotlin-stdlib/1.8.22/kotlin-stdlib-1.8.22.jar) and [R8 8.3.37](https://storage.googleapis.com/r8-releases/raw/8.3.37/r8.jar) outside the repository. The script verifies their hashes and creates a new private project. The newer R8 version addresses a dexing failure with the bundled toolchain.

```sh
python REPO/tools/integrate.py EXPORT_V25 NEW_PRIVATE_DIR ffmpeg.aar kotlin.jar r8.jar
cd NEW_PRIVATE_DIR
gradle :launcher:assembleRelease
```

The output inherits the export's signing configuration. The tested v25 package was debug-signed. The installer strings in this source snapshot have since been translated into English.

## Local regression tests

Run these commands in a private scratch directory. Replace REPO with the absolute repository path and STREAMING with the local Media/StreamingAssets directory. The media tests need FFmpeg and Python with PyAV. The numeric test uses Mono.

```sh
javac -encoding UTF-8 -d . REPO/android/Installer.java REPO/android/Media.java REPO/tests/ZipTest.java REPO/tests/MediaTest.java
java ZipTest REPO/android/files.tsv INPUT_ZIP
java org.nextdroid.setup.MediaTest REPO/android STREAMING movies
python REPO/tests/check_audio.py STREAMING/DigimonSoundR.cpk
mcs -out:Numbers25.exe REPO/port/NextDroidScriptNumber.cs REPO/tests/Numbers25.cs
mono Numbers25.exe
```

Omit the final movies argument to run the full audio and video conversion. ZipTest checks that an invalid input preserves the installed files and a save marker. Numbers25 checks five values under six regional settings. Remaining device tests include interrupted imports, all save slots, long sessions at 60 FPS and non-Adreno GPUs.
