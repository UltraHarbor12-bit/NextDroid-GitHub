using System;
using System.Globalization;
using System.Threading;
class Numbers25 {
    static void Main(){
        foreach(string name in new[]{"es-ES","es-AR","en-US","ja-JP","de-DE","fr-FR"}){
            Thread.CurrentThread.CurrentCulture=new CultureInfo(name);
            try { Console.WriteLine(name+" old "+float.Parse("0.5").ToString(CultureInfo.InvariantCulture)); }
            catch(FormatException){Console.WriteLine(name+" old invalid");}
            if(NextDroidScriptNumber.Parse("0.5")!=0.5f || NextDroidScriptNumber.Parse("1.00")!=1f ||
               NextDroidScriptNumber.Parse("0.033")!=0.033f || NextDroidScriptNumber.Parse("-2.75")!=-2.75f ||
               NextDroidScriptNumber.Parse("30")!=30f) throw new Exception(name);
        }
        Console.WriteLine("30 checks OK");
    }
}
