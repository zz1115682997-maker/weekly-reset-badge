/* 选型： https://github.com/michel-pi/GameOverlay.Net 支持透明跟随窗，已归档，自定义许可商用未确认，Direct2D 依赖较多，不引入。复用 Windows 自带 WinForms 和 User32，无外部包。 */
using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
class Badge:Form{
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Rectangle r);
 [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref Point p);
 [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr h);
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
 static string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WeeklyResetBadge");
 static string cfg=Path.Combine(dir,"位置与时间.txt");
 DateTime end=DateTime.MinValue;
 int x=144,y=17;
 Point start,origin;
 float scale=1;
 bool drag,edit;
 string caption="";
 double frac;
 ToolTip tip=new ToolTip();
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 static DateTime Now{get{return DateTime.Now;}}
 static string Remaining(TimeSpan t){
 if(t.TotalSeconds<=0)return "已到期 · 校准";
 if(t.Days>0)return "剩 "+t.Days+"天"+t.Hours+"小时";
 return "剩 "+t.Hours+"时"+t.Minutes+"分";
 }
 void Save(){try{File.WriteAllLines(cfg,new[]{x.ToString(),y.ToString(),end.Ticks.ToString()});}catch(IOException){}}
 bool first=true,busy,enabled=true,failed; string snapshot="";
 static string mode=Path.Combine(dir,"开关.txt");
 static string Cli(){
 foreach(var p in Process.GetProcessesByName("codex"))try{using(p){string f=p.MainModule.FileName;if(f.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"WindowsApps\OpenAI.Codex_"),StringComparison.OrdinalIgnoreCase)&&f.EndsWith(@"__2p2nqsd0c76g0\app\resources\codex.exe",StringComparison.OrdinalIgnoreCase))return f;}}catch{}
 throw new FileNotFoundException("Start Codex first");
 }
 static DateTime ReadQuota(out string info){
 var psi=new ProcessStartInfo(Cli(),"app-server"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=dir};
 using(var p=Process.Start(psi)){
 try{
 p.BeginErrorReadLine();
 p.StandardInput.WriteLine("{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"weekly_badge\",\"version\":\"1.0.0\"}}}");
 var until=DateTime.UtcNow.AddSeconds(18);
 while(DateTime.UtcNow<until){
 var line=p.StandardOutput.ReadLineAsync(); if(!line.Wait(Math.Max(1,(int)(until-DateTime.UtcNow).TotalMilliseconds))||line.Result==null)break;
 dynamic obj=new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(line.Result);
 if(!obj.ContainsKey("id"))continue;
 if(obj.ContainsKey("error"))throw new Exception("rpc");
 if(obj["id"]==1){
 p.StandardInput.WriteLine("{\"method\":\"initialized\"}");
 p.StandardInput.WriteLine("{\"id\":2,\"method\":\"account/rateLimits/read\"}");continue;}
 if(obj["id"]!=2)continue;
 dynamic r=obj["result"];dynamic q=r["rateLimits"];
 if(r.ContainsKey("rateLimitsByLimitId")&&r["rateLimitsByLimitId"]!=null&&r["rateLimitsByLimitId"].ContainsKey("codex"))q=r["rateLimitsByLimitId"]["codex"];
 dynamic w=q["secondary"];if(w["windowDurationMins"]!=10080)break;
 DateTime dt=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds((double)w["resetsAt"]).ToLocalTime();
 if(dt<=Now||dt>Now.AddDays(7).AddMinutes(5))break;
 info="周余 "+(100-w["usedPercent"])+"%   5小时余 "+(100-q["primary"]["usedPercent"])+"%  ·  "+Now.ToString("MM/dd HH:mm")+" 核对";
 return dt;
 }
 throw new Exception("timeout");
 }finally{try{p.StandardInput.Close();if(!p.WaitForExit(800))p.Kill();}catch{}}
 }}
 void Sync(){
 if(busy||!enabled)return;
 busy=true;caption="";Invalidate();
 ThreadPool.QueueUserWorkItem(delegate{
 DateTime dt=DateTime.MinValue;string info="";
 try{dt=ReadQuota(out info);}catch{}
 if(IsDisposed||!IsHandleCreated)return;
 try{BeginInvoke((Action)delegate{
 busy=false;if(!enabled)return;failed=dt==DateTime.MinValue;
 if(!failed){end=dt;snapshot=info;Save();}
 else snapshot="请打开已登录的 Codex 后重试，或右键手动校准";
 caption="";UpdateBadge();
 if(Visible&&enabled)tip.Show(snapshot+"\n"+(end==DateTime.MinValue?"尚无记录":(failed?"上次记录 ":"下次重置 ")+end.ToString("MM/dd HH:mm")),this,0,-54,4500);
 });}catch(InvalidOperationException){}
 });
 }
 void Switch(){
 enabled=!enabled;try{File.WriteAllText(mode,enabled?"on":"off");}catch(IOException){}
 caption="";Invalidate();if(enabled)Sync();
 }

 Badge(){
 Directory.CreateDirectory(dir);
 FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
 BackColor=Color.FromArgb(32,39,48);
 try{var lines=File.ReadAllLines(cfg);var dt=new DateTime(long.Parse(lines[2]));x=int.Parse(lines[0]);y=int.Parse(lines[1]);end=dt;}catch{}
 enabled=!File.Exists(mode)||File.ReadAllText(mode)!="off"; var menu=new ContextMenuStrip();menu.Items.Add("立即核对账号额度",null,delegate{if(!enabled)Switch();else Sync();});menu.Items.Add("开启 / 关闭倒计时",null,delegate{Switch();});
 menu.Items.Add("校准重置时间（本地时间）",null,delegate{Calibrate();});
 menu.Items.Add("恢复左下角位置",null,delegate{x=144;y=17;Save();});
 menu.Items.Add("退出时间标签",null,delegate{Application.Exit();});
 ContextMenuStrip=menu;
 MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){drag=true;start=Cursor.Position;origin=Location;Capture=true;}};
 MouseMove+=(s,e)=>{if(drag)Location=new Point(origin.X+Cursor.Position.X-start.X,origin.Y+Cursor.Position.Y-start.Y);};
 MouseUp+=(s,e)=>{if(drag){drag=false;Capture=false;if(Math.Abs(Cursor.Position.X-start.X)+Math.Abs(Cursor.Position.Y-start.Y)<5){if(e.X/scale>=108||!enabled)Switch();else Sync();return;}x=(int)Math.Round((Left-anchor.X)/scale);y=(int)Math.Round((anchor.Y-Bottom)/scale);Save();}};
 timer.Interval=300;timer.Tick+=(s,e)=>UpdateBadge();timer.Start();
 }
 Point anchor;
 void UpdateBadge(){
 if(edit||drag||ContextMenuStrip.Visible)return;
 IntPtr h=GetForegroundWindow();int pid;GetWindowThreadProcessId(h,out pid);
 if(h==Handle)return;
 bool ok=false;
 try{using(var p=Process.GetProcessById(pid)){ok=p.ProcessName=="ChatGPT"||p.ProcessName=="Codex";}}catch(ArgumentException){}
 Rectangle r;Point o=Point.Empty;
 if(!ok||!GetClientRect(h,out r)||!ClientToScreen(h,ref o)||r.Width<350||r.Height<260){if(Visible)Hide();return;}
 scale=Math.Max(1f,GetDpiForWindow(h)/96f);
 anchor=new Point(o.X,o.Y+r.Height);
 int w=(int)(144*scale),height=(int)(26*scale);
 var rect=new Rectangle(o.X+Math.Max(0,Math.Min(r.Width-w,(int)(x*scale))),anchor.Y-height-Math.Max(0,Math.Min(r.Height-height,(int)(y*scale))),w,height);
 if(Bounds!=rect){Bounds=rect;using(var path=new System.Drawing.Drawing2D.GraphicsPath()){
 path.AddArc(0,0,height,height,90,180);path.AddArc(w-height,0,height,height,270,180);path.CloseFigure();var old=Region;Region=new Region(path);if(old!=null)old.Dispose();}}
 var t=end==DateTime.MinValue?TimeSpan.Zero:end.ToUniversalTime()-DateTime.UtcNow;string next=!enabled?"已关":busy?"核对中…":failed?"校准失败":Remaining(t);
 double ratio=Math.Max(0,Math.Min(1,t.TotalDays/7));
 if(next!=caption||Math.Abs(frac-ratio)>0.00005){caption=next;frac=ratio;Invalidate();
 tip.SetToolTip(this,snapshot+"\n点时间核对 · 右侧开关\n本轮重置 "+(end==DateTime.MinValue?"未设置":end.ToString("MM/dd HH:mm"))+" 本地时间\n剩余时间 "+frac.ToString("P1")+" · 拖动定位，右键校准或退出");}
 if(!Visible)Show();
 if(first){first=false;Sync();}
 }
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;g.ScaleTransform(scale,scale);g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
 using(var a=new Pen(Color.FromArgb(79,91,104),2))using(var b=new Pen(Color.FromArgb(106,226,194),2)){
 using(var bg=new SolidBrush(enabled?Color.Teal:Color.Gray)){g.FillRectangle(bg,117,6,13,14);g.FillEllipse(bg,110,6,14,14);g.FillEllipse(bg,123,6,14,14);g.FillEllipse(Brushes.White,enabled?125:112,8,10,10);}g.DrawEllipse(a,9,7,12,12);if(frac>0)g.DrawArc(b,9,7,12,12,-90,(float)(360*frac));}
 using(var f=new Font("Microsoft YaHei UI",12,FontStyle.Regular,GraphicsUnit.Pixel))
 using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
 g.DrawString(caption,f,Brushes.White,new RectangleF(23,0,79,26),fmt);
 }
 void Calibrate(){
 if(busy)return;
 edit=true;
 using(var d=new Form{Text="下次重置 · 本地时间",ClientSize=new Size(305,70),StartPosition=FormStartPosition.CenterScreen,TopMost=true,FormBorderStyle=FormBorderStyle.FixedDialog}){
 var dt=new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="yyyy-MM-dd HH:mm:ss",Value=end<=Now?Now.AddDays(7):end,Bounds=new Rectangle(10,20,200,26),ShowUpDown=true};
 var btn=new Button{Text="保存",Bounds=new Rectangle(220,18,75,28),DialogResult=DialogResult.OK};d.Controls.Add(dt);d.Controls.Add(btn);
 if(d.ShowDialog()==DialogResult.OK){if(dt.Value<=Now){MessageBox.Show("请设置未来时间");edit=false;return;}failed=false;snapshot="手动设置";end=dt.Value;caption="";Save();}
 }edit=false;
 }
 [STAThread]static int Main(string[] args){
 if(args.Length>0&&args[0]=="--test")return Remaining(TimeSpan.FromHours(145))=="剩 6天1小时"&&Remaining(TimeSpan.Zero).StartsWith("已到期")&&Remaining(TimeSpan.FromMinutes(59))=="剩 0时59分"?0:1;
 bool fresh;using(var m=new Mutex(true,"Local\\CodexWeeklyTimeBadgeV1",out fresh)){
 if(!fresh)return 0;
 SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();var badge=new Badge();var h=badge.Handle;badge.UpdateBadge();Application.Run();GC.KeepAlive(badge);}return 0;
 }
}
