using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

namespace EdgeNode {
internal static class Tunnel {
    internal const string Normal="No EdgeNode connection is active. Windows can use its regular network.";
    internal const string Rescue="Use Emergency Recovery. If a problem remains, restart Windows.";
    internal static readonly string[] Tests={"1.1.1.1","8.8.8.8","142.250.1.1","223.5.5.5","119.29.29.29"};
    [DllImport("iphlpapi.dll")] static extern uint GetBestInterfaceEx(byte[] dest,out uint idx);
    [DllImport("iphlpapi.dll")] static extern uint ConvertInterfaceIndexToLuid(uint idx,out ulong luid);
    static uint Best(string ip){
        byte[] sa=new byte[32]; sa[0]=2; IPAddress.Parse(ip).GetAddressBytes().CopyTo(sa,4);
        uint i; return GetBestInterfaceEx(sa,out i)==0?i:0;
    }
    internal static bool Match(uint i,uint[] paths,bool dns){
        return i!=0 && paths.Length==Tests.Length && dns && paths.All(n=>n==i);
    }
    internal static bool HasIPv4(NetworkInterface n) {
        return n.OperationalStatus==OperationalStatus.Up && n.Supports(NetworkInterfaceComponent.IPv4)
            && n.GetIPProperties().UnicastAddresses.Any(a=>a.Address.ToString()=="198.18.0.1");
    }
    internal static void CheckConflicts(){
        foreach(var n in NetworkInterface.GetAllNetworkInterfaces())
            if(HasIPv4(n) || (n.OperationalStatus==OperationalStatus.Up && Files.Same(n.Name,"EdgeNode")))
                throw new Notice("An existing tunnel is using EdgeNode's address or name. Close the other VPN or use Emergency Recovery.");
        foreach(var p in Process.GetProcesses())using(p){
            string name;
            try{name=p.ProcessName.Replace("-","").Replace("_","").ToLowerInvariant();}catch{continue;}
            if(new[]{"shadowquic","mihomo","vergemihomo","singbox","xray","clashmeta","hysteria","mieru","naiveproxy"}.Any(k=>name.StartsWith(k,StringComparison.Ordinal)))
                throw new Notice("Another proxy engine is running. Stop it using its own controls and try Connect again. EdgeNode did not stop it.");
        }
    }
    internal static ulong RouteId(){
        var adapters=NetworkInterface.GetAllNetworkInterfaces().Where(HasIPv4).ToArray();
        if(adapters.Length!=1 || !Files.Same(adapters[0].Name,"EdgeNode"))return 0;
        var props=adapters[0].GetIPProperties();
        bool dns=props.DnsAddresses.Any(a=>a.ToString()=="198.18.0.2");
        uint i=(uint)props.GetIPv4Properties().Index;
        if(!Match(i,Tests.Select(Best).ToArray(),dns))return 0;
        ulong id; return ConvertInterfaceIndexToLuid(i,out id)==0?id:0;
    }
    internal static ulong WaitForTunnel(Process p){
        var watch=Stopwatch.StartNew();
        do {
            Files.Require(!p.HasExited,"The engine stopped. Check for another TUN client, then retry.");
            try{ulong id=RouteId(); if(id!=0)return id;}catch(NetworkInformationException){}
            Thread.Sleep(400);
        }while(watch.ElapsedMilliseconds<25000);
        throw new Notice("The EdgeNode adapter, DNS or routes were not ready. Close any other VPN and try again.");
    }
    internal static bool MatchesIP(string answer){
        return answer!=null && answer.Trim()==Profile.Server;
    }
    internal static void VerifyExit(){
        foreach(string url in new[]{"https://api.ipify.org/","https://ipinfo.io/ip"}){
            string answer;
            try{
                var request=(HttpWebRequest)WebRequest.Create(url);
                request.Proxy=null; request.KeepAlive=false; request.AllowAutoRedirect=false;
                request.Timeout=8000; request.ReadWriteTimeout=6000; request.UserAgent="EdgeNode/1.0";
                request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
                using(var reply=(HttpWebResponse)request.GetResponse()){
                    if(reply.StatusCode!=HttpStatusCode.OK)continue;
                    using(var input=reply.GetResponseStream())answer=Encoding.ASCII.GetString(Files.Read(input,128)).Trim();
                }
            }catch{continue;}
            IPAddress address;
            if(!IPAddress.TryParse(answer,out address))continue;
            Files.Require(MatchesIP(answer),"Unexpected exit address. Do not use this connection.");
            return;
        }
        throw new Notice("Could not verify the public exit. The relay or the verification sites may be unavailable.");
    }
    internal static bool IsOurs(Process p){
        if(p.HasExited)return false;
        IntPtr handle=p.Handle;
        return Files.Same(p.MainModule.FileName,Files.Core);
    }
    internal static List<Process> OwnedEngines(){
        var found=new List<Process>();
        foreach(var p in Process.GetProcessesByName("EdgeNodeCore")){
            try{if(IsOurs(p)){found.Add(p);continue;}}catch(InvalidOperationException){}
            p.Dispose();
        }
        return found;
    }
    internal static bool Running(){
        var all=OwnedEngines();foreach(var p in all)p.Dispose();
        return all.Count!=0;
    }

    // Give the core a private console so Ctrl+C can shut down its TUN cleanly.
    [StructLayout(LayoutKind.Sequential)] struct Startup {
        internal int cb; internal IntPtr reserved,desktop,title;
        internal int x,y,cx,cy,xb,yb,attr,flags; internal short show,cb2;
        internal IntPtr res2,stdin,stdout,stderr;
    }
    [StructLayout(LayoutKind.Sequential)] struct Child {internal IntPtr process,thread; internal int pid,tid;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CreateProcessW(string exe,StringBuilder args,IntPtr ps,IntPtr ts,bool inherit,uint flags,
        IntPtr environment,string cwd,ref Startup si,out Child child);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool AttachConsole(uint id);
    [DllImport("kernel32.dll")] static extern bool FreeConsole();
    [DllImport("kernel32.dll")] static extern bool SetConsoleCtrlHandler(IntPtr fn,bool add);
    [DllImport("kernel32.dll")] static extern uint GetConsoleProcessList([Out] uint[] ids,uint max);
    [DllImport("kernel32.dll")] static extern bool GenerateConsoleCtrlEvent(uint signal,uint group);
    internal static Process Start(){
        var start=new ProcessStartInfo();Files.Sanitize(start);
        var env=new StringBuilder();
        foreach(string k in start.EnvironmentVariables.Keys.Cast<string>().OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
            if(!k.StartsWith("="))env.Append(k).Append('=').Append(start.EnvironmentVariables[k]).Append('\0');
        }
        IntPtr block=Marshal.StringToHGlobalUni(env.Append('\0').ToString());
        try {
            var si=new Startup{cb=Marshal.SizeOf(typeof(Startup)),flags=1,show=0};Child child;
            var cmd=new StringBuilder("\""+Files.Core+"\" -d . -f config.yaml");
            Files.Require(CreateProcessW(Files.Core,cmd,IntPtr.Zero,IntPtr.Zero,false,0x410,block,Files.Engine,ref si,out child),
                "Windows could not start the tunnel engine.");
            try {
                Process p=Process.GetProcessById(child.pid);
                Files.Require(IsOurs(p),"The engine did not start as expected.");
                return p;
            }finally{CloseHandle(child.thread); CloseHandle(child.process);}
        }finally{Marshal.FreeHGlobal(block);}
    }
    static void Stop(Process p){
        if(p.HasExited)return;
        Files.Require(IsOurs(p),"Unable to verify engine ownership.");
        if(AttachConsole((uint)p.Id)){
            try{
                uint[] ids=new uint[4];uint count=GetConsoleProcessList(ids,4);
                if(count==2 && ids.Contains((uint)p.Id) && ids.Contains((uint)Process.GetCurrentProcess().Id)
                    && SetConsoleCtrlHandler(IntPtr.Zero,true)){
                    GenerateConsoleCtrlEvent(0,0); p.WaitForExit(5000);
                }
            }finally{FreeConsole();}
        }
        if(!p.HasExited && IsOurs(p)) {p.Kill();p.WaitForExit(5000);}
        Files.Require(p.HasExited,"The engine is still running. "+Rescue);
    }
    internal static void StopOwned(){
        foreach(var p in OwnedEngines())using(p)Stop(p);
        Files.Require(!Running(),"Could not stop the EdgeNode engine. "+Rescue);
    }
}
}
