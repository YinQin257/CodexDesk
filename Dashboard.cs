using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

partial class Desk {
    class SmoothGrid:DataGridView { public SmoothGrid(){DoubleBuffered=true;} }
    class Surface:Panel { public Surface(){DoubleBuffered=true;ResizeRedraw=true;} }
    static bool previewMode;
    string activeId;
    DataGridViewRow currentRow;
    readonly Surface summary=new Surface();
    readonly Label count=new Label(),selection=new Label();
    readonly Panel top=new Panel();
    Button change,login,more,refresh,add;
    readonly Color ink=Hex("16313A"),muted=Hex("61767D"),edge=Hex("E0E9E9");
    static Color Hex(string h){return ColorTranslator.FromHtml("#"+h);}
    static Font F(int px,bool bold=false){return new Font("Microsoft YaHei UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    static void Txt(Graphics g,string t,int x,int y,int w,int h,int size,Color c,bool bold=false,bool right=false){
        if(w<=0)return;
        using(var f=F(size,bold)) TextRenderer.DrawText(g,t,f,new Rectangle(x,y,w,h),c,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|(right?TextFormatFlags.Right:TextFormatFlags.Left));
    }
    static GraphicsPath Rounded(RectangleF r,float d){
        var path=new GraphicsPath();
        d=Math.Min(d,Math.Min(r.Width,r.Height));
        path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
        path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    static void Fill(Graphics g,Color color,int x,int y,int w,int h,int d){
        if(w<=0)return;
        using(var p=Rounded(new Rectangle(x,y,w,h),d))
        using(var brush=new SolidBrush(color))g.FillPath(brush,p);
    }
    static void StyleDialog(Form f){
        f.BackColor=Hex("F5F9F9");f.ForeColor=Hex("18313A");
        foreach(Control c in f.Controls) {
            var b=c as Button;if(b==null)continue;
            bool main=b.Text=="保存" || b.Text=="创建账号配置";
            b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderColor=main?Hex("007563"):Hex("D6E2E2");
            b.BackColor=main?Hex("007563"):Color.White;b.ForeColor=main?Color.White:f.ForeColor;b.Cursor=Cursors.Hand;
        }
    }
    Button Command(Panel parent,string text,Action click,int x,int y,int w,bool primary=false){
        var b=new Button{Text=text,Bounds=new Rectangle(x,y,w,38),Anchor=AnchorStyles.Top|AnchorStyles.Right,
            Font=F(14,true),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,BackColor=primary?green:Color.White,ForeColor=primary?Color.White:ink};
        b.FlatAppearance.BorderColor=primary?green:Hex("D4E1E2");
        b.FlatAppearance.MouseOverBackColor=primary?Hex("005F52"):Hex("ECF6F4");
        b.Click+=delegate {try{click();}catch(Exception e){MessageBox.Show(this,e.Message,"Codex Desk");}};
        parent.Controls.Add(b);return b;
    }
    void SetupDashboard(){
        DoubleBuffered=true;Font=new Font("Microsoft YaHei UI",10);
        BackColor=Hex("F3F7F7");ForeColor=ink;green=Hex("007967");
        ClientSize=new Size(1200,688);MinimumSize=new Size(1020,625);
        StartPosition=FormStartPosition.CenterScreen;
        var horizontal=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        top.SetBounds(0,0,1200,76);top.Anchor=horizontal;top.BackColor=Color.White;Controls.Add(top);
        top.Paint+=delegate(object sender,PaintEventArgs e){
            e.Graphics.DrawIcon(Icon,new Rectangle(30,17,42,42));
            Txt(e.Graphics,"Codex Desk",84,12,205,50,24,ink,true);
            using(var pen=new Pen(edge))e.Graphics.DrawLine(pen,0,75,top.Width,75);
        };
        normalLogin.Text="使用默认浏览器登录";normalLogin.Font=F(14);normalLogin.ForeColor=muted;
        normalLogin.AutoSize=false;normalLogin.Bounds=new Rectangle(737,20,178,36);top.Controls.Add(normalLogin);
        refresh=Command(top,"刷新全部",RefreshAll,926,19,108);
        add=Command(top,"＋ 添加账号",Add,1046,19,124,true);
        cancelLogin.SetBounds(750,19,150,38);cancelLogin.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        summary.SetBounds(30,98,1140,146);summary.Anchor=horizontal;summary.Paint+=DrawSummary;Controls.Add(summary);
        count.SetBounds(30,253,215,51);count.Font=F(18,true);count.TextAlign=ContentAlignment.MiddleLeft;Controls.Add(count);
        hint.SetBounds(251,256,916,46);hint.Anchor=horizontal;hint.TextAlign=ContentAlignment.MiddleRight;hint.ForeColor=green;hint.Font=F(14);hint.AutoEllipsis=true;Controls.Add(hint);
        table.SetBounds(30,307,1140,284);table.Anchor=horizontal|AnchorStyles.Bottom;
        table.BorderStyle=BorderStyle.None;table.BackgroundColor=Color.White;
        table.CellBorderStyle=DataGridViewCellBorderStyle.None;
        table.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
        table.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        table.ColumnHeadersHeight=40;table.RowTemplate.Height=80;table.AllowUserToResizeRows=false;
        table.DefaultCellStyle.SelectionBackColor=Hex("E7F5F1");table.DefaultCellStyle.SelectionForeColor=ink;
        table.CellPainting+=DrawCell;
        table.CurrentCellChanged+=delegate{UpdateDashboard();};
        table.CellMouseEnter+=(s,e)=>{table.Cursor=e.RowIndex>=0 && e.ColumnIndex>=6?Cursors.Hand:Cursors.Default;};
        table.CellToolTipTextNeeded+=(s,e)=>{
            if(e.RowIndex<0 || e.ColumnIndex<0)return;
            var row=table.Rows[e.RowIndex];
            if(e.ColumnIndex==0)e.ToolTipText=Convert.ToString(row.Cells[1].Value);
            if(e.ColumnIndex==7)e.ToolTipText="点击编辑备注";
            if(e.ColumnIndex==6)e.ToolTipText="点击编辑订阅日期";
        };
        actions.SetBounds(0,612,1200,76);actions.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;
        actions.BackColor=Color.White;Controls.Add(actions);
        selection.SetBounds(30,11,650,28);selection.Font=F(15,true);selection.AutoEllipsis=true;actions.Controls.Add(selection);
        actions.Controls.Add(new Label{Text="切换会重启桌面版，保留本机会话历史。",Bounds=new Rectangle(30,40,460,26),ForeColor=muted,Font=F(13)});
        var menu=new ContextMenuStrip{Font=F(14),ShowImageMargin=false};
        menu.Items.Add("退出所选账号",null,delegate{Auth("logout");});
        menu.Items.Add("移除配置",null,delegate{try{RemoveProfile();}catch(Exception ex){MessageBox.Show(this,ex.Message);}});
        more=Command(actions,"更多  ▾",()=>menu.Show(more,new Point(0,0),ToolStripDropDownDirection.AboveRight),800,18,84);
        login=Command(actions,"登录 / 续期",()=>Auth("login"),896,18,118);
        change=Command(actions,"切换桌面账号",SwitchDesktop,1026,18,144,true);
        actions.EnabledChanged+=delegate{refresh.Enabled=actions.Enabled;add.Enabled=actions.Enabled;UpdateDashboard();};
        Resize+=delegate{selection.Width=Math.Max(200,actions.Width-469);};
        FormClosed+=delegate{menu.Dispose();};
    }
    void UpdateDashboard(){
        if(change==null || IsDisposed)return;
        count.Text="账号列表   "+table.Rows.Count;
        var row=table.CurrentRow;
        bool active=row!=null && (string)row.Tag==activeId;
        selection.Text=row==null?"请选择账号":"已选    "+Convert.ToString(row.Cells[0].Tag);
        change.Text=active?"使用中":"切换桌面账号";
        change.Enabled=row!=null && !active && switchId==null && authId!=Selected;
        change.BackColor=active?Hex("E2EEEB"):green;
        change.FlatAppearance.BorderColor=change.BackColor;
        more.Enabled=row!=null && !active && Selected!="default" && !Busy(Selected);
        login.Enabled=more.Enabled && authId==null;
        summary.Invalidate();
    }
    static string Value(DataGridViewRow row,int i){return row==null?"—":Convert.ToString(row.Cells[i].Value)??"";}
    static string Plan(string plan){return String.IsNullOrEmpty(plan)?"—":char.ToUpperInvariant(plan[0])+plan.Substring(1);}
    void DrawSummary(object sender,PaintEventArgs e){
        Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        int w=summary.Width;
        using(var shape=Rounded(new Rectangle(0,0,w-1,145),30))
        using(var fill=new LinearGradientBrush(new Point(0,0),new Point(w,200),Hex("0B303A"),Hex("006C60"))){
            g.FillPath(fill,shape);g.SetClip(shape);
            using(var pen=new Pen(Color.FromArgb(26,127,252,215),1.2f))
                for(int j=0;j<19;j++)g.DrawBezier(pen,w-226+j*8,176,w-56+j*6,83,w-174+j*9,58,w-28+j*6,-40);
        }
        var row=currentRow;
        int split=w*36/100,unit=(w-split)/3;
        var pale=Hex("BDDFDB");
        Fill(g,Hex("60E9C1"),28,29,9,9,9);
        Txt(g,"当前账号",46,20,88,25,14,pale,true);
        string plan=Plan(Value(row,2));
        Txt(g,plan,123,20,140,25,14,Hex("81F5D4"),true);
        string name=row==null?"—":Convert.ToString(row.Cells[0].Tag);
        bool duplicate=name.Equals(Value(row,1),StringComparison.OrdinalIgnoreCase) && name.Contains("@");
        Txt(g,duplicate?name.Split('@')[0]:name,26,48,split-44,42,22,Color.White,true);
        Txt(g,Value(row,1),28,93,split-46,27,14,pale);
        for(int j=0;j<3;j++){
            int x=split+unit*j;
            using(var pen=new Pen(Color.FromArgb(45,Color.White)))g.DrawLine(pen,x,29,x,117);
            string[] lines=Value(row,j==2?6:j+3).Split('\n');
            string[] quota=lines[0].Split(new[]{"   剩余 "},StringSplitOptions.None);
            string label=j==2?"订阅日期":quota.Length>1?quota[0]+"剩余额度":j==0?"主要额度":"次要额度";
            string big=j==2?(lines.Length>1?lines[1]:"—"):quota.Length>1?quota[1]:"—";
            string small=j==2?(lines.Length>1?lines[0]:"暂未记录"):lines.Length>1?lines[1]:"";
            Txt(g,label,x+24,19,unit-29,26,14,pale);
            Txt(g,big,x+23,48,unit-27,42,j==2?22:29,Color.White,true);
            Txt(g,small,x+24,94,unit-25,26,13,pale);
        }
    }
    void DrawCell(object sender,DataGridViewCellPaintingEventArgs e){
        if(e.ColumnIndex<0)return;
        int i=e.ColumnIndex;
        Graphics g=e.Graphics;var r=e.CellBounds;
        var state=g.Save();
        try{
            g.SetClip(r,CombineMode.Intersect);g.SmoothingMode=SmoothingMode.AntiAlias;
            int x=r.X+13,y=r.Y,w=r.Width-22;
            if(e.RowIndex<0){
                using(var b=new SolidBrush(Hex("E5EDEE")))g.FillRectangle(b,r);
                Txt(g,table.Columns[i].HeaderText,x,y,w,r.Height,13,Hex("4F656D"),true);
                return;
            }
            var row=table.Rows[e.RowIndex];
            bool selected=row.Selected;
            using(var brush=new SolidBrush(selected?Hex("E4F5F0"):Color.White))g.FillRectangle(brush,r);
            using(var pen=new Pen(edge))g.DrawLine(pen,r.X,r.Bottom-1,r.Right,r.Bottom-1);
            string text=Value(row,i);
            if(i==0){
                if(selected)Fill(g,green,r.Left,y+10,4,r.Height-20,4);
                bool active=(string)row.Tag==activeId;
                string label=Convert.ToString(row.Cells[0].Tag);
                int a=x+2;
                Fill(g,active?green:Hex("DDE8EF"),a,y+21,38,38,38);
                string initial=String.IsNullOrEmpty(label)?"·":System.Globalization.StringInfo.GetNextTextElement(label).ToUpperInvariant();
                using(var f=F(16,true))TextRenderer.DrawText(g,initial,f,new Rectangle(a,y+21,38,38),active?Color.White:Hex("46667B"),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
                if(active){Fill(g,Color.White,a+26,y+46,15,15,15);Fill(g,Hex("17B687"),a+29,y+49,9,9,9);}
                if(label.Contains("@") && label.Equals(Value(row,1),StringComparison.OrdinalIgnoreCase)) label=label.Split('@')[0];
                Txt(g,label,a+51,y+14,w-53,26,15,ink,true);
                Txt(g,Value(row,1),a+51,y+40,w-53,24,13,muted);
            } else if(i==2){
                string plan=Plan(text);
                if(plan=="—"){Txt(g,plan,x,y,w,80,14,muted);return;}
                int width=Math.Min(w,Math.Max(53,plan.Length*8+20));
                Fill(g,Hex("E9E7FD"),x,y+27,width,26,12);
                using(var f=F(13,true))TextRenderer.DrawText(g,plan,f,new Rectangle(x,y+27,width,26),Hex("5848A0"),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
            } else if(i==3 || i==4){
                var lines=text.Split('\n');var q=lines[0].Split(new[]{"   剩余 "},StringSplitOptions.None);
                double pct;
                if(q.Length!=2 || !double.TryParse(q[1].TrimEnd('%'),out pct)){Txt(g,text,x,y,w,80,13,muted);return;}
                Color tone=pct<=15?Hex("C45434"):pct<=35?Hex("AF720C"):green;
                Txt(g,q[0],x,y+8,w-43,23,13,muted);
                Txt(g,q[1],x,y+8,w,23,14,tone,true,true);
                Fill(g,Hex("D8E5E4"),x,y+36,w,6,6);
                Fill(g,tone,x,y+36,(int)Math.Round(w*pct/100),6,6);
                if(lines.Length>1)Txt(g,lines[1],x,y+47,w,23,12,muted);
            } else if(i==6){
                var d=text.Split('\n');
                if(d.Length==2){Txt(g,d[1],x,y+14,w,26,14,ink,true);Txt(g,d[0],x,y+40,w,23,13,d[0].Contains("待核对")?Hex("BC592D"):green);}
                else Txt(g,text=="点击记录"?"＋ 记录日期":text,x,y,w,80,13,green);
            } else if(i==7){
                if(text.Contains("----"))text="••••  已折叠";
                Txt(g,text,x,y,w,80,13,green);
            } else {
                bool ok=text.Contains("已更新");
                if(ok){Fill(g,Hex("15A07D"),x,y+24,8,8,8);Txt(g,"已更新",x+15,y+15,w-15,24,13,green,true);Txt(g,text.Split(' ')[0],x+15,y+39,w-15,23,13,muted);}
                else Txt(g,text,x,y,w,80,13,text.Contains("登录")?Hex("AF6509"):muted);
            }
        } finally {g.Restore(state);e.Handled=true;}
    }
    static int Preview(){
        previewMode=true;
        root=Path.Combine(Path.GetTempPath(),"DeskPreview-"+Guid.NewGuid().ToString("N"));
        data=Path.Combine(root,"data");PrepareData();
        Application.EnableVisualStyles();
        using(var form=new Desk()){
            form.AddRow(CreateProfile("工作账号","客户项目"),"工作账号");
            form.AddRow(CreateProfile("个人账号","日常使用"),"个人账号");
            for(int i=0;i<3;i++){
                var row=form.table.Rows[i];
                row.Cells[1].Value=new[]{"alex@example.com","studio@example.com","hello@example.com"}[i];
                row.Cells[2].Value=i==1?"pro":"plus";
                row.Cells[3].Value="5 小时   剩余 "+new[]{82,56,12}[i]+"%\n12-18 19:30 重置";
                row.Cells[4].Value="每周   剩余 "+new[]{64,29,78}[i]+"%\n12-22 10:30 重置";
                row.Cells[5].Value="15:24 已更新";
                row.Cells[6].Value="续费 · "+(6+i*4)+" 天后\n"+new[]{"2026-12-24","2026-12-28","2027-01-01"}[i];
            }
            form.table.CurrentCell=form.table.Rows[1].Cells[0];
            form.Mark();form.StartPosition=FormStartPosition.Manual;
            form.Location=new Point(-6000,-6000);form.ShowInTaskbar=false;form.Show();Application.DoEvents();
            using(var img=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));
                img.Save(Path.Combine(Path.GetTempPath(),"DeskPreview.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
            form.Size=form.MinimumSize;
            form.table.Rows[0].Cells[0].Tag="a.very.long.email.account@example.org";
            form.table.Rows[0].Cells[1].Value="a.very.long.email.account@example.org";
            form.table.CurrentCell=form.table.Rows[0].Cells[0];
            form.Mark();Application.DoEvents();
            using(var img=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));
                img.Save(Path.Combine(Path.GetTempPath(),"DeskCompact.png"),System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        return 0;
    }
}
