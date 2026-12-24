using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

partial class Desk {
    static bool consoleMode=false;
    const string Help=@"Codex Desk 1.3.0
  codexdesk-cli list [--json]
  codexdesk-cli current [--json]
  codexdesk-cli add <配置名> [--note <备注>] [--login] [--normal]
  codexdesk-cli login <配置名、邮箱或 ID> [--normal]
  codexdesk-cli switch <配置名、邮箱或 ID> [--yes]

--login   添加后立即打开官方授权页
--normal  使用默认浏览器，默认使用 Edge 无痕窗口
--yes     确认重启桌面版并继续使用本机历史
不要将密码或密钥作为命令行参数。";
    static string PipeName(){
        return "CodexDesk.v1."+WindowsIdentity.GetCurrent().User.Value+"."+System.Diagnostics.Process.GetCurrentProcess().SessionId;
    }
    static string Safe(string value){
        return new string(value.Select(c=>char.IsControl(c)?' ':c).ToArray());
    }
    static int Output(string response){
        if(response.StartsWith("ERR ")){Console.Error.WriteLine(response.Substring(4));return 1;}
        Console.WriteLine(response);return 0;
    }
    static int CommandMain(string[] args) {
        try{
            Console.OutputEncoding=new UTF8Encoding(false);
            if(args.Length==0 || new[]{"help","--help","-h"}.Contains(args[0])){Console.WriteLine(Help);return 0;}
            if(args[0]=="switch" && args.Length==2){
                if(Console.IsInputRedirected)throw new Exception("非交互切换需要 --yes。");
                Console.Error.Write("切换到「"+Safe(args[1])+"」并重启 Codex？请先保存任务，后续对话可能向新账号发送原有上下文。 [y/N] ");
                if(!string.Equals(Console.ReadLine(),"y",StringComparison.OrdinalIgnoreCase))return 2;
                args=args.Concat(new[]{"--yes"}).ToArray();
            }
            if(args[0]=="login" || (args[0]=="add" && args.Contains("--login")))
                Console.Error.WriteLine("请在浏览器完成官方授权。");
            consoleMode=true;
            Directory.CreateDirectory(root);
            FileStream guard;
            try{guard=new FileStream(Path.Combine(root,"shared.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException){
                using(var pipe=new NamedPipeClientStream(".",PipeName(),PipeDirection.InOut,PipeOptions.None,TokenImpersonationLevel.Identification)){
                    try{pipe.Connect(2500);}catch(TimeoutException){throw new Exception("另一版本或命令正在占用本机资料，请稍后重试或退出旧版托盘程序。");}
                    var json=new JavaScriptSerializer();
                    new BinaryWriter(pipe).Write(json.Serialize(new{directory=Path.GetFullPath(data),args=args}));
                    return Output(new BinaryReader(pipe).ReadString());
                }
            }
            using(guard){
                Recover();
#if INSTALLED
                if(!File.Exists(Path.Combine(data,".initialized")))throw new Exception("请先启动一次安装版 Codex Desk，完成便携资料迁移选择。");
#endif
                PrepareData();
                Application.EnableVisualStyles();
                using(var form=new Desk()){
                    var handle=form.Handle;
                    int result=1;
                    form.BeginInvoke(new Action(async delegate{
                        try {result=Output(await form.ExecuteCommand(args));}
                        finally {Application.ExitThread();}
                    }));
                    Application.Run();
                    return result;
                }
            }
        }catch(Exception e){Console.Error.WriteLine(Safe(e.Message));return 1;}
    }
    public class Request { public string directory {get;set;} public string[] args {get;set;} }
    async void ListenCommands(){
        var user=WindowsIdentity.GetCurrent().User;
        var acl=new PipeSecurity();
        acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
        acl.AddAccessRule(new PipeAccessRule(user,PipeAccessRights.FullControl,AccessControlType.Allow));
        while(!IsDisposed && !quitting){
            try{
                using(var pipe=new NamedPipeServerStream(PipeName(),PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,acl)){
                    await Task.Factory.FromAsync(pipe.BeginWaitForConnection,pipe.EndWaitForConnection,null);
                    var read=Task.Run(()=>new BinaryReader(pipe).ReadString());
                    if(await Task.WhenAny(read,Task.Delay(5000))!=read)continue;
                    var request=new JavaScriptSerializer().Deserialize<Request>(await read);
                    string reply=string.Equals(request.directory,Path.GetFullPath(data),StringComparison.OrdinalIgnoreCase)
                        ?await ExecuteCommand(request.args):"ERR 正在运行的管理器使用另一份资料。请使用对应版本的命令行工具。";
                    await Task.Run(()=>new BinaryWriter(pipe).Write(reply));
                }
            }catch(Exception){}
            if(!IsDisposed)await Task.Delay(40);
        }
    }
    DataGridViewRow ResolveRow(string key){
        var rows=table.Rows.Cast<DataGridViewRow>();
        var exact=rows.FirstOrDefault(r=>String.Equals((string)r.Tag,key,StringComparison.OrdinalIgnoreCase));
        if(exact!=null)return exact;
        var matches=rows.Where(r=>string.Equals((string)r.Cells[0].Tag,key,StringComparison.OrdinalIgnoreCase) ||
            (key.Contains("@") && string.Equals(Value(r,1),key,StringComparison.OrdinalIgnoreCase))).ToArray();
        if(matches.Length!=1)throw new Exception(matches.Length==0?"找不到账号，请运行 list。":"匹配多个账号，请使用 list 中的 ID。");
        return matches[0];
    }
    async Task<string> ExecuteCommand(string[] args){
        try {
            if(quitting || installing || !Enabled)throw new Exception("管理器正忙，请稍后重试。");
            string cmd=args[0];
            if(cmd=="list" || cmd=="current"){
                if(args.Length>2 || (args.Length==2 && args[1]!="--json"))throw new Exception(Help);
                string current=Active();
                var rows=table.Rows.Cast<DataGridViewRow>().Where(r=>cmd=="list" || (string)r.Tag==current)
                    .Select(r=>new{id=(string)r.Tag,name=(string)r.Cells[0].Tag,email=CachedEmail((string)r.Tag),active=(string)r.Tag==current}).ToArray();
                if(args.Length==2)return new JavaScriptSerializer().Serialize(rows);
                return "  ID\t配置名称\t上次登录邮箱\n"+string.Join("\n",rows.Select(r=>(r.active?"* ":"  ")+r.id+"\t"+Safe(r.name)+"\t"+Safe(r.email)));
            }
            if(args.Length<2 || string.IsNullOrWhiteSpace(args[1]))throw new Exception(Help);
            string key=args[1].Trim();
            if(cmd=="switch"){
                if(args.Length!=3 || args[2]!="--yes")throw new Exception(Help);
                var target=ResolveRow(key);
                if((string)target.Tag==Active())return "该账号已在使用中。";
                await SwitchTo(target,true);
                return "已切换到 "+Safe((string)target.Cells[0].Tag);
            }
            if(cmd!="add" && cmd!="login")throw new Exception(Help);
            bool loginNow=cmd=="login",normal=false;
            string note="";
            for(int i=2;i<args.Length;i++){
                if(args[i]=="--login" && cmd=="add")loginNow=true;
                else if(args[i]=="--normal")normal=true;
                else if(args[i]=="--note" && cmd=="add" && i+1<args.Length)note=args[++i];
                else throw new Exception(Help);
            }
            if(normal && !loginNow)throw new Exception("--normal 需要配合登录操作。");
            DataGridViewRow row;
            if(cmd=="add"){
                if(key.Length>32 || key.Contains("----") || key.Any(char.IsControl) || note.Length>2000)throw new Exception("配置名最多 32 字，备注最多 2000 字。");
                if(table.Rows.Cast<DataGridViewRow>().Any(r=>string.Equals((string)r.Cells[0].Tag,key,StringComparison.OrdinalIgnoreCase) || string.Equals((string)r.Tag,key,StringComparison.OrdinalIgnoreCase)))throw new Exception("配置名已存在，请换一个名称。");
                string created=CreateProfile(key,note);
                AddRow(created,key);row=table.Rows[table.Rows.Count-1];UpdateDashboard();
                if(!loginNow)return "已添加 "+Safe(key)+"  ID "+created;
            }else row=ResolveRow(key);
            string id=(string)row.Tag;
            if(id=="default" || id==Active())throw new Exception("当前或原始账号请在桌面应用中登录。");
            if(authId!=null || Busy(id))throw new Exception("账号操作正在进行，请稍后运行 login。");
            authId=id;UpdateDashboard();
            try{
                await StopLookup(id);
                normalLogin.Visible=false;
                var email=await BrowserLogin(id,normal);
                if(email==null)throw new Exception("已取消登录，配置仍保留。");
                RememberEmail(id,email);
                return "登录成功 "+Safe(email);
            }finally{
                authId=null;cancel=null;normalLogin.Visible=true;cancelLogin.Visible=false;
                if(!consoleMode && !IsDisposed){Mark();QueueLookup(row);}
            }
        }catch(Exception ex){return "ERR "+Safe(ex.Message);}
    }
}
