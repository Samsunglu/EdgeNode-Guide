using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows.Forms;
namespace EdgeNode {
internal class Window : Form {
    static readonly Color Ink=Color.FromArgb(21,43,59), Teal=Color.FromArgb(1,104,97);
    static readonly Font Body=new Font("Segoe UI",10.5f);
    Label title, copy, footer;
    Button primary, other;
    ProgressBar bar;
    bool working;
    string action;
    Label TextAt(string text,int x,int y,int w,int h,Font font,Color color) {
        var label=new Label{Text=text,Location=new Point(x,y),Size=new Size(w,h),Font=font,ForeColor=color,
            TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
        Controls.Add(label);return label;
    }
    Button MakeButton(int x,int width,bool major){
        var b=new Button{Location=new Point(x,272),Size=new Size(width,43),Font=new Font("Segoe UI",10.5f,FontStyle.Bold),
            FlatStyle=FlatStyle.Flat,ForeColor=major?Color.White:Ink,BackColor=major?Teal:Color.FromArgb(227,235,237),
            UseVisualStyleBackColor=false,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;Controls.Add(b);return b;
    }
    internal Window(string arg){
        SuspendLayout();
        action=arg;
        Text="EdgeNode   /   Windows"; BackColor=Color.FromArgb(248,250,250);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(572,350);FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;
        Icon=Icon.ExtractAssociatedIcon(Files.Exe);
        TextAt("EDGENODE     /     WINDOWS",32,21,490,25,new Font("Segoe UI",10,FontStyle.Bold),Teal);
        title=TextAt("",30,52,510,49,new Font("Segoe UI",20,FontStyle.Bold),Ink);
        copy=TextAt("",32,104,508,100,Body,Ink);
        bar=new ProgressBar{Location=new Point(34,215),Size=new Size(504,5),Style=ProgressBarStyle.Marquee,Visible=false};
        Controls.Add(bar);
        footer=TextAt("",32,226,510,30,new Font("Segoe UI",9f),Color.FromArgb(65,88,102));
        primary=MakeButton(342,196,true);other=MakeButton(32,190,false);
        primary.Click+=delegate{if(action=="done")Close();else Begin(action);};
        other.Click+=delegate{
#if INSTALLER
            if(MessageBox.Show(this,"Disconnect first. Remove EdgeNode, its local profile and desktop shortcuts? The original ZIP will remain.","Remove EdgeNode",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Begin("remove");
#else
            Begin("recover");
#endif
        };
        AcceptButton=primary;
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(working && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        ResumeLayout(true);
        Shown+=delegate{StartScreen();};
    }
    void StartScreen(){
#if INSTALLER
        bool installed=File.Exists(Files.Launcher);
        title.Text=installed?"Manage EdgeNode":"Set up EdgeNode";
        copy.Text="Install a private connection and four desktop shortcuts. Setup verifies the official Mihomo engine and asks Windows for approval. Your current VPN, time zone and browser settings stay unchanged.";
        footer.Text="No connection starts during setup. Keep this installer private.";
        primary.Text=installed?"Repair installation":"Install";
        other.Text="Remove";other.Visible=installed;
#else
        if(action!="home"){Begin(action);return;}
        title.Text="EdgeNode tools";
        copy.Text="Close other VPNs before connecting. Disconnect with the desktop shortcut, or use Emergency Recovery here to stop EdgeNode and remove its filters.";
        primary.Text="Connect";other.Text="Emergency Recovery";action="connect";
        footer.Text="Connections affect the entire PC until disconnected or restarted.";
#endif
    }
    void Progress(string s){
        if(!IsDisposed)BeginInvoke(new Action(delegate{copy.Text=s;}));
    }
    void Begin(string job){
        working=true;primary.Visible=other.Visible=false;bar.Visible=true;
        copy.Text="Checking Windows...";
#if INSTALLER
        title.Text=job=="remove"?"Removing EdgeNode":"Setting up EdgeNode";
        footer.Text="Keep this window open until setup finishes.";
#else
        title.Text=(job=="connect"?"Connecting":job=="status"?"Checking connection":"Restoring network");
        footer.Text="Wait for Connected before using sensitive apps.";
#endif
        var worker=new Thread(delegate(){
            string message="",heading=""; bool success=false;
            try{
#if INSTALLER
                Setup.Run(job=="remove",Progress);
                heading=job=="remove"?"EdgeNode removed":"Ready to connect";
                message=job=="remove"?"The installed profile and app were removed. Delete your private setup ZIP and extracted installer if no longer needed.":
                    "Quit any other VPN or proxy first. Open EdgeNode on your desktop and double-click Connect. Wait for Connected before using the network.";
#else
                Files.Locked(delegate{Connection.Run(job,Progress);});
                bool stop=job=="disconnect"||job=="recover";
                heading=stop?"Disconnected":"Connected";
                message=stop?Connection.Offline:Connection.Online;
#endif
                success=true;
            }catch(Exception e){
                message=Files.Message(e);
#if INSTALLER
                heading="Setup did not finish";
#else
                heading=message==Connection.Offline?"Disconnected":"Not verified";
                if(!(e is Notice))message+=" "+Tunnel.Rescue;
#endif
            }
            if(!IsDisposed)BeginInvoke(new Action(delegate{
                working=false;action="done";bar.Visible=false;title.Text=heading;
                title.ForeColor=success?Teal:Color.FromArgb(161,70,20);
                copy.Text=message;
                primary.Visible=true;primary.Text="Close";primary.Focus();
#if INSTALLER
                footer.Text=success?(job=="remove"?"Regular network access is possible.":"Keep the installer for repair or removal."):"See README.txt for offline setup and recovery.";
                if(success && job!="remove")try{Process.Start(new ProcessStartInfo(Setup.DesktopFolder()){UseShellExecute=true});}catch{}
#else
                footer.Text=success&&heading=="Connected"?"IPv4 checked via HTTPS. Recheck WebRTC separately in your browser.":"This tool does not change Windows time zone or proxy settings.";
#endif
            }));
        });
        worker.SetApartmentState(ApartmentState.STA);worker.Start();
    }
    [STAThread] public static int Main(string[] args){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
#if INSTALLER
        if(args.Length>0)return Setup.AdminAction(args);
        string job="install";
#else
        string job=args.Length==1?args[0]:"home";
#endif
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try{
            WindowsFilters.Layout();
            Application.Run(new Window(job));return 0;
        }catch{MessageBox.Show("Could not open EdgeNode. Close other VPNs or restart Windows.","EdgeNode");return 1;}
    }
}
}
