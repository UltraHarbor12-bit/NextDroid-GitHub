using System;
using System.IO;
using UnityEngine;
public sealed class SlotPicker23 {
    public const int Count=5;
    public int Index {get;private set;}
    public bool Ready {get;private set;}
    public bool Occupied {get;private set;}
    private string comment;
    public static string PathFor(string original,int index){
        if(index<0 || index>=Count)throw new ArgumentOutOfRangeException("index");
        if(index==0)return original;
        return Path.Combine(Path.GetDirectoryName(original),"manual"+(index+1),"slot_0.dat");
    }
    public void Open(bool loading){
        Select(StorageData.ActiveSlot);
        if(loading && !Ready)for(int n=0;n<Count;n++)if(StorageData.CanReloadSlot(n)){Select(n);break;}
    }
    private void Select(int index){
        Index=(index+Count)%Count;
        string file=StorageData.GamePath(Index);
        Ready=StorageData.CanReloadSlot(Index);
        Occupied=File.Exists(file)||Ready;
        comment=!Occupied?"Empty":!Ready?"Unavailable":SaveHistory22.Read(file)==null?"Recovery":
            File.GetLastWriteTime(file).ToString("dd MMM yyyy HH:mm");
    }
    public bool Navigate(){
        if(PadManager.IsTrigger(PadManager.BUTTON.dLeft | PadManager.BUTTON.bL))Select(Index-1);
        else if(PadManager.IsTrigger(PadManager.BUTTON.dRight | PadManager.BUTTON.bR))Select(Index+1);
        else return false;
        return true;
    }
    public bool Draw(GUIStyle style){
        float w=Screen.width,h=Screen.height;
        GUI.Box(new Rect(w*.31f,h*.12f,w*.38f,h*.115f),"Slot "+(Index+1)+" / "+Count+"\n"+comment,style);
        if(GUI.Button(new Rect(w*.225f,h*.12f,w*.08f,h*.115f),"<",style))Select(Index-1);
        else if(GUI.Button(new Rect(w*.695f,h*.12f,w*.08f,h*.115f),">",style))Select(Index+1);
        else return false;
        return true;
    }
}
