using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;

static class LocationHint {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint length,IntPtr buffer);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagePathByFullName(string name,ref uint length,StringBuilder path);
    public static string Find() {
        const string family="OpenAI.Codex_2p2nqsd0c76g0";
        uint n=0,size=0;
        if(GetPackagesByPackageFamily(family,ref n,IntPtr.Zero,ref size,IntPtr.Zero)!=122) return "";
        IntPtr names=Marshal.AllocHGlobal(checked((int)n*IntPtr.Size));
        IntPtr buffer=Marshal.AllocHGlobal(checked((int)size*2));
        try {
            if(GetPackagesByPackageFamily(family,ref n,names,ref size,buffer)!=0) return "";
            Version best=new Version(0,0);
            string selected="";
            for(int i=0;i<n;i++) {
                string name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(names,i*IntPtr.Size));
                var parts=name.Split('_');
                Version version;
                if(parts.Length<2 || !Version.TryParse(parts[1],out version) || version<best) continue;
                uint len=0;
                if(GetPackagePathByFullName(name,ref len,null)!=122) continue;
                var path=new StringBuilder((int)len);
                if(GetPackagePathByFullName(name,ref len,path)!=0) continue;
                string app=Path.Combine(path.ToString(),"app");
                string cli=Path.Combine(app,"resources","codex.exe");
                if(File.Exists(cli) && (File.Exists(Path.Combine(app,"ChatGPT.exe")) || File.Exists(Path.Combine(app,"Codex.exe")))) {
                    selected=cli;
                    best=version;
                }
            }
            return selected;
        } finally {Marshal.FreeHGlobal(buffer);Marshal.FreeHGlobal(names);}
    }
}
