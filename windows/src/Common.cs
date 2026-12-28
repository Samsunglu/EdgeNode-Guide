using System;
using System.IO;
using System.Net;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Reflection;
using System.Text;
using System.Threading;
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[assembly: AssemblyTitle("EdgeNode")]
[assembly: AssemblyDescription("EdgeNode Windows desktop tools")]
[assembly: AssemblyVersion("1.0.0.0")]
namespace EdgeNode {
internal sealed class Notice:Exception { internal Notice(string s):base(s){} }
internal static class Files {
    internal const string Id="EdgeNode.2a729673-b862-41b8-ad88-a412275a03ba";
    internal const string Release="v1.19.35";
    internal const string Archive="mihomo-windows-amd64-v1-v1.19.35.zip";
    internal const string Sha="41c6bb95874d4975a4438e7afbebbb148cfc3167bf81d421a7243ceb9a338962";
    internal const string Url="https://github.com/MetaCubeX/mihomo/releases/download/"+Release+"/"+Archive;
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"EdgeNode");
    internal static readonly string Engine=Path.Combine(Root,"Private");
    internal static readonly string Launcher=Path.Combine(Root,"EdgeNode.exe");
    internal static readonly string Core=Path.Combine(Engine,"EdgeNodeCore.exe");
    internal static readonly string Exe=Assembly.GetExecutingAssembly().Location;
    internal static bool Admin {get {return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);}}
    internal static void Require(bool good,string message) {if(!good)throw new Notice(message);}
    internal static string Hash(byte[] bytes) {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    }
    internal static byte[] Read(Stream input,int limit) {
        using(var output=new MemoryStream()) {
            var b=new byte[65536];int n;
            while((n=input.Read(b,0,b.Length))>0) {
                Require(output.Length+n<=limit,"A file exceeded its size limit.");
                output.Write(b,0,n);
            }
            return output.ToArray();
        }
    }
    internal static byte[] Read(string path,int limit) {
        using(var s=File.OpenRead(path))return Read(s,limit);
    }
    internal static bool Normal(string path) {
        return (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
    }
    internal static bool Owned(string root) {
        if(!Directory.Exists(root) || !Normal(root))return false;
        string token=Path.Combine(root,"owner.txt");
        return File.Exists(token)&&Normal(token)&&Encoding.ASCII.GetString(Read(token,100))==Id;
    }
    internal static bool Same(string a,string b) {return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    internal static string Message(Exception ex) {
        if(ex is Notice)return ex.Message;
        if(ex is InvalidOperationException && ex.Message.StartsWith("WFP error 0x",StringComparison.Ordinal))return "Windows network filter error: "+ex.Message;
        if(ex is UnauthorizedAccessException)return "Access denied. Check Windows permissions and try again.";
        return "Windows could not finish this operation ("+ex.GetType().Name+").";
    }
    internal static void Locked(Action job) {
        using(var m=new Mutex(false,@"Global\EdgeNode-2a729673-b862-41b8-ad88-a412275a03ba")) {
            bool held=false;
            try {
                try { held=m.WaitOne(0); } catch(AbandonedMutexException){held=true;}
                Require(held,"Another EdgeNode action is in progress. Try again in a moment.");
                job();
            }finally{if(held)m.ReleaseMutex();}
        }
    }
    internal static void TestCore(string dir) {
        var start=new ProcessStartInfo(Path.Combine(dir,"EdgeNodeCore.exe"),"-t -d . -f config.yaml"){
            WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true
        };
        Sanitize(start);
        using(var p=Process.Start(start)){
            if(!p.WaitForExit(15000)){p.Kill(); throw new Notice("Profile check timed out.");}
            Require(p.ExitCode==0,"The verified engine rejected the connection profile. Reinstall from a fresh package.");
        }
    }
    internal static void Sanitize(ProcessStartInfo start){
        var env=start.EnvironmentVariables;
        var remove=new List<string>();
        foreach(string name in env.Keys) {
            var k=name.ToUpperInvariant();
            if(k.StartsWith("CLASH")||k.StartsWith("MIHOMO")||k.StartsWith("SKIP_")||k.StartsWith("SAFE_PATH")||
               k.StartsWith("GODEBUG")||k=="HTTP_PROXY"||k=="HTTPS_PROXY"||k=="ALL_PROXY"||k=="HOSTS_PATH")remove.Add(name);
        }
        foreach(string name in remove)env.Remove(name);
    }
}
}
