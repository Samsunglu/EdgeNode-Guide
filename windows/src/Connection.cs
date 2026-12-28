using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Text;
namespace EdgeNode {
internal interface ICore : IDisposable {
    void Preflight();
    void Start();
    ulong Wait();
    ulong Current();
    void Probe();
    void Stop();
}
internal sealed class ManagedCore:ICore {
    private Process active;
    public void Preflight(){
        Files.Require(Files.Owned(Files.Root)&&Files.Normal(Files.Engine),"The local installation needs repair. Run Install.exe again.");
        string profile=Path.Combine(Files.Engine,"config.yaml");
        string checksum=Path.Combine(Files.Engine,"engine.sha256");
        Files.Require(Files.Normal(Files.Core)&&Files.Normal(checksum)&&Files.Normal(profile),"Unexpected installation files.");
        Files.Require(Files.Hash(Files.Read(profile,16384))==Profile.Digest,"Profile changed. Reinstall from the private ZIP.");
        string known=Encoding.ASCII.GetString(Files.Read(checksum,128));
        Files.Require(Files.Hash(Files.Read(Files.Core,128*1024*1024))==known,"Engine changed. Reinstall from the private ZIP.");
        Tunnel.CheckConflicts();
        Files.TestCore(Files.Engine);
    }
    public void Start(){active=Tunnel.Start();}
    public ulong Wait(){return Tunnel.WaitForTunnel(active);}
    public void Probe(){Tunnel.VerifyExit();}
    public ulong Current(){return active!=null && !active.HasExited ? Tunnel.RouteId() : 0;}
    public void Stop(){Tunnel.StopOwned();}
    public void Dispose(){if(active!=null)active.Dispose();}
}
internal static class Connection {
    internal const string Online="The expected IPv4 exit was verified. You can close this window. Use Disconnect to restore direct access.";
    internal const string Offline="EdgeNode is off. Direct network access is possible.";
    internal static void Establish(WindowsFilters live,ICore proxy,Action<string> progress) {
        Files.Require(!live.Installed&&!live.TrialRunning,"A session already exists. Run Status or Emergency Recovery.");
        progress("Checking the engine, profile and other VPNs...");
        proxy.Preflight();
        using(var setup=new WindowsFilters(true)){
            progress("Restricting direct connections during setup...");
            setup.Install(Files.Core,Profile.Server,0);
            try{
                progress("Starting the private tunnel and checking DNS...");
                proxy.Start();
                ulong id=proxy.Wait();
                setup.Attach(id);
                progress("Checking the public exit through the tunnel...");
                proxy.Probe();
                Files.Require(id!=0 && proxy.Current()==id,"The tunnel changed during verification.");
                progress("Checking outbound protection...");
                live.Install(Files.Core,Profile.Server,id);
                Files.Require(live.Installed && live.Count(false)==WindowsFilters.RuleCount &&
                    proxy.Current()==id,"Session validation did not complete.");
            }catch(Exception e){
                progress("Restoring the previous network state...");
                bool recovered=true;
                try{ proxy.Stop(); }catch{recovered=false;}
                try{ live.Remove(); }catch{recovered=false;}
                if(!recovered)throw new Notice("Recovery was incomplete. "+Tunnel.Rescue);
                throw new Notice(Files.Message(e)+"\nThis attempt was cancelled. Direct access is possible.");
            }
        }
    }
    internal static void Verify(WindowsFilters live,Action<string> progress) {
        Files.Require(live.Installed&&!live.TrialRunning&&live.Count(false)==WindowsFilters.RuleCount,
            "The protection state is incomplete. "+Tunnel.Rescue);
        ulong id=Tunnel.RouteId();
        Files.Require(Tunnel.Running() && id!=0,"The engine or tunnel is unavailable. Direct traffic may be blocked. "+Tunnel.Rescue);
        progress("Checking the current public exit...");
        Tunnel.VerifyExit();
        Files.Require(Tunnel.Running() && Tunnel.RouteId()==id && live.Count(false)==WindowsFilters.RuleCount,
            "The connection changed during the check. "+Tunnel.Rescue);
    }
    internal static void Run(string verb,Action<string> progress) {
        Files.Require(Files.Admin,"Administrator approval is needed.");
        using(var live=new WindowsFilters(false)){
            if(verb=="disconnect"||verb=="recover"){
                progress("Stopping only the EdgeNode tunnel...");
                bool clean=true;
                try{Tunnel.StopOwned();}catch{clean=false;}
                progress("Removing EdgeNode's own outbound filters...");
                live.Remove();
                Files.Require(clean && !live.TrialRunning,"The engine did not fully stop. Restart Windows.");
                return;
            }
            Files.Require(verb=="connect" || verb=="status","Unknown action.");
            if(live.Installed||Tunnel.Running()){
                try{Verify(live,progress);}
                catch(Exception e){throw new Notice("Existing session not verified. "+Files.Message(e)+"\nUse Disconnect before connecting again.");}
                return;
            }
            Files.Require(verb=="connect",Offline);
            Files.Require(!live.LegacyActive,"Disable the earlier NetworkGuard test first. No settings have changed.");
            Files.Require(!System.Windows.Forms.SystemInformation.TerminalServerSession,"Use a local session to connect.");
            using(var core=new ManagedCore())Establish(live,core,progress);
        }
    }
}
}
