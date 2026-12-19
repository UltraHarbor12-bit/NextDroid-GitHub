using System;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

public sealed class Monitor22 : MonoBehaviour
{
    private string log;
    private float start;
    private int frames;
    private bool writing;

#if UNITY_ANDROID && !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install(){
        var bootstrap=NextDroid.UnityPort.NextDroidBootstrap.Instance;
        var go=bootstrap ? bootstrap.gameObject : new GameObject("NextDroid diagnostics");
        DontDestroyOnLoad(go);
        go.AddComponent<Monitor22>();
    }
#endif
    void OnEnable(){
        log=Path.Combine(Application.persistentDataPath,"nextdroid22.log");
        Application.logMessageReceived+=Record;
        Application.lowMemory+=Low;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded+=Loaded;
        start=Time.realtimeSinceStartup;
        Write("session "+Application.version);
    }
    void OnDisable(){
        Application.logMessageReceived-=Record;
        Application.lowMemory-=Low;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded-=Loaded;
    }
    int transitions;
    void Loaded(Scene scene,LoadSceneMode mode){
        if (++transitions % 25 == 0) Resources.UnloadUnusedAssets();
        Write("scene "+scene.name+" t="+Time.realtimeSinceStartup);}
    void Low(){Write("low memory");Resources.UnloadUnusedAssets();}
    void Record(string message,string trace,LogType type){
        if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert || (type==LogType.Warning && message.Contains("missing")))
            Write(type+" "+message+" "+trace);
    }
    void Write(string line){
        if(writing)return;
        writing=true;
        try{
            if(File.Exists(log) && new FileInfo(log).Length>1048576){
                File.Copy(log,log+".1",true);
                File.WriteAllText(log,"");
            }
            File.AppendAllText(log,DateTime.UtcNow.ToString("o")+" "+line.Substring(0,Math.Min(4096,line.Length))+"\n");
        }catch(IOException){}catch(UnauthorizedAccessException){}finally{writing=false;}
    }
    static string Battery(){
#if UNITY_ANDROID && !UNITY_EDITOR
        try{
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
            using(var filter=new AndroidJavaObject("android.content.IntentFilter","android.intent.action.BATTERY_CHANGED"))
            using(var intent=activity.Call<AndroidJavaObject>("registerReceiver",new object[]{null,filter})){
                int temp=intent.Call<int>("getIntExtra","temperature",-999);
                if(temp!=-999)return (temp/10f).ToString("F1");
            }
        }catch(Exception){}
#endif
        return "NA";
    }
    void Update(){
        frames++;
        float now=Time.realtimeSinceStartup;
        if(now-start<15f)return;
        Write($"fps={frames/(now-start):F1} target={Application.targetFrameRate} scale={Time.timeScale:F2} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} unityMB={Profiler.GetTotalAllocatedMemoryLong()/1048576} texMB={Texture.currentTextureMemory/1048576} batteryC={Battery()}");
        frames=0; start=now;
    }
}
