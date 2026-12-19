from pathlib import Path
import hashlib, shutil, sys, re
repo=Path(__file__).resolve().parents[1]
src,dst,aar,kotlin,r8=map(lambda s:Path(s).resolve(),sys.argv[1:])
if dst.is_relative_to(repo) or dst.is_relative_to(src):
    raise ValueError("Choose a new private folder outside the project and repository")
for f,h in [(r8,"900dfbc649519969fc5a4c7520d6b7355338e565fa1249874e0190b8d61b1199"),(aar,"2db53511535edeb75588735d4ed15b636f01b6745d86d96b5f9a7be8e463a525"),
            (kotlin,"03a5c3965cc37051128e64e46748e394b6bd4c97fa81c6de6fc72bfd44e3421b")]:
    if hashlib.sha256(f.read_bytes()).hexdigest()!=h: raise ValueError(f)
shutil.copytree(src,dst,ignore=shutil.ignore_patterns("build",".gradle",".git"))
launcher=dst/"launcher"
for pattern,folder in [("*.java","java/org/nextdroid/setup"),("*.tsv","assets")]:
    out=launcher/"src/main"/folder
    out.mkdir(parents=True,exist_ok=True)
    for f in (repo/"android").glob(pattern):shutil.copy(f,out)
(launcher/"libs").mkdir(exist_ok=True)
for f,name in [(aar,"ffmpeg.aar"),(kotlin,"kotlin.jar")]:shutil.copy(f,launcher/"libs"/name)
def edit(path,pattern,repl):
    data,n=re.subn(pattern,repl,path.read_text(encoding="utf-8"))
    if n!=1:raise ValueError((path,pattern,n))
    path.write_text(data,encoding="utf-8")
manifest=dst/"unityLibrary/src/main/AndroidManifest.xml"
edit(manifest,r'<intent-filter>\s*<category android:name="android.intent.category.LAUNCHER" />\s*<action android:name="android.intent.action.MAIN" />\s*</intent-filter>',"")
edit(manifest,r'(<activity android:name="com.unity3d.player.UnityPlayerActivity"[^>]*android:exported=)"true"',r'\1"false"')
edit(launcher/"src/main/AndroidManifest.xml",r'(<application [^>]*?)/>',r'''\1>
    <activity android:name="org.nextdroid.setup.SetupActivity" android:exported="true"
        android:theme="@android:style/Theme.Material.NoActionBar.Fullscreen"
        android:configChanges="orientation|screenSize|smallestScreenSize|keyboardHidden|uiMode|density|fontScale|screenLayout"
        android:screenOrientation="userLandscape">
      <intent-filter>
        <action android:name="android.intent.action.MAIN" />
        <category android:name="android.intent.category.LAUNCHER" />
      </intent-filter>
    </activity>
  </application>''')
gradle=launcher/"build.gradle"
edit(gradle,"dependencies \\{","dependencies {\n    implementation files('libs/ffmpeg.aar','libs/kotlin.jar')")
edit(gradle,"packagingOptions \\{","packagingOptions {\n        pickFirst 'lib/arm64-v8a/libc++_shared.so'")
if "versionCode 25" not in gradle.read_text(): raise ValueError("The v25 Unity core is required")
shutil.copy(r8,dst/"r8.jar")
root=dst/"build.gradle"
root.write_text("buildscript { dependencies { classpath files('r8.jar') } }\n"+root.read_text(encoding="utf-8"),encoding="utf-8")
