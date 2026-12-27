using System;
using System.IO;
using System.Runtime.InteropServices;
class MonoHost {
    const string Lib = "mono-2.0-bdwgc.dll";
    [DllImport(Lib)] static extern void mono_set_dirs(string assemblyDir,string configDir);
    [DllImport(Lib)] static extern void mono_set_assemblies_path(string path);
    [DllImport(Lib)] static extern IntPtr mono_jit_init_version(string name,string version);
    [DllImport(Lib)] static extern IntPtr mono_domain_assembly_open(IntPtr domain,string file);
    [DllImport(Lib)] static extern int mono_jit_exec(IntPtr domain,IntPtr assembly,int argc,string[] argv);
    static int Main(string[] args) {
        mono_set_dirs(args[0],args[1]);
        mono_set_assemblies_path(args[0]+";"+args[2]+";"+Path.GetDirectoryName(args[3]));
        IntPtr domain=mono_jit_init_version("OfflineChecks","v4.0.30319");
        if(domain==IntPtr.Zero) return 2;
        IntPtr assembly=mono_domain_assembly_open(domain,args[3]);
        if(assembly==IntPtr.Zero)return 3;
        return mono_jit_exec(domain,assembly,1,new string[]{args[3]});
    }
}
