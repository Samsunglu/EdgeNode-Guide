using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace EdgeNode {
// Windows SDK fwpmu.h, fwpmtypes.h and fwptypes.h, x64 only.
// A private sublayer with soft exceptions. No other firewall rules are edited.
internal sealed class WindowsFilters : IDisposable {
    const string Dll="fwpuclnt.dll";
    const uint FilterMissing=0x80320003, LayerMissing=0x80320007;
    const uint Permit=0x1002, Block=0x1001, Eq=0, AllSet=6;
    static readonly Guid[] Connect={
        new Guid("c38d57d1-05a7-4c33-904f-7fbceee60e82"),
        new Guid("4a72393b-319f-44bc-84c3-ba54dcb3b6b4")};
    static readonly Guid NextHop=new Guid("93ae8f5b-7f6f-4719-98c8-14e97429ef04"),
      RemoteIP=new Guid("b235ae9a-1d64-49b8-a44c-5ff3d9095045"),
      App=new Guid("d78e1e87-8644-4ea5-9437-d809ecefc971"),
      Flags=new Guid("632ce23b-5167-435c-86d7-e903684aa80c"),
      Protocol=new Guid("3971ef2b-623e-4f9a-8cb1-6e79b806b9a7"),
      LocalPort=new Guid("0c1ba1af-5765-453f-af22-a8f791ac775b"),
      RemotePort=new Guid("c35a604d-d22b-4e1a-91b4-68f674ee674b");
    static readonly Guid TrialKey=new Guid("a76a020d-1d99-46fa-9ffc-8ecc9117aa6c");
    static readonly Guid LiveKey=new Guid("aa60d9ed-4a4b-4bbd-a5f6-e052abcd82cc");
    [StructLayout(LayoutKind.Sequential)] struct Display {
        [MarshalAs(UnmanagedType.LPWStr)] public string Name;
        [MarshalAs(UnmanagedType.LPWStr)] public string Description;
    }
    [StructLayout(LayoutKind.Sequential)] struct Session {
        public Guid Key; public Display Text;
        public uint Flags,Wait,Pid; public IntPtr Sid,User; public int Kernel;
    }
    [StructLayout(LayoutKind.Sequential)] struct Blob { public uint Size; public IntPtr Data; }
    [StructLayout(LayoutKind.Sequential)] struct Layer {
        public Guid Key; public Display Text; public uint Flags;
        public IntPtr Provider; public Blob Data; public ushort Weight;
    }
    [StructLayout(LayoutKind.Sequential)] struct Value {
        public uint Type; public IntPtr Data;
        public Value(uint type,long data){Type=type; Data=new IntPtr(data);}
    }
    [StructLayout(LayoutKind.Sequential)] struct Condition {
        public Guid Key; public uint Match; public Value Value;
        public Condition(Guid key,uint type,long data,uint match=Eq){Key=key; Match=match; Value=new Value(type,data);}
    }
    [StructLayout(LayoutKind.Sequential)] struct ActionValue { public uint Type; public Guid Id; }
    [StructLayout(LayoutKind.Sequential)] struct Filter {
        public Guid Key; public Display Text; public uint Flags; public IntPtr Provider;
        public Blob Data; public Guid Layer,Sub; public Value Weight;
        public uint Count; public IntPtr Conditions; public ActionValue Action;
        public ulong Context0,Context1; public IntPtr Reserved; public ulong Id; public Value ActualWeight;
    }
    [DllImport(Dll)] static extern uint FwpmEngineOpen0(IntPtr server,uint auth,IntPtr identity,ref Session session,out IntPtr engine);
    [DllImport(Dll)] static extern uint FwpmEngineClose0(IntPtr engine);
    [DllImport(Dll)] static extern uint FwpmTransactionBegin0(IntPtr engine,uint flags);
    [DllImport(Dll)] static extern uint FwpmTransactionCommit0(IntPtr engine);
    [DllImport(Dll)] static extern uint FwpmTransactionAbort0(IntPtr engine);
    [DllImport(Dll)] static extern uint FwpmSubLayerAdd0(IntPtr engine,ref Layer layer,IntPtr security);
    [DllImport(Dll)] static extern uint FwpmSubLayerGetByKey0(IntPtr engine,ref Guid key,out IntPtr result);
    [DllImport(Dll)] static extern uint FwpmSubLayerDeleteByKey0(IntPtr engine,ref Guid key);
    [DllImport(Dll)] static extern uint FwpmFilterGetByKey0(IntPtr engine,ref Guid key,out IntPtr result);
    [DllImport(Dll)] static extern uint FwpmFilterAdd0(IntPtr engine,ref Filter filter,IntPtr security,out ulong id);
    [DllImport(Dll)] static extern uint FwpmFilterDeleteByKey0(IntPtr engine,ref Guid key);
    [DllImport(Dll,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern uint FwpmGetAppIdFromFileName0(string path,out IntPtr app);
    [DllImport(Dll)] static extern void FwpmFreeMemory0(ref IntPtr p);
    internal static void Layout() {
        if(IntPtr.Size!=8 || Marshal.SizeOf(typeof(Filter))!=200 || Marshal.SizeOf(typeof(Layer))!=72 ||
           Marshal.SizeOf(typeof(Condition))!=40 || Marshal.SizeOf(typeof(Session))!=72 ||
           Marshal.OffsetOf(typeof(Filter),"Conditions").ToInt32()!=120 ||
           Marshal.OffsetOf(typeof(Filter),"Context0").ToInt32()!=152 ||
           Marshal.OffsetOf(typeof(Filter),"ActualWeight").ToInt32()!=184)
            throw new InvalidOperationException("Unsupported native layout.");
    }
    internal static Guid Key(bool trial,int n) {
        byte[] b=(trial?TrialKey:LiveKey).ToByteArray(); b[14]^=(byte)(n+1); return new Guid(b);
    }
    static void Check(uint code) {
        if(code!=0) throw new InvalidOperationException("WFP error 0x"+code.ToString("X8"));
    }
    IntPtr engine;
    readonly bool trial;
    Guid sub;
    public WindowsFilters(bool temporary) {
        Layout(); trial=temporary; sub=trial?TrialKey:LiveKey;
        Session s=new Session {Flags=trial?1u:0u,Wait=5000,Text=new Display{Name="EdgeNode"}};
        Check(FwpmEngineOpen0(IntPtr.Zero,10,IntPtr.Zero,ref s,out engine));
    }
    public void Dispose(){if(engine!=IntPtr.Zero){FwpmEngineClose0(engine);engine=IntPtr.Zero;}}
    void Atomic(Action task) {
        Check(FwpmTransactionBegin0(engine,0));
        try {task();Check(FwpmTransactionCommit0(engine));}
        catch {FwpmTransactionAbort0(engine);throw;}
    }
    bool HasLayer(Guid key) {
        IntPtr p; uint rc=FwpmSubLayerGetByKey0(engine,ref key,out p);
        if(rc==LayerMissing)return false;
        Check(rc); FwpmFreeMemory0(ref p); return true;
    }
    internal bool Installed {get{return HasLayer(LiveKey);}}
    internal bool LegacyActive {get{return HasLayer(new Guid("67ceba1f-ba88-4de0-b5d9-09a30c0dc256")) || HasLayer(new Guid("22e31dc0-8c37-46c0-a980-8652bc197ff2"));}}
    internal bool TrialRunning {get{return HasLayer(TrialKey);}}
    internal int Count(bool temp) {
        int count=0;
        for(int i=0;i<RuleCount;i++){
            Guid key=Key(temp,i); IntPtr p;
            uint rc=FwpmFilterGetByKey0(engine,ref key,out p);
            if(rc==FilterMissing)continue;
            Check(rc);
            try {
                Filter f=(Filter)Marshal.PtrToStructure(p,typeof(Filter));
                if(f.Sub!=(temp?TrialKey:LiveKey))throw new InvalidOperationException("Filter ownership mismatch.");
                count++;
            } finally {FwpmFreeMemory0(ref p);}
        }
        return count;
    }
    // Recovery does not require the VPN, its executable, network access or a backup.
    internal void Remove() {
        if(trial)throw new InvalidOperationException();
        Atomic(delegate{
            if(!HasLayer(LiveKey))return;
            Count(false);
            for(int i=0;i<RuleCount;i++){
                Guid k=Key(false,i); uint rc=FwpmFilterDeleteByKey0(engine,ref k);
                if(rc!=FilterMissing)Check(rc);
            }
            Check(FwpmSubLayerDeleteByKey0(engine,ref sub));
        });
        if(Installed)throw new InvalidOperationException("Check removal.");
    }
    internal const int RuleCount=8;
    void Add(int family,int number,int weight,bool allow,string label,params Condition[] conditions) {
        IntPtr ptr=IntPtr.Zero;
        try {
            if(conditions.Length>0) {
                int size=Marshal.SizeOf(typeof(Condition)); ptr=Marshal.AllocHGlobal(size*conditions.Length);
                for(int i=0;i<conditions.Length;i++) Marshal.StructureToPtr(conditions[i],IntPtr.Add(ptr,i*size),false);
            }
            var f=new Filter {
                Key=Key(trial,number), Layer=Connect[family],Sub=sub,
                Text=new Display {Name="EdgeNode "+(trial?"test ":"")+"IPv"+(family==0?"4 ":"6 ")+label},
                Count=(uint)conditions.Length,Conditions=ptr, Weight=new Value(1,weight),
                Action=new ActionValue{Type=allow?Permit:Block}
            };
            ulong id; Check(FwpmFilterAdd0(engine,ref f,IntPtr.Zero,out id));
        } finally {if(ptr!=IntPtr.Zero)Marshal.FreeHGlobal(ptr);}
    }
    // The destination is the configured public relay only, in host byte order.
    internal static long RelayNumber(string address) {
        var b=System.Net.IPAddress.Parse(address).GetAddressBytes();
        if(b.Length!=4) throw new InvalidOperationException();
        return ((long)b[0]<<24)|((long)b[1]<<16)|((long)b[2]<<8)|b[3];
    }
    void Tunnel(ulong luid) {
        if(luid==0) throw new InvalidOperationException("No interface.");
        IntPtr p=Marshal.AllocHGlobal(8);
        try {
            Marshal.WriteInt64(p,unchecked((long)luid));
            Add(0,7,14,true,"selected tunnel",new Condition(NextHop,4,p.ToInt64()));
        } finally { Marshal.FreeHGlobal(p); }
    }
    internal void Attach(ulong luid) {
        if(!trial)throw new InvalidOperationException();
        Atomic(delegate{
            Tunnel(luid);
            if(Count(true)!=RuleCount)throw new InvalidOperationException("Temporary filter count.");
        });
    }
    internal void Install(string core,string relay,ulong luid) {
        if(trial!=(luid==0))throw new InvalidOperationException();
        IntPtr app=IntPtr.Zero;
        try {
            Check(FwpmGetAppIdFromFileName0(core,out app));
            Atomic(delegate{
                if(HasLayer(LiveKey))throw new InvalidOperationException("Already active.");
                Layer layer=new Layer{Key=sub,Weight=0x2200,Text=new Display{Name=trial?"EdgeNode connecting":"EdgeNode session"}};
                Check(FwpmSubLayerAdd0(engine,ref layer,IntPtr.Zero));
                for(int v=0;v<=1;v++){
                    Add(v,v*3,15,true,"loopback",new Condition(Flags,3,1,AllSet));
                    Add(v,v*3+1,13,true,"DHCP",new Condition(Protocol,1,17),new Condition(LocalPort,2,v==0?68:546),new Condition(RemotePort,2,v==0?67:547));
                    Add(v,v*3+2,0,false,"other outbound connections");
                }
                Add(0,6,12,true,"relay only",new Condition(App,12,app.ToInt64()),
                    new Condition(Protocol,1,6),new Condition(RemoteIP,3,RelayNumber(relay)),new Condition(RemotePort,2,443));
                if(!trial)Tunnel(luid);
                if(Count(trial)!=(trial?7:RuleCount))throw new InvalidOperationException("Filter count mismatch.");
            });
        } finally {if(app!=IntPtr.Zero)FwpmFreeMemory0(ref app);}
    }
}
}
