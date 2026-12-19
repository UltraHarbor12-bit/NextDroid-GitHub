using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.InteropServices;

// Keep the Vita slot format intact. Snapshots are previous versions, never the live file.
public static class SaveHistory22
{
#if UNITY_ANDROID && !UNITY_EDITOR
    [DllImport("libc", SetLastError=true)] static extern int rename(string source,string target);
#endif
    public static bool Valid(byte[] b) {
        return b!=null && b.Length==262144 && BitConverter.ToUInt32(b,0)==1 && BitConverter.ToUInt32(b,4)==0;
    }
    static string Digest(byte[] b) {
        using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-","");
    }
    static string Folder(string path) {return Path.Combine(Path.GetDirectoryName(path),"history22");}
    static string[] Copies(string path) {
        var dir=Folder(path);
        return Directory.Exists(dir)?Directory.GetFiles(dir,"slot0-*.dat").Where(x=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(x),@"^slot0-[0-9]{19}-[0-9A-F]{64}\.dat$")).OrderByDescending(x=>x,StringComparer.Ordinal).ToArray():new string[0];
    }
    public static byte[] Read(string path) {
        if(!File.Exists(path) || new FileInfo(path).Length!=262144)return null;
        var b=File.ReadAllBytes(path);
        if(!Valid(b))return null;
        if(Path.GetFileName(path).StartsWith("slot0-") && !path.EndsWith("-"+Digest(b)+".dat",StringComparison.Ordinal))return null;
        return b;
    }
    public static string Latest(string path) {
        return Copies(path).FirstOrDefault(x=>Read(x)!=null);
    }
    public static void SaveOptions(string path,byte[] data) {
        if(data==null || data.Length!=1024 || BitConverter.ToUInt32(data,0)!=0) throw new InvalidDataException("Invalid system data");
        Commit(path,data);
    }
    static void Commit(string path,byte[] data) {
        string tmp=path+".new";
        using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){
            f.Write(data,0,data.Length);
            f.Flush(true);
        }
        if(!File.ReadAllBytes(tmp).SequenceEqual(data))throw new IOException("Slot verification failed");
#if UNITY_ANDROID && !UNITY_EDITOR
        if(rename(tmp,path)!=0)throw new IOException("Slot rename failed: "+Marshal.GetLastWin32Error());
#else
        if(File.Exists(path)) File.Replace(tmp,path,null);
        else File.Move(tmp,path);
#endif
    }
    public static void Save(string path,byte[] data) {
        if(!Valid(data))throw new InvalidDataException("Invalid slot");
        var old=Read(path);
        if(old!=null && !old.SequenceEqual(data)){
            Directory.CreateDirectory(Folder(path));
            var files=Copies(path);
            long seq=DateTime.UtcNow.Ticks;
            long last;
            if(files.Length>0 && long.TryParse(Path.GetFileName(files[0]).Split('-')[1],out last))seq=Math.Max(seq,last+1);
            string name="slot0-"+seq.ToString("D19")+"-"+Digest(old)+".dat";
            Commit(Path.Combine(Folder(path),name),old);
        }
        Commit(path,data);
        try {foreach(string x in Copies(path).Skip(5))File.Delete(x);}
        catch(IOException e){UnityEngine.Debug.LogWarning("[NextDroid] Backup cleanup: "+e.Message);}
    }
}
