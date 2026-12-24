using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Map = System.Collections.Generic.Dictionary<string,object>;
[assembly:System.Reflection.AssemblyTitle("Codex Desk")]
[assembly:System.Reflection.AssemblyProduct("Codex Desk")]
[assembly:System.Reflection.AssemblyVersion("1.3.0.0")]

partial class Desk : Form {
    static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexDesk");
    static string activeFile {get{return Path.Combine(root,"shared-active.txt");}}
    static string shared=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
    static string pending {get{return Path.Combine(root,"switch.pending");}}
    static string cli=LocationHint.Find();
#if INSTALLED
    static string data=Path.Combine(root,"Profiles");
#else
    static string data=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
#endif
    static void ImportProfiles(string source,string target) {
        if(!File.Exists(Path.Combine(source,".initialized"))) throw new Exception("请选择便携版里的 Data 文件夹。");
        if(Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar).Equals(Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)) throw new Exception("请另选便携版资料目录。");
        Directory.CreateDirectory(target);
        foreach(string dir in Directory.GetDirectories(source)) {
            Guid g;
            if(!Guid.TryParseExact(Path.GetFileName(dir),"N",out g) || !File.Exists(Path.Combine(dir,"label.txt")) || (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0) continue;
            string dest=Path.Combine(target,g.ToString("N"));
            Directory.CreateDirectory(dest);
            foreach(var name in new[]{"label.txt","email.txt","note.txt","removed"}) {
                string src=Path.Combine(dir,name),file=Path.Combine(dest,name);
                if(File.Exists(src) && !File.Exists(file) && (File.GetAttributes(src)&FileAttributes.ReparsePoint)==0) File.Copy(src,file);
            }
        }
        foreach(string file in Directory.GetFiles(source,"plus-*.txt")) {
            string name=Path.GetFileName(file),dest=Path.Combine(target,name);
            if(System.Text.RegularExpressions.Regex.IsMatch(name,@"^plus-[A-F0-9]{2}(-[A-F0-9]{2}){31}\.txt$") && !File.Exists(dest) && (File.GetAttributes(file)&FileAttributes.ReparsePoint)==0) File.Copy(file,dest);
        }
        File.WriteAllText(Path.Combine(target,".initialized"),"1");
    }
    static bool FirstRun() {
        if(File.Exists(Path.Combine(data,".initialized"))) return true;
        var choice=MessageBox.Show("是否从便携版复制账号资料、备注和日期？\n\n选择“是”后，请选中便携版的 Data 文件夹。\n选择“否”将使用本机已有资料。","Codex Desk · 首次启动",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);
        if(choice==DialogResult.No) return true;
        if(choice!=DialogResult.Yes) return false;
        using(var d=new FolderBrowserDialog{Description="请选择 CodexDesk 下的 Data 文件夹",ShowNewFolderButton=false}) {
            if(d.ShowDialog()!=DialogResult.OK) return false;
            ImportProfiles(d.SelectedPath,data);
        }
        return true;
    }
    static string original;
    static string Profile(string id) {
        string key=id=="default"?original:id;
        Guid g;
        if(!Guid.TryParseExact(key,"N",out g)) throw new Exception("资料编号无效");
        return Path.Combine(data,g.ToString("N"));
    }
    static string CachedEmail(string id) {
        string file=Path.Combine(Profile(id),"email.txt");
        return File.Exists(file)?File.ReadAllText(file).Trim():"";
    }
    static void RememberEmail(string id,string email) {
        if(!email.Contains("@") || email==CachedEmail(id)) return;
        File.WriteAllText(Path.Combine(Profile(id),"email.txt"),email);
    }
    static void PrepareData(string localEmail="") {
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(data);
        string mapping=Path.Combine(root,"original-id.txt");
        if(!File.Exists(mapping)) {
            string key=Guid.NewGuid().ToString("N");
            if(localEmail.Contains("@")) foreach(string dir in Directory.GetDirectories(data)) {
                Guid g;
                if(!Guid.TryParseExact(Path.GetFileName(dir),"N",out g) || File.Exists(Path.Combine(dir,"removed"))) continue;
                string id=g.ToString("N");
                if(!Directory.Exists(Home(id)) && File.Exists(Path.Combine(dir,"label.txt")) && string.Equals(CachedEmail(id),localEmail,StringComparison.OrdinalIgnoreCase)) {key=id;break;}
            }
            File.WriteAllText(mapping,key);
        }
        original=Guid.ParseExact(File.ReadAllText(mapping).Trim(),"N").ToString("N");
        var ids=new List<string>{"default"};
        foreach(string dir in Directory.GetDirectories(root)) {
            Guid g;
            if(Guid.TryParseExact(Path.GetFileName(dir),"N",out g) && File.Exists(Path.Combine(dir,"label.txt")) && !File.Exists(Path.Combine(dir,"removed"))) ids.Add(g.ToString("N"));
        }
        foreach(string id in ids) {
            string dir=Profile(id);
            Directory.CreateDirectory(dir);
            string label=Path.Combine(dir,"label.txt");
            if(File.Exists(label)) continue;
            string old=Path.Combine(root,"note-"+Path.GetFileName(Home(id))+".txt");
            if(File.Exists(old) && !File.Exists(NotePath(id))) File.Copy(old,NotePath(id));
            if(id=="default") File.WriteAllText(label,"原始账号");
            else File.Copy(Path.Combine(Home(id),"label.txt"),label);
        }
        string marker=Path.Combine(data,".initialized");
        if(!File.Exists(marker)) {
            foreach(string src in Directory.GetFiles(root,"plus-*.txt")) {
                var target=Path.Combine(data,Path.GetFileName(src));
                if(!File.Exists(target)) File.Copy(src,target);
            }
            File.WriteAllText(marker,"1");
        }
    }
    static string Home(string id) {
        if(id=="default") return Path.Combine(root,"original");
        Guid guid;
        if(!Guid.TryParseExact(id,"N",out guid)) throw new Exception("配置编号无效");
        return Path.Combine(root,id);
    }
    static string Active() {
        string id=File.Exists(activeFile)?File.ReadAllText(activeFile).Trim():"default";
        Home(id);
        return id;
    }
    static string AuthPath(string dir){return Path.Combine(dir,"auth.json");}
    static void Recover() {
        if(!File.Exists(pending)) return;
        var pair=File.ReadAllLines(pending);
        string old=AuthPath(Home(pair[0])), next=AuthPath(Home(pair[1]));
        if(!File.Exists(AuthPath(shared)) || File.Exists(old)==File.Exists(next))
            throw new Exception("上次切换未完成，已停止操作以保护登录文件。");
        string current=File.Exists(old)?pair[1]:pair[0];
        string tmp=activeFile+".tmp";
        File.WriteAllText(tmp,current);
        if(File.Exists(activeFile)) File.Replace(tmp,activeFile,null);
        else File.Move(tmp,activeFile);
        File.Delete(pending);
    }
    static void CheckSwap(string id) {
        string from=Active();
        if(from==id) return;
        string old=AuthPath(Home(from)),next=AuthPath(Home(id)),live=AuthPath(shared);
        Directory.CreateDirectory(Home(from));
        if(File.Exists(old) || !File.Exists(next) || !File.Exists(live))
            throw new Exception("登录文件缺失或冲突，已停止切换。请检查两个账号的登录状态。");
        foreach(string f in new[]{next,live}) {
            if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0 || !Path.GetPathRoot(f).Equals(Path.GetPathRoot(old),StringComparison.OrdinalIgnoreCase))
                throw new Exception("仅支持同一磁盘上的普通登录文件。");
        }
    }
    static void Swap(string id) {
        Recover();
        CheckSwap(id);
        string from=Active();
        if(from==id) return;
        string old=AuthPath(Home(from)),next=AuthPath(Home(id)),live=AuthPath(shared);
        File.WriteAllLines(pending,new[]{from,id});
        try {File.Replace(next,live,old);}
        finally {Recover();}
    }
    static ProcessStartInfo StartInfo(string id,string args,bool pipe) {
        if(!File.Exists(cli)) cli=LocationHint.Find();
        if(!File.Exists(cli)) throw new Exception("请先安装 Windows 版 Codex 桌面应用。");
        if(id!=Active()) Directory.CreateDirectory(Home(id));
        var s=new ProcessStartInfo(cli,args);
        s.UseShellExecute=false;
        s.CreateNoWindow=pipe;
        s.RedirectStandardInput=s.RedirectStandardOutput=s.RedirectStandardError=pipe;
        if(pipe) s.StandardOutputEncoding=Encoding.UTF8;
        s.EnvironmentVariables["CODEX_HOME"]=id==Active()?shared:Home(id);
        {
            foreach(var key in new[]{"OPENAI_API_KEY","CODEX_API_KEY","CODEX_ACCESS_TOKEN","CODEX_THREAD_ID","CODEX_INTERNAL_ORIGINATOR_OVERRIDE","CODEX_APP_SERVER_URL"}) s.EnvironmentVariables.Remove(key);
        }
        return s;
    }
    static object Get(Map m,string key) { object v; return m!=null && m.TryGetValue(key,out v)?v:null; }
    static string WindowText(Map w) {
        if(Get(w,"usedPercent")==null) return "暂无数据";
        double left=Math.Max(0,Math.Min(100,100-Convert.ToDouble(w["usedPercent"])));
        int minutes=Convert.ToInt32(Get(w,"windowDurationMins"));
        string period=minutes==10080?"每周":minutes==0?"窗口":minutes%60==0?minutes/60+" 小时":minutes+" 分钟";
        var reset=Get(w,"resetsAt");
        return period+"   剩余 "+left.ToString("0.#")+"%"+(reset==null?"":"\n"+new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Convert.ToDouble(reset)).ToLocalTime().ToString("MM-dd HH:mm")+" 重置");
    }
    static async Task<Map> Rpc(Process p,int id,string method,object args) {
        var json=new JavaScriptSerializer();
        var request=new Map{{"id",id},{"method",method}};
        if(args!=null) request["params"]=args;
        await p.StandardInput.WriteLineAsync(json.Serialize(request));
        while(true) {
            string line=await p.StandardOutput.ReadLineAsync();
            if(line==null) throw new Exception("CLI 已退出");
            var msg=json.Deserialize<Map>(line);
            if(!id.Equals(Get(msg,"id"))) continue;
            if(msg.ContainsKey("error")) throw new Exception("查询失败，请检查网络和授权");
            return msg["result"] as Map;
        }
    }
    class Status {
        public string name="未登录",plan="—",first="—",second="—",note="请登录";
    }
    static async Task Initialize(Process p) {
        await Rpc(p,1,"initialize",new {clientInfo=new {name="codex_desk",version="1.0"}});
        await p.StandardInput.WriteLineAsync("{\"method\":\"initialized\"}");
    }
    const string BillingUrl="https://chatgpt.com/#settings/Billing";
    static ProcessStartInfo LoginBrowser(string url,bool normal) {
        Uri uri;
        if(!Uri.TryCreate(url,UriKind.Absolute,out uri) || uri.Scheme!="https" || uri.Host!="auth.openai.com" || !uri.IsDefaultPort || uri.UserInfo!="" || url.Contains("\""))
            throw new Exception("授权地址无效，已停止登录。");
        return BrowserInfo(uri.AbsoluteUri,normal,true);
    }
    static ProcessStartInfo BrowserInfo(string url,bool normal,bool newWindow) {
        if(normal) return new ProcessStartInfo(url){UseShellExecute=true};
        foreach(var folder in new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.LocalApplicationData}) {
            string edge=Path.Combine(Environment.GetFolderPath(folder),@"Microsoft\Edge\Application\msedge.exe");
            if(File.Exists(edge)) return new ProcessStartInfo(edge,"--inprivate "+(newWindow?"--new-window ":"")+"\""+url+"\""){UseShellExecute=false};
        }
        throw new Exception("未找到 Microsoft Edge，已停止登录。");
    }
    Button cancelLogin=new Button{Text="取消登录",Visible=false,Bounds=new Rectangle(737,19,150,38),Anchor=AnchorStyles.Top|AnchorStyles.Right};
    TaskCompletionSource<bool> cancel;
    static async Task<bool> WaitLogin(Process p,string loginId) {
        var json=new JavaScriptSerializer();
        while(true) {
            var line=await p.StandardOutput.ReadLineAsync();
            if(line==null) throw new Exception("授权服务已退出");
            var msg=json.Deserialize<Map>(line);
            var data=Get(msg,"params") as Map;
            if((string)Get(msg,"method")=="account/login/completed" && loginId.Equals(Get(data,"loginId")))
                return true.Equals(Get(data,"success"));
        }
    }
    static bool OpenBilling(bool normal) {
        try {using(var browser=Process.Start(BrowserInfo(BillingUrl,normal,false))) {} return true;}
        catch {return false;}
    }
    async Task<string> BrowserLogin(string id,bool normal) {
        cancel=new TaskCompletionSource<bool>();
        cancelLogin.Visible=true;
        cancelLogin.BringToFront();
        using(var p=await Task.Run(()=>Process.Start(StartInfo(id,"app-server",true)))) {
            try {return await LoginFlow(p,normal).ConfigureAwait(false);}
            finally {StopLoginServer(p);}
        }
    }
    async Task<string> LoginFlow(Process p,bool normal) {
        p.BeginErrorReadLine();
        if(cancel.Task.IsCompleted || IsDisposed)return null;
        var start=BeginLogin(p);
        var ready=await Task.WhenAny(start,cancel.Task,Task.Delay(20000));
        if(ready==cancel.Task) return null;
        if(ready!=start) throw new Exception("启动授权超时");
        var result=await start;
        string key=(string)Get(result,"loginId");
        if(string.IsNullOrEmpty(key)) throw new Exception("未获取到登录编号");
        using(var browser=await Task.Run(()=>Process.Start(LoginBrowser((string)Get(result,"authUrl"),normal)))) {}
        if(IsDisposed || cancel.Task.IsCompleted)return null;
        hint.Text=normal?"请核对默认浏览器中的账号，再确认授权。":"请在 Edge InPrivate 窗口中完成授权。";
        var done=WaitLogin(p,key);
        var winner=await Task.WhenAny(done,cancel.Task,Task.Delay(TimeSpan.FromMinutes(10)));
        if(winner!=done) {
            await p.StandardInput.WriteLineAsync(new JavaScriptSerializer().Serialize(new {id=3,method="account/login/cancel",@params=new {loginId=key}}));
            await Task.WhenAny(done,Task.Delay(500));
            if(winner==cancel.Task) return null;
            throw new Exception("登录超时，请关闭授权页面后重试。");
        }
        if(!await done) throw new Exception("未完成登录，请关闭授权页面后重试。");
        if(cancel.Task.IsCompleted || IsDisposed) return null;
        cancelLogin.Visible=false;
        hint.Text="登录成功，正在核对邮箱…";
        try {
            var read=Rpc(p,3,"account/read",new {refreshToken=false});
            if(await Task.WhenAny(read,Task.Delay(6000))!=read) return "";
            return Convert.ToString(Get(Get(await read,"account") as Map,"email"))??"";
        } catch {return "";}
    }
    static async Task<Map> BeginLogin(Process p) {
        await Initialize(p);
        return await Rpc(p,2,"account/login/start",new {type="chatgpt"});
    }
    static async Task Read(Process p,Status s,bool identityOnly) {
        await Initialize(p);
        var a=Get(await Rpc(p,2,"account/read",new {refreshToken=false}),"account") as Map;
        if(a==null) return;
        s.name=Convert.ToString(Get(a,"email")??Get(a,"type")??"已登录");
        s.plan=Convert.ToString(Get(a,"planType")??"—");
        if(identityOnly)return;
        if(Convert.ToString(Get(a,"type"))=="apiKey"){ s.note="API 密钥无此额度"; return; }
        var result=await Rpc(p,3,"account/rateLimits/read",null);
        var quota=Get(result,"rateLimits") as Map;
        s.first=WindowText(Get(quota,"primary") as Map);
        s.second=WindowText(Get(quota,"secondary") as Map);
        s.note=DateTime.Now.ToString("HH:mm")+" 已更新";
    }
    static void StopLoginServer(Process p) {
        try {p.StandardInput.Close();} catch {}
        try {if(!p.WaitForExit(800))p.Kill();} catch {}
    }
    static async Task<Status> Query(string id,System.Threading.CancellationToken token=default(System.Threading.CancellationToken),bool identityOnly=false) {
        var s=new Status();
        s.name="未知";
        try {
            using(var p=Process.Start(StartInfo(id,"app-server",true))) {
                p.BeginErrorReadLine();
                try {
                    var task=Read(p,s,identityOnly);
                    if(await Task.WhenAny(task,Task.Delay(identityOnly?4000:25000,token))!=task) throw new Exception("查询超时");
                    await task;
                    if(s.name=="未知") s.name="未登录";
                } finally {
                    StopLoginServer(p);
                }
            }
        } catch(Exception ex) {s.note=ex.GetType()==typeof(Exception)?ex.Message:"无法读取，请检查 CLI";}
        return s;
    }

    static string DatePath(string email) {
        using(var h=System.Security.Cryptography.SHA256.Create())
            return Path.Combine(data,"plus-"+BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant())))+".txt");
    }
    static string DateText(string email) {
        if(!email.Contains("@")) return "—";
        string path=DatePath(email);
        if(!File.Exists(path)) return "点击记录";
        var fields=File.ReadAllLines(path);
        DateTime date;
        if(fields.Length!=2 || !DateTime.TryParseExact(fields[1],"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out date)) return "点击记录";
        int days=(date-DateTime.Today).Days;
        return fields[0]+" · "+(days<0?"待核对":days==0?"今天":days+" 天后")+"\n"+fields[1];
    }
    readonly Dictionary<string,Form> editors=new Dictionary<string,Form>();
    void ShowEditor(Form editor,string key) {
        Form existing;
        if(editors.TryGetValue(key,out existing)){
            editor.Dispose();existing.Show();existing.Activate();return;
        }
        editors.Add(key,editor);
        editor.FormClosed+=delegate{editors.Remove(key);};
        editor.StartPosition=FormStartPosition.Manual;
        editor.Location=new Point(Left+Math.Max(0,(Width-editor.Width)/2),Top+Math.Max(0,(Height-editor.Height)/2));
        StyleDialog(editor);
        if(editor.CancelButton!=null)((Button)editor.CancelButton).Click+=delegate{editor.Close();};
        editor.Show(this);
    }
    void EditDate(DataGridViewRow row,string loggedIn=null,bool normal=false,bool opened=true) {
        string email=loggedIn??Convert.ToString(row.Cells[1].Value);
        if(loggedIn==null) normal=normalLogin.Checked;
        if(!email.Contains("@")) throw new Exception("请先登录并刷新账号。");
        string path=DatePath(email);
        var f=new Form{Text=loggedIn==null?"Plus 订阅日期":"登录成功 · 请填写 Plus 到期日期",ClientSize=new Size(515,260),StartPosition=FormStartPosition.CenterParent,Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}; {
            var kind=new ComboBox{Bounds=new Rectangle(20,117,110,32),DropDownStyle=ComboBoxStyle.DropDownList};
            kind.Items.AddRange(new object[]{"续费","到期"}); kind.SelectedIndex=1;
            var picker=new DateTimePicker{Bounds=new Rectangle(145,117,190,32),Format=DateTimePickerFormat.Custom,CustomFormat="yyyy-MM-dd",ShowCheckBox=true,Checked=false};
            if(File.Exists(path)) {
                var data=File.ReadAllLines(path);
                DateTime date;
                if(data.Length==2 && DateTime.TryParse(data[1],out date)){picker.Value=date;picker.Checked=true;kind.SelectedIndex=data[0]=="到期"?1:0;}
            }
            var site=new Button{Text="打开账单页",Bounds=new Rectangle(20,200,125,36)};
            site.Click+=delegate {if(!OpenBilling(normal)) MessageBox.Show(f,"请在 ChatGPT 中打开设置 → 账单。");};
            var skip=new Button{Text="稍后填写",Bounds=new Rectangle(267,200,105,36),DialogResult=DialogResult.Cancel};
            var save=new Button{Text="保存",Bounds=new Rectangle(385,200,105,36)};
            var clear=new Button{Text="清除",Visible=File.Exists(path),Bounds=new Rectangle(160,200,95,36)};
            f.CancelButton=skip;
            f.Controls.AddRange(new Control[]{new Label{Text=email+"\n"+(opened?"请核对网页账号，在设置 → 账单查看日期。":"未能打开账单页，请点下方按钮重试。")+"\n若网页显示下次扣费日，请选择“续费”。",Bounds=new Rectangle(20,16,475,94)},kind,picker,site,skip,save,
                clear});
            Action<bool> commit=erase=>{
                try{
                    if(erase) File.Delete(path);
                    else File.WriteAllLines(path,new[]{kind.Text,picker.Value.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)});
                    foreach(DataGridViewRow item in table.Rows)
                        if(string.Equals(Value(item,1),email,StringComparison.OrdinalIgnoreCase))item.Cells[6].Value=DateText(email);
                    UpdateDashboard();f.Close();
                }catch(Exception ex){MessageBox.Show(f,ex.Message);}
            };
            save.Click+=delegate {if(picker.Checked)commit(false);else MessageBox.Show(f,"请先勾选并填写日期。");};
            clear.Click+=delegate{commit(true);};
            ShowEditor(f,path);
        }
    }
    static string NotePath(string id) {
        return Path.Combine(Profile(id),"note.txt");
    }
    static string ReadNote(string id) {
        string path=NotePath(id);
        return File.Exists(path)?File.ReadAllText(path):"";
    }
    static void ShowNote(DataGridViewRow row,string note) {
        var cell=row.Cells["memo"];
        string preview=note.Replace("\r","").Replace("\n","  ");
        cell.Value=note.Length==0?"添加备注":new string(preview.Take(38).ToArray())+(preview.Length>38?"…":"");
        cell.ToolTipText="点击编辑备注";
    }
    static void WriteNote(string id,string value) {
        var note=value;
        string path=NotePath(id);
        if(note.Length==0) File.Delete(path);
        else {
            string tmp=path+".tmp";
            File.WriteAllText(tmp,note);
            if(File.Exists(path)) File.Replace(tmp,path,null);
            else File.Move(tmp,path);
        }
    }
    static void SaveNote(DataGridViewRow row,string value) {
        WriteNote((string)row.Tag,value);
        ShowNote(row,value);
    }
    void EditNote(DataGridViewRow row) {
        var f=new Form{Text="编辑备注 · "+row.Cells[0].Tag,ClientSize=new Size(470,290),Font=Font,StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog}; {
            var box=new TextBox{Bounds=new Rectangle(18,50,434,168),Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,MaxLength=2000,Text=ReadNote((string)row.Tag)};
            var save=new Button{Text="保存",Bounds=new Rectangle(352,236,100,36)};
            var cancelButton=new Button{Text="取消",Bounds=new Rectangle(243,236,96,36),DialogResult=DialogResult.Cancel};
            f.Controls.AddRange(new Control[]{new Label{Text="留空保存可清除备注。备注以明文保存在资料目录。",Bounds=new Rectangle(18,14,440,32)},box,save,cancelButton});
            f.CancelButton=cancelButton;
            save.Click+=delegate {
                try {if(row.DataGridView==table)SaveNote(row,box.Text);f.Close();}
                catch(Exception ex){MessageBox.Show(f,"备注保存失败，请重试。\n"+ex.Message);}
            };
            ShowEditor(f,NotePath((string)row.Tag));
        }
    }
    DataGridView table=new SmoothGrid();
    CheckBox normalLogin=new CheckBox{Text="使用默认浏览器登录（普通窗口）",AutoSize=true,Location=new Point(790,32),Anchor=AnchorStyles.Top|AnchorStyles.Right};
    Label hint=new Label();
    Panel actions=new Panel();
    Color green=Color.FromArgb(0,112,93);
    string Selected {get{return table.CurrentRow==null?"default":(string)table.CurrentRow.Tag;}}
    Desk() {
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
#if INSTALLED
        Text="Codex Desk";
#else
        Text="Codex Desk   /   便携版";
#endif
        SetupDashboard();
        table.AllowUserToAddRows=table.AllowUserToDeleteRows=table.MultiSelect=table.RowHeadersVisible=table.EnableHeadersVisualStyles=false;
        table.ReadOnly=true; table.SelectionMode=DataGridViewSelectionMode.FullRowSelect;
        table.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
        int i=0;
        foreach(string h in new[]{"配置","登录账号","套餐","主要额度","次要额度","状态"}) {
            var c=table.Columns[table.Columns.Add("c"+i,h)];
            c.SortMode=DataGridViewColumnSortMode.NotSortable;
            c.FillWeight=new[]{28,1,9,16,16,12}[i++];
        }
        table.Columns.Add(new DataGridViewLinkColumn{HeaderText="订阅日期",FillWeight=16,LinkColor=green,ActiveLinkColor=green,VisitedLinkColor=green,TrackVisitedState=false});
        table.Columns.Add(new DataGridViewLinkColumn{Name="memo",HeaderText="备注",FillWeight=14,MinimumWidth=94,LinkColor=green,ActiveLinkColor=green,VisitedLinkColor=green,TrackVisitedState=false,LinkBehavior=LinkBehavior.HoverUnderline});
        table.Columns["memo"].DisplayIndex=2;
        table.Columns[1].Visible=false;
        table.Columns[0].HeaderText="账号";
        table.Columns[6].DisplayIndex=6;
        table.Columns[5].DisplayIndex=7;
        table.CellClick+=(sender,e)=>{
            if(e.RowIndex<0) return;
            try {
                if(e.ColumnIndex==6) EditDate(table.Rows[e.RowIndex]);
                if(e.ColumnIndex==table.Columns["memo"].Index) EditNote(table.Rows[e.RowIndex]);
            } catch(Exception ex){MessageBox.Show(ex.Message);}
        };
        Controls.Add(table);

        AddRow("default",File.ReadAllText(Path.Combine(Profile("default"),"label.txt")));
        foreach(string dir in Directory.GetDirectories(data)) {
            Guid g;
            if(Guid.TryParseExact(Path.GetFileName(dir),"N",out g) && g.ToString("N")!=original && File.Exists(Path.Combine(dir,"label.txt")) && !File.Exists(Path.Combine(dir,"removed"))) AddRow(g.ToString("N"),File.ReadAllText(Path.Combine(dir,"label.txt")));
        }
        Mark();
        Shown+=delegate {if(!previewMode) RefreshAll();};
        top.Controls.Add(cancelLogin);
        cancelLogin.Click+=delegate {if(cancel!=null) cancel.TrySetResult(true);};
        if(!previewMode && !consoleMode && Environment.GetCommandLineArgs().Length==1) {
            InitTray();
            Shown+=delegate{ListenCommands();};
        }
    }
    void AddRow(string id,string label) {
        var row=table.Rows[table.Rows.Add(label,"—","—","—","—","待查询")];
        row.Tag=id; row.Cells[0].Tag=label;
        string email=CachedEmail(id);
        if(email!=""){row.Cells[1].Value=email;row.Cells[6].Value=DateText(email);}
        try {ShowNote(row,ReadNote(id));}
        catch(IOException) {row.Cells["memo"].Value="读取失败";}
        catch(UnauthorizedAccessException) {row.Cells["memo"].Value="无读取权限";}
        if(id==Active()) table.CurrentCell=row.Cells[0];
    }
    void Mark() {
        hint.Text="";
        activeId=Active();
        foreach(DataGridViewRow row in table.Rows) {
            bool current=(string)row.Tag==activeId;
            row.Cells[0].Value=(current?"●  ":"")+row.Cells[0].Tag;
            if(current) currentRow=row;
        }
        UpdateDashboard();
    }
    sealed class Lookup {
        internal readonly System.Threading.CancellationTokenSource stop=new System.Threading.CancellationTokenSource();
        internal Task done;
    }
    readonly Dictionary<string,Lookup> lookups=new Dictionary<string,Lookup>();
    readonly System.Threading.SemaphoreSlim slots=new System.Threading.SemaphoreSlim(3);
    Func<string,System.Threading.CancellationToken,Task<Status>> fetch=(id,token)=>Query(id,token);
    string authId,switchId;
    bool Busy(string id){return id==authId || (switchId!=null && (id==switchId || id==activeId));}
    Task StopLookup(string id) {
        Lookup work;
        if(!lookups.TryGetValue(id,out work))return Task.FromResult(0);
        work.stop.Cancel();
        return work.done;
    }
    void RefreshAll() {
        if(installing || IsDisposed)return;
        var rows=table.Rows.Cast<DataGridViewRow>().OrderByDescending(r=>r==currentRow).ToArray();
        foreach(var row in rows)QueueLookup(row);
    }
    void QueueLookup(DataGridViewRow row) {
        string id=(string)row.Tag;
        if(Busy(id) || lookups.ContainsKey(id) || row.DataGridView!=table)return;
        var work=new Lookup();
        lookups.Add(id,work);
        work.done=RefreshRow(row,id,work);
    }
    async Task RefreshRow(DataGridViewRow row,string id,Lookup work) {
        var token=work.stop.Token;
        object previous=row.Cells[5].Value;
        try {
            refresh.Text="刷新中…";
            row.Cells[5].Value="排队中…";
            await slots.WaitAsync(token);
            Status s;
            try {
                token.ThrowIfCancellationRequested();
                row.Cells[5].Value="查询中…";
                s=await Task.Run(()=>fetch(id,token),token);
            } finally {slots.Release();}
            token.ThrowIfCancellationRequested();
            if(IsDisposed || row.DataGridView!=table)return;
            row.Cells[1].Tag=s.name;
            RememberEmail(id,s.name);
            string cached=CachedEmail(id);
            if(s.name=="未登录")s.note=id=="default"?"请登录桌面版":"请重新登录";
            row.Cells[1].Value=(s.name=="未知" || s.name=="未登录") && cached!=""?cached:s.name;
            row.Cells[2].Value=s.plan;
            row.Cells[3].Value=s.first;row.Cells[4].Value=s.second;row.Cells[5].Value=s.note;
            row.Cells[6].Value=DateText(Convert.ToString(row.Cells[1].Value));
            if(row==currentRow)summary.Invalidate();
        } catch(OperationCanceledException) {
            if(!IsDisposed && row.DataGridView==table)row.Cells[5].Value=previous;
        } catch(Exception) {
            if(!IsDisposed && row.DataGridView==table)row.Cells[5].Value="读取失败";
        } finally {
            lookups.Remove(id);work.stop.Dispose();
            if(!IsDisposed && lookups.Count==0){refresh.Text="刷新全部";refresh.Enabled=!installing;}
        }
    }
    static string CreateProfile(string label,string note) {
        string id=Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(Home(id));
        Directory.CreateDirectory(Profile(id));
        WriteNote(id,note);
        File.WriteAllText(Path.Combine(Profile(id),"label.txt"),label.Trim());
        return id;
    }
    void Add() {
        var f=new Form{Text="添加账号",ClientSize=new Size(470,354),StartPosition=FormStartPosition.CenterParent,Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}; {
            var box=new TextBox{Bounds=new Rectangle(18,46,434,30),MaxLength=32,TabIndex=0};
            var memo=new TextBox{Bounds=new Rectangle(18,116,434,134),Multiline=true,AcceptsReturn=true,MaxLength=2000,ScrollBars=ScrollBars.Vertical,TabIndex=1};
            var ok=new Button{Text="创建账号配置",Bounds=new Rectangle(310,300,142,38),Enabled=false,TabIndex=2};
            var back=new Button{Text="取消",Bounds=new Rectangle(197,300,100,38),DialogResult=DialogResult.Cancel,TabIndex=3};
            f.Controls.AddRange(new Control[]{box,memo,ok,back,
                new Label{Text="配置名称（必填）",Bounds=new Rectangle(18,15,430,28)},
                new Label{Text="备注（选填）",Bounds=new Rectangle(18,86,430,28)},
                new Label{Text="备注以明文保存，请勿填写密码或密钥。",Bounds=new Rectangle(18,259,435,30),ForeColor=Color.SlateGray}});
            f.AcceptButton=ok; f.CancelButton=back;
            box.TextChanged+=delegate {ok.Enabled=!string.IsNullOrWhiteSpace(box.Text);};

            ok.Click+=delegate {
                if(box.Text.Contains("----")) {MessageBox.Show(f,"只需填写配置名称");return;}
                try {
                    string id=CreateProfile(box.Text,memo.Text);
                    AddRow(id,box.Text.Trim());
                    table.CurrentCell=table.Rows[table.Rows.Count-1].Cells[0];
                    UpdateDashboard();f.Close();
                    if(authId==null && switchId==null)hint.Text="配置已创建。需要授权时请点击“登录 / 续期”。";
                }
                catch(Exception ex){MessageBox.Show(f,"创建失败，请重试。\n"+ex.Message);}
            };
            ShowEditor(f,"add");
        }
    }
    async void Auth(string action) {
        string id=Selected;
        if(id==Active() || id=="default") {MessageBox.Show("为保护当前及原始账号，请在桌面端续期当前账号。");return;}
        if(action=="logout" && MessageBox.Show("退出该配置？本地会话和配置仍会保留。","退出账号",MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
        if(authId!=null || Busy(id) || installing){MessageBox.Show(this,"当前有登录或退出操作，请稍后重试。");return;}
        var row=table.CurrentRow;
        authId=id;UpdateDashboard();
        try {
            await StopLookup(id);
            if(IsDisposed)return;
            if(action=="login") {
                bool normal=normalLogin.Checked;
                normalLogin.Visible=false;
                hint.Text="正在准备登录…";

                var email=await BrowserLogin(id,normal);
                if(email==null || IsDisposed || cancel.Task.IsCompleted) return;
                hint.Text="登录成功，请核对账单日期。";
                bool opened=await Task.Run(()=>OpenBilling(normal));
                if(IsDisposed)return;
                if(!email.Contains("@")) {
                    MessageBox.Show(this,"登录成功，但暂未读到邮箱。请刷新后点击对应账号的 Plus 日期填写。");
                    return;
                }
                row.Cells[1].Value=email;
                RememberEmail(id,email);
                EditDate(row,email,normal,opened);
                return;
            }
            hint.Text="正在退出…";
            using(var p=await Task.Run(()=>Process.Start(StartInfo(id,action,false)))) {
                await Task.Run(()=>p.WaitForExit());
                if(!IsDisposed && p.ExitCode!=0) MessageBox.Show("操作未完成，请检查登录终端或重试。");
            }
        } catch(Exception e) {MessageBox.Show(e.Message);}
        finally {cancel=null;authId=null;if(!IsDisposed){cancelLogin.Visible=false;normalLogin.Visible=true;if(switchId==null)hint.Text="";UpdateDashboard();QueueLookup(row);}}
    }
    void RemoveProfile() {
        string id=Selected;
        if(Busy(id) || installing)return;
        if(id=="default" || id==Active()) throw new Exception("无法移除默认或正在使用的配置，请先切换。");
        if((string)table.CurrentRow.Cells[1].Tag!="未登录") throw new Exception("请先退出该账号并刷新。");
        if(MessageBox.Show("从列表移除该配置？本地历史记录仍会保留。","移除配置",MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
        File.WriteAllText(Path.Combine(Profile(id),"removed"),"");
        Lookup pendingLookup;
        if(lookups.TryGetValue(id,out pendingLookup))pendingLookup.stop.Cancel();
        table.Rows.Remove(table.CurrentRow);
        UpdateDashboard();
    }
    static string DesktopExe() {
        if(!File.Exists(cli)) cli=LocationHint.Find();
        if(!File.Exists(cli)) throw new Exception("请先安装 Windows 版 Codex 桌面应用。");
        var dir=Directory.GetParent(Path.GetDirectoryName(cli));
        if(dir!=null && Path.GetFileName(Path.GetDirectoryName(cli)).Equals("resources",StringComparison.OrdinalIgnoreCase)) {
            foreach(var name in new[]{"ChatGPT.exe","Codex.exe"}) {
                string exe=Path.Combine(dir.FullName,name);
                if(File.Exists(exe)) return exe;
            }
        }
        throw new Exception("未找到 Codex 桌面程序，请检查安装状态。");
    }
    static ProcessStartInfo DesktopInfo(string id,string project) {
        var s=StartInfo(id,"",false);
        s.FileName=DesktopExe();
        s.WorkingDirectory=project;
        s.EnvironmentVariables.Remove("CODEX_THREAD_ID");
        s.EnvironmentVariables.Remove("ELECTRON_RUN_AS_NODE");
        s.EnvironmentVariables.Remove("CODEX_ELECTRON_USER_DATA_PATH");
        s.EnvironmentVariables["CODEX_HOME"]=shared;
        return s;
    }
    static bool DesktopRunning(string exe,bool close) {
        bool found=false;
        int session;
        using(var current=Process.GetCurrentProcess()) session=current.SessionId;
        foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))) using(p) {
            try {
                if(p.SessionId!=session ||
                   !string.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase)) continue;
                found=true;
                if(close && p.MainWindowHandle!=IntPtr.Zero) p.CloseMainWindow();
            } catch(InvalidOperationException) {}
        }
        return found;
    }
    async void SwitchDesktop() {
        try {await SwitchTo(table.CurrentRow,false);}
        catch(Exception e) {if(!IsDisposed) MessageBox.Show(this,e.Message,"切换桌面账号");}
    }
    async Task SwitchTo(DataGridViewRow target,bool fromCommand) {
        string id=(string)target.Tag;
        string label=target.Cells[0].Tag.ToString();
        if(switchId!=null || Busy(id) || installing)throw new Exception("账号操作正在进行，请稍后重试。");
        if(id==Active())return;
        switchId=id;UpdateDashboard();
        try {
            await Task.WhenAll(StopLookup(id),StopLookup(activeId));
            if(IsDisposed)return;
            var info=await Task.Run(()=>DesktopInfo(id,Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
            hint.Text="正在检查目标账号…";
            if(!await Task.Run(()=>SignedIn(id))) throw new Exception("目标账号未登录，请先完成登录 / 续期。");
            CheckSwap(id);
            if(IsDisposed) return;
            if(!fromCommand && MessageBox.Show(this,"将用「"+label+"」登录并重启桌面版，共用原有本地历史。请先结束任务并关闭 CLI。继续对话时，历史上下文可能发送到新账号所在的工作区。继续吗？","切换桌面账号",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK) return;
            if(await Task.Run(()=>DesktopRunning(info.FileName,false))) {
                hint.Text="等待桌面版退出…";
                await Task.Run(()=>DesktopRunning(info.FileName,true));
                while(true) {
                    for(int i=0;i<16 && await Task.Run(()=>DesktopRunning(info.FileName,false));i++) await Task.Delay(300);
                    if(IsDisposed) return;
                    if(!await Task.Run(()=>DesktopRunning(info.FileName,false))) break;
                    if(fromCommand)throw new Exception("请从托盘彻底退出 Codex 桌面客户端后重试。");
                    if(MessageBox.Show(this,"桌面版仍在运行。请从系统托盘彻底退出 Codex / ChatGPT，再点“重试”。","等待退出",MessageBoxButtons.RetryCancel)!=DialogResult.Retry) return;
                }
            }
            hint.Text="正在启动桌面版…";
            string previous=Active();
            Swap(id);
            try {
            if(!await Task.Run(()=>SignedIn(id))) throw new Exception("切换后的登录状态无效。");
            using(var app=Process.Start(info)) {
                for(int i=0;i<60;i++) {
                    await Task.Delay(500);
                    app.Refresh();
                    if(app.HasExited) throw new Exception("桌面版已退出，未确认切换，请检查客户端。");
                    if(app.MainWindowHandle!=IntPtr.Zero) {
                        return;
                    }
                }
                throw new Exception("未检测到新窗口，请核对桌面版账号。");
            }
            } catch {
                if(!DesktopRunning(info.FileName,false)) Swap(previous);
                throw;
            }
        } finally {switchId=null;if(!IsDisposed){Mark();if(!consoleMode && currentRow!=null)QueueLookup(currentRow);}}
    }
    static bool SignedIn(string id) {
        using(var p=Process.Start(StartInfo(id,"login status",true))) {
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            if(!p.WaitForExit(10000)){p.Kill();throw new Exception("登录状态检查超时");}
            return p.ExitCode==0;
        }
    }
    static int ResponsivenessTest(){
        root=Path.Combine(Path.GetTempPath(),"DeskAsync-"+Guid.NewGuid().ToString("N"));
        data=Path.Combine(root,"profiles");PrepareData();
        for(int i=0;i<8;i++)CreateProfile("Sample"+i,"");
        previewMode=true;Application.EnableVisualStyles();
        using(var f=new Desk()){
            f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-6000,-6000);f.ShowInTaskbar=false;
            f.Show();Application.DoEvents();
            int running=0,peak=0,calls=0;
            object gate=new object();
            f.fetch=async (id,token)=>{
                lock(gate){calls++;peak=Math.Max(peak,++running);}
                try {await Task.Delay(400,token);return new Status{name="demo@example.org",plan="Plus",note="OK"};}
                finally{lock(gate)running--;}
            };
            var watch=Stopwatch.StartNew();
            System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            f.RefreshAll();f.RefreshAll();
            var row=f.table.Rows[1];f.table.CurrentCell=row.Cells[0];
            if(!f.add.Enabled || !f.change.Enabled || !f.login.Enabled || !f.more.Enabled || !f.table.Enabled || !f.refresh.Enabled)return 71;
            f.Add();f.EditNote(row);f.EditDate(row,"demo@example.org",false,true);
            if(!f.Enabled || f.editors.Count!=3)return 75;
            foreach(var editor in f.editors.Values.ToArray())editor.Close();
            SaveNote(row,"edited");
            f.AddRow(CreateProfile("Added",""),"Added");
            f.authId=(string)row.Tag;
            var stop=f.StopLookup(f.authId);
            f.table.CurrentCell=f.table.Rows[2].Cells[0];
            if(!f.change.Enabled || !f.add.Enabled)return 72;
            int ticks=0;
            using(var timer=new Timer{Interval=30}){
                timer.Tick+=delegate{ticks++;};timer.Start();
                while(f.lookups.Count!=0 && watch.ElapsedMilliseconds<6000){Application.DoEvents();System.Threading.Thread.Sleep(5);}
            }

            if(!stop.IsCompleted || f.lookups.Count!=0 || !f.refresh.Enabled || ticks<5 || peak!=3 || calls>9)return 73;
            if(ReadNote(f.authId)!="edited" || Value(row,5)=="OK" || Value(f.table.Rows[2],5)!="OK")return 74;
            File.WriteAllText(Path.Combine(Path.GetTempPath(),"DeskAsyncResult.txt"),"ms="+watch.ElapsedMilliseconds+", peak="+peak+", ticks="+ticks+", calls="+calls);
        }
        return 0;
    }
    [STAThread] static int Main(string[] args) {
#if CLI
        return CommandMain(args);
#else
        try {
            if(args.Length==1 && args[0]=="--async-test") return ResponsivenessTest();
            if(args.Length==1 && args[0]=="--tray-test") return TrayTest();
            if(args.Length==1 && args[0]=="--preview") return Preview();
            if(args.Length==1 && args[0]=="--date-test") {
                root=Path.Combine(Path.GetTempPath(),"CodexDeskTest",Guid.NewGuid().ToString("N"));
                data=Path.Combine(root,"portable");
                PrepareData();
                var login=LoginBrowser("https://auth.openai.com/",false);
                var bill=BrowserInfo(BillingUrl,false,false);
                if(login.FileName!=bill.FileName || !bill.Arguments.Contains("--inprivate") || bill.Arguments.Contains("--new-window") || !bill.Arguments.Contains(BillingUrl)) return 21;
                if(!BrowserInfo(BillingUrl,true,false).UseShellExecute || BrowserInfo(BillingUrl,true,false).FileName!=BillingUrl) return 22;
                var address="demo@example.org";
                var id=CreateProfile("demo","创建时填写");
                using(var first=new Desk()) {
                    if((string)first.table.Rows[1].Cells["memo"].Value!="创建时填写") return 26;
                    SaveNote(first.table.Rows[0],"原始备注");
                    SaveNote(first.table.Rows[1],"临时");
                    SaveNote(first.table.Rows[1],"多行\r\n测试");
                    File.WriteAllText(activeFile,id);
                    first.Mark();
                }
                using(var second=new Desk()) {
                    if(second.table.Columns["memo"].DisplayIndex!=2 || ReadNote(id)!="多行\r\n测试" || (string)second.table.Rows[0].Cells["memo"].Value!="原始备注") return 24;
                    SaveNote(second.table.Rows[1],"");
                    if(File.Exists(NotePath(id)) || ReadNote("default")!="原始备注") return 25;
                }
                File.WriteAllLines(DatePath(address),new[]{"到期","2026-12-24"});
                using(var form=new Desk()) {
                    var row=form.table.Rows[0];
                    form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-6000,-6000);
                    form.EditDate(row,address,false,true);
                    ((Button)form.editors[DatePath(address)].CancelButton).PerformClick();
                    if(!DateText(address).Contains("2026-12-24")) return 23;
                }
                return 0;
            }
            if(args.Length==1 && args[0]=="--test") {
                root=Path.Combine(Path.GetTempPath(),"CodexDeskTest",Guid.NewGuid().ToString("N"));
                data=Path.Combine(root,"portable");
                PrepareData();
                shared=Path.Combine(root,"shared");
                Directory.CreateDirectory(shared);
                string a=new string('a',32),b=new string('b',32);
                Directory.CreateDirectory(Home(a));
                if(StartInfo(a,"",false).EnvironmentVariables["CODEX_HOME"]==Home(b)) return 2;
                var w=new JavaScriptSerializer().Deserialize<Map>("{\"windowDurationMins\":300,\"usedPercent\":31,\"resetsAt\":1800000000}");
                if(!WindowText(w).Contains("69%") || !WindowText(w).Contains("重置")) return 3;
                if(Query(a).Result.name!="未登录" || SignedIn(a)) return 4;
                using(var p=Process.Start(StartInfo(a,"app-server",true))) {
                    p.BeginErrorReadLine();
                    var r=BeginLogin(p).Result;
                    var browser=LoginBrowser((string)r["authUrl"],false);
                    var normal=LoginBrowser((string)r["authUrl"],true);
                    if(!normal.UseShellExecute || !normal.FileName.StartsWith("https://auth.openai.com/")) return 15;
                    var privateBill=BrowserInfo(BillingUrl,false,false);
                    if(privateBill.FileName!=browser.FileName || !privateBill.Arguments.Contains("--inprivate") || privateBill.Arguments.Contains("--new-window") || !privateBill.Arguments.Contains(BillingUrl)) return 19;
                    var defaultBill=BrowserInfo(BillingUrl,true,false);
                    if(!defaultBill.UseShellExecute || defaultBill.FileName!=BillingUrl) return 20;
                    File.WriteAllLines(DatePath("demo@example.org"),new[]{"续费",DateTime.Today.ToString("yyyy-MM-dd")});
                    if(!DateText("Demo@example.org").Contains("今天") || DateText("other@example.org")!="点击记录") return 16;
                    if(!browser.Arguments.StartsWith("--inprivate --new-window ")) return 7;
                    var stopped=Rpc(p,3,"account/login/cancel",new {loginId=r["loginId"]}).Result;
                    if((string)stopped["status"]!="canceled") return 8;
                    p.StandardInput.Close();
                    if(!p.WaitForExit(2000)) p.Kill();
                }
                
                File.WriteAllText(AuthPath(shared),"original");
                File.WriteAllText(AuthPath(Home(a)),"second");
                File.WriteAllText(Path.Combine(shared,"state.sqlite"),"unchanged");
                Directory.CreateDirectory(Path.Combine(shared,"sessions"));
                var history=Path.Combine(shared,"sessions","example.jsonl");
                File.WriteAllText(history,"session");
                using(var form=new Desk()) {
                    form.AddRow(a,"Demo");
                    form.table.CurrentCell=form.table.Rows[1].Cells[0];
                    var desktop=DesktopInfo(form.Selected,root);
                    if(desktop.EnvironmentVariables["CODEX_HOME"]!=shared || desktop.EnvironmentVariables.ContainsKey("CODEX_ELECTRON_USER_DATA_PATH") || desktop.FileName==cli) return 9;
                    if(DesktopInfo("default",root).EnvironmentVariables.ContainsKey("CODEX_ELECTRON_USER_DATA_PATH")) return 10;
                    DesktopRunning(desktop.FileName,false);
                    Swap(form.Selected);
                    if(Active()!=a || File.ReadAllText(AuthPath(shared))!="second" || StartInfo(a,"",true).EnvironmentVariables["CODEX_HOME"]!=shared) return 5;
                    File.WriteAllText(AuthPath(shared),"renewed");
                    form.table.CurrentCell=form.table.Rows[0].Cells[0];
                    Swap(form.Selected);
                    if(Active()!="default" || File.ReadAllText(AuthPath(shared))!="original" || File.ReadAllText(AuthPath(Home(a)))!="renewed" || File.ReadAllText(Path.Combine(shared,"state.sqlite"))!="unchanged") return 6;
                    File.WriteAllLines(pending,new[]{"default",a});
                    File.Replace(AuthPath(Home(a)),AuthPath(shared),AuthPath(Home("default")));
                    Recover();
                    if(Active()!=a) return 11;
                    Swap("default");
                    if(File.ReadAllText(history)!="session") return 12;
                    try {Swap(b);return 13;} catch(IOException){throw;} catch(Exception){}
                    if(Active()!="default" || File.ReadAllText(AuthPath(shared))!="original") return 14;
                }
                return 0;
            }
            if(args.Length==1 && args[0]=="--portable-test") {
                if(!File.Exists(DesktopExe())) return 31;
                string test=Path.Combine(Path.GetTempPath(),"CodexDeskTest",Guid.NewGuid().ToString("N"));
                root=Path.Combine(test,"old");
                data=Path.Combine(test,"app","Data");
                string id=Guid.NewGuid().ToString("N");
                Directory.CreateDirectory(Home(id));
                File.WriteAllText(Path.Combine(Home(id),"label.txt"),"Test");
                File.WriteAllText(Path.Combine(root,"note-"+id+".txt"),"  多行\r\n测试  ");
                File.WriteAllText(Path.Combine(Home(id),"unrelated.txt"),"ignored");
                PrepareData();
                RememberEmail(id,"test@example.org");
                RememberEmail("default","original@example.org");
                File.WriteAllLines(DatePath(CachedEmail(id)),new[]{"到期","2027-01-01"});
                if(ReadNote(id)!="  多行\r\n测试  " || Directory.GetFiles(data,"unrelated.txt",SearchOption.AllDirectories).Length>0) return 32;
                root=Path.Combine(test,"new");
                var other=Path.Combine(test,"another place","Data");
                Directory.CreateDirectory(Path.GetDirectoryName(other));
                ImportProfiles(data,other);
                data=other;
                PrepareData("original@example.org");
                using(var form=new Desk()) {
                    if(form.table.Rows.Count!=2 || ReadNote(id)!="  多行\r\n测试  " || Directory.Exists(Home(id))) return 33;
                    if(!DateText(CachedEmail(id)).Contains("2027-01-01") || CachedEmail("default")!="original@example.org") return 34;
                    if(Active()!="default" || (string)form.table.Rows[1].Cells[1].Value!="test@example.org") return 35;
                }
                return 0;
            }
            if(args.Length!=0) return 2;
            Directory.CreateDirectory(root);
            FileStream instanceLock;
            try {instanceLock=new FileStream(Path.Combine(root,"shared.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException){
                try {using(var signal=System.Threading.EventWaitHandle.OpenExisting(ShowEvent)){signal.Set();return 0;}}
                catch(System.Threading.WaitHandleCannotBeOpenedException){MessageBox.Show("请先关闭其他版本的 Codex Desk。");return 1;}
            }
            using(var guard=instanceLock) {
            Recover();
#if INSTALLED
            if(!FirstRun()) return 0;
#endif
            string email="";
            if(!File.Exists(Path.Combine(root,"original-id.txt")) && Directory.Exists(data) && File.Exists(AuthPath(shared)) && Active()=="default") {
                email=Query("default",System.Threading.CancellationToken.None,true).GetAwaiter().GetResult().name;
            }
            PrepareData(email);
            Application.EnableVisualStyles();
            Application.Run(new Desk());
            }
            return 0;
        } catch(Exception e) {if(args.Length==0) MessageBox.Show(e.Message);return 1;}
#endif
    }
}
