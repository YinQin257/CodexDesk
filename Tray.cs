using System;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

partial class Desk {
    const string ShowEvent=@"Local\CodexDesk.Restore.42597563";
    const string Repo="YinQin257/CodexDesk";
    static readonly Version LocalVersion=new Version(Application.ProductVersion);
    static readonly HttpClient client=new HttpClient{Timeout=TimeSpan.FromSeconds(60)};
    readonly Timer periodic=new Timer{Interval=12*60*60*1000};
    readonly Timer wake=new Timer{Interval=400};
    System.Threading.EventWaitHandle signal;
    NotifyIcon tray;
    bool quitting,checking,installing=false,explained;
    LinkLabel versionLink;
    Release available;
    class Release {
        public Version version;
        public string file,url,hash;
    }
    void RestoreWindow(){
        if(IsDisposed || quitting)return;
        if(!Visible)Show();
        if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
        Activate();
        foreach(var editor in editors.Values)editor.Show();
    }
    void Quit(){
        if(installing || !Enabled || switchId!=null) {
            RestoreWindow();return;
        }
        quitting=true;Close();
    }
    void InitTray(){
        signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,ShowEvent);
        wake.Tick+=delegate{if(signal.WaitOne(0))RestoreWindow();};
        var menu=new ContextMenuStrip{ShowImageMargin=false,Font=F(14)};
        menu.Items.Add("打开 Codex Desk",null,delegate{RestoreWindow();});
        menu.Items.Add("刷新额度",null,delegate{if(Enabled && actions.Enabled)RefreshAll();});
        menu.Items.Add("检查更新",null,delegate{RestoreWindow();CheckUpdate(true);});
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出程序",null,delegate{Quit();});
        tray=new NotifyIcon{Text="Codex Desk "+LocalVersion.ToString(3),Icon=Icon,ContextMenuStrip=menu};
        tray.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)RestoreWindow();};
        tray.BalloonTipClicked+=delegate{RestoreWindow();if(available!=null)OfferUpdate();};
        versionLink=new LinkLabel{Text="v"+LocalVersion.ToString(3)+"  ·  检查更新",Bounds=new Rectangle(239,25,210,27),
            LinkColor=green,LinkBehavior=LinkBehavior.HoverUnderline,Font=F(13),TextAlign=ContentAlignment.MiddleLeft};
        top.Controls.Add(versionLink);
        versionLink.LinkClicked+=delegate{if(available!=null)OfferUpdate();else CheckUpdate(true);};
        periodic.Tick+=delegate{CheckUpdate(false);};
        Shown+=delegate{tray.Visible=true;wake.Start();periodic.Start();if(!previewMode)CheckUpdate(false);};
        FormClosing+=(s,e)=>{
            if(!quitting && e.CloseReason==CloseReason.UserClosing){
                e.Cancel=true;foreach(var editor in editors.Values)editor.Hide();Hide();
                if(!explained){
                    explained=true;
                    tray.ShowBalloonTip(3000,"Codex Desk 正在后台运行","双击图标恢复窗口，右键选择“退出程序”即可关闭。",ToolTipIcon.Info);
                }
                return;
            }
            if(cancel!=null)cancel.TrySetResult(true);
            foreach(var lookup in new System.Collections.Generic.List<Lookup>(lookups.Values))lookup.stop.Cancel();
        };
        FormClosed+=delegate{
            wake.Dispose();periodic.Dispose();signal.Dispose();
            tray.Visible=false;tray.Dispose();menu.Dispose();
        };
    }
    static Release ParseRelease(string json) {
        var data=new JavaScriptSerializer().DeserializeObject(json) as Map;
        if(!false.Equals(Get(data,"draft")) || !false.Equals(Get(data,"prerelease")))return null;
        string tag=Convert.ToString(Get(data,"tag_name"));
        Version v;
        if(!tag.StartsWith("v") || !Version.TryParse(tag.Substring(1),out v) || v.Build<0 || tag!="v"+v.ToString(3))throw new FormatException();
        if(v<=LocalVersion)return null;
        string file="CodexDesk-"+v.ToString(3)+".msi";
        string url="https://github.com/"+Repo+"/releases/download/"+tag+"/"+file;
        foreach(object item in (Get(data,"assets") as object[] ?? new object[0])){
            var asset=item as Map;
            string digest=Convert.ToString(Get(asset,"digest"));
            if(file.Equals(Get(asset,"name")) && url.Equals(Get(asset,"browser_download_url")) &&
               System.Text.RegularExpressions.Regex.IsMatch(digest,@"^sha256:[a-fA-F0-9]{64}$"))
                return new Release{version=v,file=file,url=url,hash=digest.Substring(7)};
        }
        throw new InvalidDataException("发布页缺少可校验的安装包。");
    }
    async void CheckUpdate(bool manual){
        if(checking || installing || IsDisposed)return;
        checking=true;versionLink.Text="正在检查更新…";
        try {
            using(var req=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/repos/"+Repo+"/releases/latest")){
                req.Headers.UserAgent.ParseAdd("CodexDesk/"+LocalVersion.ToString(3));
                using(var res=await client.SendAsync(req)){
                    res.EnsureSuccessStatusCode();
                    var result=ParseRelease(await res.Content.ReadAsStringAsync());
                    if(IsDisposed || quitting)return;
                    bool fresh=result!=null && (available==null || available.version!=result.version);
                    available=result;
                    if(result==null && manual)MessageBox.Show(this,"当前已是最新版本。","Codex Desk");
                    if(result!=null && manual)OfferUpdate();
                    else if(fresh)tray.ShowBalloonTip(5000,"发现新版本 "+result.version,"点击查看更新，或在主窗口中选择更新。",ToolTipIcon.Info);
                }
            }
        }catch(Exception e){if(manual && !IsDisposed)MessageBox.Show(this,"检查更新失败，请稍后重试。\n"+e.Message);}
        finally{checking=false;if(!IsDisposed && !installing)VersionCaption();}
    }
    void VersionCaption(){
        versionLink.Text=available==null?"v"+LocalVersion.ToString(3)+"  ·  检查更新":"更新到 v"+available.version;
    }
#if INSTALLED
    async void OfferUpdate(){
#else
    void OfferUpdate(){
#endif
        if(available==null || installing || !Enabled)return;
        var release=available;
#if INSTALLED
        if(!actions.Enabled || switchId!=null || authId!=null){MessageBox.Show(this,"请在当前操作完成后点击顶部更新。");return;}
        if(MessageBox.Show(this,"下载并升级到 "+release.version+"？下载完成后管理器将退出，升级完成后请从开始菜单重新打开。","Codex Desk",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        installing=true;actions.Enabled=false;versionLink.Text="正在下载更新…";
        try{
            var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"CodexDesk-"+Guid.NewGuid().ToString("N")));
            string path=Path.Combine(dir.FullName,release.file);
            byte[] bytes=await client.GetByteArrayAsync(release.url);
            if(IsDisposed || quitting)return;
            using(var h=System.Security.Cryptography.SHA256.Create()){
                if(!String.Equals(BitConverter.ToString(h.ComputeHash(bytes)).Replace("-",""),release.hash,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("安装包校验失败。");
            }
            File.WriteAllBytes(path,bytes);
            using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/i \""+path+"\" /passive /norestart"){UseShellExecute=false})){}
            quitting=true;Close();
        }catch(Exception e){if(!IsDisposed)MessageBox.Show(this,"更新未能启动。\n"+e.Message);}
        finally{installing=false;if(!IsDisposed){actions.Enabled=true;VersionCaption();}}
#else
        if(MessageBox.Show(this,"发现新版本 "+release.version+"。当前为便携版，是否打开 GitHub 发布页？","Codex Desk",MessageBoxButtons.YesNo)==DialogResult.Yes)
            try{Process.Start("https://github.com/"+Repo+"/releases/latest");}catch(Exception e){MessageBox.Show(this,e.Message);}
#endif
    }
    static int TrayTest(){
        string name="CodexDesk-9.0.0.msi";
        string json=new JavaScriptSerializer().Serialize(new {draft=false,prerelease=false,tag_name="v9.0.0",assets=new[]{new{name=name,browser_download_url="https://github.com/"+Repo+"/releases/download/v9.0.0/"+name,digest="sha256:"+new string('a',64)}}});
        if(ParseRelease(json)==null || ParseRelease(json.Replace("9.0.0","1.1.0"))!=null)return 51;
        try{ParseRelease(json.Replace("github.com","example.com"));return 52;}catch(InvalidDataException){}
        previewMode=true;
        root=Path.Combine(Path.GetTempPath(),"DeskTrayTest-"+Guid.NewGuid().ToString("N"));
        data=Path.Combine(root,"data");PrepareData();Application.EnableVisualStyles();
        using(var f=new Desk()){
            f.InitTray();f.explained=true;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-6000,-6000);
            f.Show();Application.DoEvents();f.Close();
            if(f.Visible || f.IsDisposed || !f.tray.Visible)return 53;
            f.RestoreWindow();if(!f.Visible)return 54;
            f.Quit();if(!f.IsDisposed)return 55;
        }
        return 0;
    }
}
