#if INSTALLER
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Net;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
namespace EdgeNode {
internal static class Setup {
    const int MaxZip=48*1024*1024, MaxFile=128*1024*1024;
    internal static readonly string[] Names={"Connect","Disconnect","Status","Emergency Recovery"};
    internal static readonly string[] Args={"connect","disconnect","status","recover"};
    static readonly string[] AllowedHosts={"github.com","release-assets.githubusercontent.com","objects.githubusercontent.com","github-releases.githubusercontent.com"};
    internal static bool Allowed(Uri u) {
        return u!=null && u.IsAbsoluteUri && u.Scheme==Uri.UriSchemeHttps && u.IsDefaultPort && u.UserInfo.Length==0 && AllowedHosts.Contains(u.Host);
    }
    static byte[] Download(){
        var url=new Uri(Files.Url);
        for(int i=0;i<5;i++){
            Files.Require(Allowed(url),"Unexpected download redirect. Use the original release ZIP.");
            var req=(HttpWebRequest)WebRequest.Create(url);
            req.AllowAutoRedirect=false; req.Timeout=30000; req.ReadWriteTimeout=30000;
            req.UserAgent="EdgeNode-Setup/1.0";req.UseDefaultCredentials=false;
            using(var res=(HttpWebResponse)req.GetResponse()){
                if((int)res.StatusCode>=300 && (int)res.StatusCode<400){
                    url=new Uri(url,res.Headers["Location"]);continue;
                }
                Files.Require(res.StatusCode==HttpStatusCode.OK,"Unexpected download response.");
                using(var input=res.GetResponseStream())return Files.Read(input,MaxZip);
            }
        }
        throw new Notice("Too many download redirects.");
    }
    internal static byte[] Unpack(byte[] zip) {
        using(var src=new MemoryStream(zip))
        using(var archive=new ZipArchive(src,ZipArchiveMode.Read)){
            // Never use an archive member name as an installation path.
            var entries=archive.Entries.Where(x=>x.Name.StartsWith("mihomo",StringComparison.OrdinalIgnoreCase)
                && x.Name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)).ToArray();
            Files.Require(entries.Length==1 && entries[0].Length>0 && entries[0].Length<=MaxFile,"Unexpected engine archive.");
            using(var input=entries[0].Open())return Files.Read(input,MaxFile);
        }
    }
    internal static void Verify(byte[] zip) {
        Files.Require(Files.Hash(zip)==Files.Sha,"Engine ZIP verification failed. Use the unmodified official archive. No engine was installed.");
    }
    static byte[] Resource(string name,int max) {
        using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
            Files.Require(src!=null,"Missing installation files.");return Files.Read(src,max);
        }
    }
    static void Private(string dir) {
        var acl=new DirectorySecurity();acl.SetAccessRuleProtection(true,false);
        var admins=new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null);
        var system=new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null);
        acl.SetOwner(admins);
        foreach(var sid in new[]{admins,system})
            acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        Directory.CreateDirectory(dir,acl);
        Files.Require(Files.Normal(dir) && Directory.GetAccessControl(dir).AreAccessRulesProtected,"Could not secure the private folder.");
    }
    internal static void AssertNoForeignLinks(string dir){
        Files.Require(Files.Normal(dir),"An unexpected linked directory was found.");
        foreach(string name in Directory.GetFileSystemEntries(dir)){
            Files.Require(Files.Normal(name),"An unexpected linked file was found.");
            if(Directory.Exists(name))AssertNoForeignLinks(name);
        }
    }
    static void ValidateRoot(){
        Files.Require(Files.Admin && !String.IsNullOrEmpty(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)),"Administrator approval is required.");
        Files.Require(!File.Exists(Files.Root),"An unrelated file occupies the installation path.");
        if(Directory.Exists(Files.Root)){
            Files.Require(Files.Owned(Files.Root),"A different application already uses the installation folder.");
            AssertNoForeignLinks(Files.Root);
            var expected=new[]{"EdgeNode.exe","Private","owner.txt"};
            Files.Require(Directory.GetFileSystemEntries(Files.Root).All(p=>expected.Contains(Path.GetFileName(p))),
                "There are unexpected files in the program folder. They were left untouched.");
        }
    }
    static void InstallCore(byte[] zip) {
        Verify(zip);
        var profile=Resource("EdgeNode.Profile",16384);
        Files.Require(Files.Hash(profile)==Profile.Digest,"The profile does not match this installer.");
        var launcher=Resource("EdgeNode.Launcher",4*1024*1024);
        var engine=Unpack(zip);
        ValidateRoot();
        using(var w=new WindowsFilters(false))Files.Require(!w.Installed&&!w.TrialRunning&&!Tunnel.Running(),
            "Use Disconnect or Emergency Recovery before reinstalling.");
        string stage=Files.Root+".install-"+Guid.NewGuid().ToString("N");
        string backup=Files.Root+".previous-"+Guid.NewGuid().ToString("N");
        bool old=Directory.Exists(Files.Root);
        Directory.CreateDirectory(stage);
        try{
            string priv=Path.Combine(stage,"Private");Private(priv);
            File.WriteAllText(Path.Combine(stage,"owner.txt"),Files.Id,Encoding.ASCII);
            File.WriteAllBytes(Path.Combine(stage,"EdgeNode.exe"),launcher);
            File.WriteAllBytes(Path.Combine(priv,"config.yaml"),profile);
            File.WriteAllBytes(Path.Combine(priv,"EdgeNodeCore.exe"),engine);
            File.WriteAllText(Path.Combine(priv,"engine.sha256"),Files.Hash(engine),Encoding.ASCII);
            Files.TestCore(priv);
            Swap(Files.Root,stage,backup,old);
        }finally{
            if(Directory.Exists(stage)){AssertNoForeignLinks(stage);Directory.Delete(stage,true);}
        }
        if(old){AssertNoForeignLinks(backup);Directory.Delete(backup,true);}
    }
    internal static void Swap(string root,string stage,string backup,bool old){
        if(old)Directory.Move(root,backup);
        try{Directory.Move(stage,root);}
        catch{if(old && !Directory.Exists(root))Directory.Move(backup,root);throw;}
    }
    static void Remove(){
        ValidateRoot();
        using(var w=new WindowsFilters(false)) Files.Require(!w.Installed && !w.TrialRunning && !Tunnel.Running(),"Disconnect first.");
        if(Directory.Exists(Files.Root))Directory.Delete(Files.Root,true);
    }
    internal static int AdminAction(string[] args){
        try {
            if(!Files.Admin)return 4;
            if(args.Length==1 && args[0]=="--remove"){
                Files.Locked(Remove);
            }else if(args.Length==2 && args[0]=="--install"){
                string path=Path.GetFullPath(args[1]);
                if(!GoodPath(path))return 5;
                byte[] zip=Files.Read(path,MaxZip);
                Verify(zip);
                Files.Locked(delegate{InstallCore(zip);});
            }else return 5;
            return 0;
        }catch(Exception e){
            System.Windows.Forms.MessageBox.Show(Files.Message(e),"EdgeNode Setup",System.Windows.Forms.MessageBoxButtons.OK,System.Windows.Forms.MessageBoxIcon.Warning);
            return 3;
        }
    }
    static bool GoodPath(string path){
        return Path.IsPathRooted(path)&&!path.StartsWith(@"\\")&&Path.GetExtension(path).Equals(".zip",StringComparison.OrdinalIgnoreCase)
            && new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Fixed && Files.Normal(path);
    }
    static void Apply(string args){
        var start=new ProcessStartInfo(Files.Exe,args){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory};
        using(var p=Process.Start(start)){
            p.WaitForExit();
            Files.Require(p.ExitCode==0,"Setup did not finish. Close EdgeNode and check Windows permissions before trying again.");
        }
    }
    internal static string DesktopFolder(){
        var desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        Files.Require(Directory.Exists(desktop),"The Desktop folder is unavailable.");
        return Path.Combine(desktop,"EdgeNode");
    }
    static void Shortcuts(bool remove,bool preview) {
        string dir=DesktopFolder();
        if(!Directory.Exists(dir)){
            if(remove||preview)return;
            Directory.CreateDirectory(dir);
        }
        Files.Require(Files.Normal(dir),"The Desktop EdgeNode folder must be a regular folder.");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
        try{
            for(int i=0;i<Names.Length;i++){
                string file=Path.Combine(dir,Names[i]+".lnk");
                if(!File.Exists(file) && (preview||remove))continue;
                if(File.Exists(file))Files.Require(Files.Normal(file),"A desktop link has an unexpected target.");
                dynamic link=shell.CreateShortcut(file);
                try {
                    if(File.Exists(file)&&!Files.Same((string)link.TargetPath,Files.Launcher)){
                        if(remove)continue;
                        throw new Notice("Desktop shortcut name already in use: "+Names[i]+". Move it before installing.");
                    }
                    if(preview)continue;
                    if(remove){File.Delete(file);continue;}
                    link.TargetPath=Files.Launcher;
                    link.Arguments=Args[i];
                    link.WorkingDirectory=Files.Root;
                    link.Description="EdgeNode | "+Names[i];
                    link.IconLocation=Files.Launcher+",0";
                    link.Save();
                    Files.Require(File.Exists(file),"Unable to create desktop shortcuts.");
                }finally{Marshal.FinalReleaseComObject(link);}
            }
        }finally{Marshal.FinalReleaseComObject(shell);}
        if(remove&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
    }
    internal static void Run(bool uninstall,Action<string> progress) {
        if(uninstall){
            progress("Waiting for administrator approval...");
            Apply("--remove");Shortcuts(true,false);return;
        }
        Shortcuts(false,true);
        string offline=Path.Combine(Path.GetDirectoryName(Files.Exe),Files.Archive);
        string temp=null;
        try{
            string zip=offline;
            if(!File.Exists(zip)){
                progress("Downloading Mihomo "+Files.Release+" from GitHub...");
                byte[] data;
                try{data=Download();}
                catch{throw new Notice("Download failed. Place the original ZIP beside Install.exe, then retry. See README.txt for the exact link.");}
                Verify(data);
                temp=Path.Combine(Path.GetTempPath(),"EdgeNode-"+Guid.NewGuid().ToString("N")+".zip");
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))f.Write(data,0,data.Length);
                zip=temp;
            }else{
                progress("Verifying the local engine archive...");
                Verify(Files.Read(zip,MaxZip));
            }
            Files.Require(GoodPath(zip),"Extract the installer and engine ZIP to a local drive.");
            progress("Verified. Approve Windows Setup to install the profile.");
            Apply("--install \""+zip+"\"");
            progress("Creating desktop shortcuts...");
            try{Shortcuts(false,false);}
            catch{throw new Notice("Installed. Desktop shortcuts were blocked. Open EdgeNode.exe in Program Files > EdgeNode to connect or recover.");}
        }finally{if(temp!=null)try{File.Delete(temp);}catch{}}
    }
}
}
#endif
