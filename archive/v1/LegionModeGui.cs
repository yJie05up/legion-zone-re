using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Management;
using System.Threading;
using System.Windows.Forms;

class ModeButton : Button {
 public string Subtitle;
 public Color Accent;
 public bool Selected;
 bool hover, down;
 Font subFont;
 Color surface = Color.FromArgb(17,28,46);
 Color ink = Color.FromArgb(8,15,28);
 static Color Blend(Color a, Color b, float amount) {
  return Color.FromArgb((int)(a.R + (b.R-a.R)*amount),(int)(a.G + (b.G-a.G)*amount),(int)(a.B + (b.B-a.B)*amount));
 }
 static GraphicsPath Rounded(Rectangle r,int d) {
  GraphicsPath p = new GraphicsPath();
  p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90); p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90); p.CloseFigure(); return p;
 }
 public ModeButton(string text,string subtitle,Color accent,Font titleFont,Font subtitleFont) {
  Text=text; Subtitle=subtitle; Accent=accent; Font=titleFont; subFont=subtitleFont;
  SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable,true);
  FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0; TabStop=true; Cursor=Cursors.Hand; AccessibleName=text; AccessibleDescription=subtitle;
 }
 protected override void OnMouseEnter(EventArgs e){ hover=true; Invalidate(); base.OnMouseEnter(e); }
 protected override void OnMouseLeave(EventArgs e){ hover=false; down=false; Invalidate(); base.OnMouseLeave(e); }
 protected override void OnMouseDown(MouseEventArgs e){ if(e.Button==MouseButtons.Left) down=true; Invalidate(); base.OnMouseDown(e); }
 protected override void OnMouseUp(MouseEventArgs e){ down=false; Invalidate(); base.OnMouseUp(e); }
 protected override void OnGotFocus(EventArgs e){ Invalidate(); base.OnGotFocus(e); }
 protected override void OnLostFocus(EventArgs e){ Invalidate(); base.OnLostFocus(e); }
 protected override void OnKeyDown(KeyEventArgs e){ if(e.KeyCode==Keys.Enter || e.KeyCode==Keys.Space){OnClick(EventArgs.Empty);e.Handled=true;} base.OnKeyDown(e); }
 protected override void OnPaint(PaintEventArgs e) {
  Graphics g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
  g.Clear(Parent.BackColor);
  Rectangle r=new Rectangle(0,0,Width-1,Height-1); Color fill,border,titleColor,subColor;
  if(Selected){ fill=Accent; border=Accent; titleColor=ink; subColor=Color.FromArgb(28,39,52); }
  else if(down){ fill=Blend(surface,Accent,0.34f); border=Accent; titleColor=Color.White; subColor=Color.FromArgb(203,213,225); }
  else if(hover){ fill=Blend(surface,Accent,0.19f); border=Accent; titleColor=Accent; subColor=Color.FromArgb(203,213,225); }
  else { fill=surface; border=Color.FromArgb(38,52,76); titleColor=Color.FromArgb(241,245,249); subColor=Color.FromArgb(148,163,184); }
  using(GraphicsPath path=Rounded(r,18)) using(SolidBrush b=new SolidBrush(fill)) using(Pen p=new Pen(border,Enabled?1.35f:1f)){ g.FillPath(b,path); g.DrawPath(p,path); }
  int left=22; int top=18;
  TextRenderer.DrawText(g,Text,Font,new Rectangle(left,top,Width-left*2,32),titleColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  TextRenderer.DrawText(g,Subtitle,subFont,new Rectangle(left,top+33,Width-left*2,24),subColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
 }
}
class Bar : Control {
 public Color BarColor=Color.FromArgb(56,189,248);
 public Bar(){ SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true); }
 protected override void OnPaint(PaintEventArgs e){ e.Graphics.SmoothingMode=SmoothingMode.AntiAlias; e.Graphics.Clear(Parent.BackColor); using(SolidBrush b=new SolidBrush(BarColor)) e.Graphics.FillRectangle(b,0,0,Width,Height); }
}
class MainForm : Form {
 const string WmiClass="LENOVO_GAMEZONE_DATA";
 struct ModeState { public uint Thermal; public uint SmartFan; public uint Charge; public uint Effective { get { return Charge==1?SmartFan:Thermal; } } }
 class ModeInfo { public string Key,Label,Subtitle; public uint Value; public Color Accent; public ModeButton Button; }
 List<ModeInfo> modes=new List<ModeInfo>();
 Label currentBig, statusTitle, statusHead, statusRaw, restoreHint;
 Panel statusCard; Bar statusBar; Button restoreBtn, refreshBtn;
 ModeState state; bool busy=false;
 static Color Hex(string s){ return ColorTranslator.FromHtml(s); }
 static Color Ink=Hex("#0B1220"); static Color Surface=Hex("#111C2E"); static Color Accent=Hex("#38BDF8"); static Color TextMain=Hex("#F1F5F9"); static Color TextSub=Hex("#94A3B8"); static Color Green=Hex("#34D399"); static Color Red=Hex("#FB7185"); static Color Amber=Hex("#FBBF24");
 static string SnapshotPath { get { return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LegionMode"),"snapshot.txt"); } }
 public MainForm() {
  Text="Legion 轻量模式控制"; ClientSize=new Size(544,526); BackColor=Ink; ForeColor=TextMain;
  AutoScaleMode=AutoScaleMode.Dpi; AutoScaleDimensions=new SizeF(96F,96F);
  Font=new Font("Microsoft YaHei UI",9F,FontStyle.Regular,GraphicsUnit.Point);
  FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false; StartPosition=FormStartPosition.CenterScreen;
  try { Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
  Font titleFont=new Font("Microsoft YaHei UI",17F,FontStyle.Bold,GraphicsUnit.Point);
  Label brand=new Label(); brand.Text="LEGION  /  MODE CONTROL"; brand.ForeColor=Accent; brand.Font=new Font("Segoe UI",9F,FontStyle.Bold,GraphicsUnit.Point); brand.AutoSize=true; brand.Location=new Point(28,22); Controls.Add(brand);
  Label title=new Label(); title.Text="性能模式"; title.ForeColor=TextMain; title.Font=new Font("Microsoft YaHei UI",23F,FontStyle.Bold,GraphicsUnit.Point); title.AutoSize=true; title.Location=new Point(24,44); Controls.Add(title);
  Label subtitle=new Label(); subtitle.Text="直接调用固件接口  ·  写入后自动读回验证"; subtitle.ForeColor=TextSub; subtitle.Font=new Font("Microsoft YaHei UI",9.5F,FontStyle.Regular,GraphicsUnit.Point); subtitle.AutoSize=true; subtitle.Location=new Point(28,98); Controls.Add(subtitle);
  currentBig=new Label(); currentBig.AutoSize=false; currentBig.TextAlign=ContentAlignment.MiddleRight; currentBig.Font=new Font("Microsoft YaHei UI",16F,FontStyle.Bold,GraphicsUnit.Point); currentBig.ForeColor=Accent; currentBig.Location=new Point(304,58); currentBig.Size=new Size(212,40); currentBig.Text="读取中…"; Controls.Add(currentBig);
  modes.Add(new ModeInfo {Key="quiet",Label="安静模式",Subtitle="低功耗 · 低噪声",Value=1,Accent=Hex("#38BDF8")});
  modes.Add(new ModeInfo {Key="balanced",Label="均衡模式",Subtitle="日常使用 · 自动平衡",Value=2,Accent=Hex("#34D399")});
  modes.Add(new ModeInfo {Key="performance",Label="野兽模式",Subtitle="更高性能释放",Value=3,Accent=Hex("#FBBF24")});
  modes.Add(new ModeInfo {Key="extreme",Label="超能模式",Subtitle="满血性能 · 建议连接原装电源",Value=224,Accent=Hex("#FB7185")});
  Font subFont=new Font("Microsoft YaHei UI",9F,FontStyle.Regular,GraphicsUnit.Point);
  for(int i=0;i<modes.Count;i++) { ModeInfo m=modes[i]; ModeButton b=new ModeButton(m.Label,m.Subtitle,m.Accent,titleFont,subFont); b.Location=new Point(28+(i%2)*248,138+(i/2)*112); b.Size=new Size(240,98); b.Click+=delegate { ApplyMode(m.Value,false); }; m.Button=b; Controls.Add(b); }
  statusCard=new Panel(); statusCard.BackColor=Surface; statusCard.Location=new Point(28,366); statusCard.Size=new Size(488,90); Controls.Add(statusCard);
  statusBar=new Bar(); statusBar.Location=new Point(0,0); statusBar.Size=new Size(4,90); statusBar.BarColor=Accent; statusCard.Controls.Add(statusBar);
  statusTitle=new Label(); statusTitle.Text="当前读数"; statusTitle.ForeColor=TextSub; statusTitle.Font=new Font("Microsoft YaHei UI",8.5F,FontStyle.Regular,GraphicsUnit.Point); statusTitle.AutoSize=true; statusTitle.BackColor=Surface; statusTitle.Location=new Point(20,11); statusCard.Controls.Add(statusTitle);
  statusHead=new Label(); statusHead.Text="正在读取固件状态…"; statusHead.ForeColor=TextMain; statusHead.Font=new Font("Microsoft YaHei UI",11F,FontStyle.Bold,GraphicsUnit.Point); statusHead.AutoSize=true; statusHead.BackColor=Surface; statusHead.Location=new Point(19,32); statusCard.Controls.Add(statusHead);
  statusRaw=new Label(); statusRaw.Text="LENOVO_GAMEZONE_DATA"; statusRaw.ForeColor=TextSub; statusRaw.Font=new Font("Consolas",9F,FontStyle.Regular,GraphicsUnit.Point); statusRaw.AutoSize=true; statusRaw.BackColor=Surface; statusRaw.Location=new Point(20,61); statusCard.Controls.Add(statusRaw);
  refreshBtn=new Button(); refreshBtn.FlatStyle=FlatStyle.Flat; refreshBtn.FlatAppearance.BorderSize=1; refreshBtn.FlatAppearance.BorderColor=Hex("#334155"); refreshBtn.FlatAppearance.MouseOverBackColor=Hex("#1B2A40"); refreshBtn.BackColor=Surface; refreshBtn.ForeColor=TextMain; refreshBtn.Font=new Font("Microsoft YaHei UI",9F,FontStyle.Regular,GraphicsUnit.Point); refreshBtn.Text="刷新状态"; refreshBtn.Location=new Point(252,472); refreshBtn.Size=new Size(104,36); refreshBtn.Cursor=Cursors.Hand; refreshBtn.Click+=delegate { RefreshState(); }; Controls.Add(refreshBtn);
  restoreBtn=new Button(); restoreBtn.FlatStyle=FlatStyle.Flat; restoreBtn.FlatAppearance.BorderSize=1; restoreBtn.FlatAppearance.BorderColor=Hex("#334155"); restoreBtn.FlatAppearance.MouseOverBackColor=Hex("#1B2A40"); restoreBtn.BackColor=Surface; restoreBtn.ForeColor=TextMain; restoreBtn.Font=new Font("Microsoft YaHei UI",9F,FontStyle.Regular,GraphicsUnit.Point); restoreBtn.Text="恢复原始模式"; restoreBtn.Location=new Point(28,472); restoreBtn.Size=new Size(212,36); restoreBtn.Cursor=Cursors.Hand; restoreBtn.Click+=delegate { RestoreOriginal(); }; Controls.Add(restoreBtn);
  restoreHint=new Label(); restoreHint.Text="首次切换前自动备份"; restoreHint.ForeColor=TextSub; restoreHint.Font=new Font("Microsoft YaHei UI",8.5F,FontStyle.Regular,GraphicsUnit.Point); restoreHint.AutoSize=false; restoreHint.TextAlign=ContentAlignment.MiddleRight; restoreHint.Location=new Point(366,476); restoreHint.Size=new Size(150,28); Controls.Add(restoreHint);
  Shown+=delegate { RefreshState(); };
 }
 static ManagementScope Connect() {
  ConnectionOptions o=new ConnectionOptions(); o.Impersonation=ImpersonationLevel.Impersonate; o.EnablePrivileges=true; o.Timeout=TimeSpan.FromSeconds(8);
  ManagementScope s=new ManagementScope(@"\\.\"+@"root\wmi",o); s.Connect(); return s;
 }
 static ManagementObject Instance(ManagementScope scope) {
  ManagementClass mc=new ManagementClass(scope,new ManagementPath(WmiClass),null); mc.Get(); ManagementObject last=null; foreach(ManagementObject item in mc.GetInstances()) last=item;
  if(last==null) throw new InvalidOperationException("未找到 LENOVO_GAMEZONE_DATA 实例。"); return last;
 }
 static uint ReadNumber(ManagementObject instance,string method) {
  using(ManagementBaseObject result=instance.InvokeMethod(method,null,null)) {
   if(result==null) throw new InvalidOperationException(method+" 未返回结果。");
   object ret=null; object data=null; string names="";
   foreach(PropertyData p in result.Properties){ names+=p.Name+" "; if(p.Name=="ReturnValue") ret=p.Value; if(p.Name=="Data") data=p.Value; }
   if(ret!=null && !Convert.ToBoolean(ret,CultureInfo.InvariantCulture)) throw new InvalidOperationException(method+" 返回 false。");
   if(data==null) throw new InvalidOperationException(method+" 未返回 Data（"+names+"）。");
   return Convert.ToUInt32(data,CultureInfo.InvariantCulture);
  }
 }
 static ModeState ReadState(ManagementObject mo) { ModeState s=new ModeState(); s.Thermal=ReadNumber(mo,"GetThermalMode"); s.SmartFan=ReadNumber(mo,"GetSmartFanMode"); s.Charge=ReadNumber(mo,"GetPowerChargeMode"); return s; }
 static string WriteRaw(ManagementObject mo,uint target) {
  using(ManagementBaseObject input=mo.GetMethodParameters("SetSmartFanMode")) {
   if(input==null) throw new InvalidOperationException("无法取得 SetSmartFanMode 输入参数。");
   input["Data"]=target;
   using(ManagementBaseObject result=mo.InvokeMethod("SetSmartFanMode",input,null)) {
    if(result==null) return "result-object=<absent>";
    string ret="<absent>"; foreach(PropertyData p in result.Properties) if(p.Name=="ReturnValue") ret=Convert.ToString(p.Value,CultureInfo.InvariantCulture);
    return "ReturnValue="+ret;
   }
  }
 }
 static string SaveSnapshotIfMissing(ModeState s) {
  string path=SnapshotPath; if(File.Exists(path)) return path;
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  string text="version=1\nsavedAt="+DateTime.Now.ToString("o",CultureInfo.InvariantCulture)+"\nthermal="+s.Thermal+"\nsmartFan="+s.SmartFan+"\npowerCharge="+s.Charge+"\n";
  File.WriteAllText(path,text,new System.Text.UTF8Encoding(false)); return path;
 }
 static uint? ReadSnapshotOriginal() {
  try {
   if(!File.Exists(SnapshotPath)) return null;
   foreach(string raw in File.ReadAllLines(SnapshotPath)) { if(raw.StartsWith("smartFan=")){ uint v; if(uint.TryParse(raw.Substring(9),NumberStyles.None,CultureInfo.InvariantCulture,out v) && (v==1||v==2||v==3||v==224||v==255)) return v; } }
  } catch { } return null;
 }
 static string ModeName(uint v) { switch(v){case 1:return "安静模式"; case 2:return "均衡模式"; case 3:return "野兽模式"; case 224:return "超能模式"; case 255:return "自定义模式"; default:return "未知模式";} }
 static Color AccentFor(uint v) { switch(v){case 1:return Hex("#38BDF8"); case 2:return Hex("#34D399"); case 3:return Hex("#FBBF24"); case 224:return Hex("#FB7185"); default:return Hex("#A78BFA");} }
 void SetStatus(string head,string raw,Color color) { statusHead.Text=head; statusHead.ForeColor=color; if(raw!=null) statusRaw.Text=raw; statusBar.BarColor=color; statusBar.Invalidate(); }
 string Raw(ModeState s) { return "ThermalMode "+s.Thermal+"   SmartFanMode "+s.SmartFan+"   PowerCharge "+s.Charge; }
 void SetBusy(bool value) { busy=value; refreshBtn.Enabled=!value; restoreBtn.Enabled=!value && ReadSnapshotOriginal()!=null; foreach(ModeInfo m in modes) m.Button.Enabled=!value; Cursor=value?Cursors.WaitCursor:Cursors.Default; }
 void UpdateFromState(ModeState s) {
  state=s; currentBig.Text=ModeName(s.Effective); currentBig.ForeColor=AccentFor(s.Effective);
  foreach(ModeInfo m in modes){ m.Button.Selected=(m.Value==s.Effective); m.Button.Invalidate(); }
  uint? original=ReadSnapshotOriginal();
  if(original.HasValue){ restoreBtn.Text="恢复原始模式 · "+ModeName(original.Value); restoreHint.Text="已备份原始状态"; } else { restoreBtn.Text="恢复原始模式"; restoreHint.Text="首次切换前自动备份"; }
 }
 void RefreshState() {
  if(busy) return;
  SetBusy(true); SetStatus("正在读取固件状态…",null,Accent); Application.DoEvents();
  try {
   ManagementScope scope=Connect(); using(ManagementObject mo=Instance(scope)) {
    ModeState s=ReadState(mo); UpdateFromState(s);
    if(s.Thermal==s.SmartFan) SetStatus("运行正常 · "+ModeName(s.Effective)+"生效中",Raw(s),AccentFor(s.Effective));
    else SetStatus("读取正常 · 两通道读数不同，请注意",Raw(s),Amber);
   }
  } catch(Exception ex) { currentBig.Text="不可用"; currentBig.ForeColor=Red; SetStatus("读取失败 · 请确认 Legion 固件 WMI 可用",ShortError(ex),Red); }
  finally { SetBusy(false); }
 }
 static string ShortError(Exception ex) { Exception e=ex; while(e.InnerException!=null) e=e.InnerException; return e.Message; }
 void ApplyMode(uint target,bool restoring) {
  if(busy) return;
  string targetName=ModeName(target); SetBusy(true); SetStatus(restoring?"正在恢复 "+targetName+"…":"正在切换到 "+targetName+"…",null,Amber); Application.DoEvents();
  try {
   ManagementScope scope=Connect(); using(ManagementObject mo=Instance(scope)) {
    ModeState before=ReadState(mo); UpdateFromState(before);
    if(!restoring) {
     if((target==3||target==224) && before.Charge==2) { SetStatus("请连接原装电源适配器后再切换到 "+targetName,Raw(before),Amber); return; }
     SaveSnapshotIfMissing(before); UpdateFromState(before);
     if(before.Effective==target) { SetStatus("已处于"+targetName+" · 无需重复写入",Raw(before),AccentFor(target)); return; }
    }
    WriteRaw(mo,target);
    ModeState after=before; bool ok=false;
    for(int i=0;i<15;i++) { Thread.Sleep(180); after=ReadState(mo); if(after.SmartFan==target && after.Thermal==target){ ok=true; break; } }
    UpdateFromState(after);
    if(ok) { SetStatus((restoring?"已恢复 · ":"已生效 · ")+targetName+"（双通道读回一致）",Raw(after),AccentFor(target)); }
    else { SetStatus("写入后读回不一致 · 请点刷新或恢复原始模式",Raw(after),Red); }
   }
  } catch(Exception ex) { SetStatus("操作未确认 · "+ShortError(ex),null,Red); }
  finally { SetBusy(false); }
 }
 void RestoreOriginal() {
  uint? original=ReadSnapshotOriginal(); if(!original.HasValue){ MessageBox.Show(this,"尚无原始模式快照。首次实际切换前会自动保存。","Legion 轻量模式控制",MessageBoxButtons.OK,MessageBoxIcon.Information); return; }
  ApplyMode(original.Value,true);
 }
 static void LogError(Exception ex) {
  try { string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LegionMode"); Directory.CreateDirectory(dir); File.AppendAllText(Path.Combine(dir,"gui-error.log"),DateTime.Now.ToString("o")+" "+ex.ToString()+"\r\n"); } catch { }
 }
 static void LogTrace(string step) {
  try { string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LegionMode"); Directory.CreateDirectory(dir); File.AppendAllText(Path.Combine(dir,"gui-trace.log"),DateTime.Now.ToString("o")+" pid="+System.Diagnostics.Process.GetCurrentProcess().Id+" "+step+"\r\n"); } catch { }
 }
#if GUI_SMOKE
 static void RunGuiSmoke(MainForm form,string path) {
  System.Text.StringBuilder report=new System.Text.StringBuilder();
  try {
   LogTrace("smoke begin");
   report.AppendLine("STARTUP status="+form.statusHead.Text+" | current="+form.currentBig.Text+" | raw="+form.statusRaw.Text+" | restore="+form.restoreBtn.Text+" enabled="+form.restoreBtn.Enabled);
   uint? original=ReadSnapshotOriginal(); report.AppendLine("SNAPSHOT_ORIGINAL="+original);
   report.AppendLine("ACTION click balanced"); form.modes[1].Button.PerformClick(); report.AppendLine("AFTER_BALANCED status="+form.statusHead.Text+" | current="+form.currentBig.Text+" | raw="+form.statusRaw.Text+" | restore="+form.restoreBtn.Text+" enabled="+form.restoreBtn.Enabled);
   report.AppendLine("ACTION click performance"); form.modes[2].Button.PerformClick(); report.AppendLine("AFTER_PERFORMANCE status="+form.statusHead.Text+" | current="+form.currentBig.Text+" | raw="+form.statusRaw.Text+" | restore="+form.restoreBtn.Text+" enabled="+form.restoreBtn.Enabled);
   if(original.HasValue && form.restoreBtn.Enabled){ report.AppendLine("ACTION click restore"); form.restoreBtn.PerformClick(); report.AppendLine("AFTER_RESTORE status="+form.statusHead.Text+" | current="+form.currentBig.Text+" | raw="+form.statusRaw.Text+" | restore="+form.restoreBtn.Text+" enabled="+form.restoreBtn.Enabled); } else report.AppendLine("RESTORE_SKIPPED original or enabled missing");
   LogTrace("smoke end");
  } catch(Exception ex) {
   try { LogError(ex); } catch { }
   report.AppendLine("SMOKE_EXCEPTION "+ex.GetType().Name+" "+ex.Message); report.AppendLine(ex.StackTrace);
  } finally {
   try { File.WriteAllText(path,report.ToString(),new System.Text.UTF8Encoding(false)); } catch { }
   form.Close();
  }
 }
#endif
 [STAThread] static void Main(string[] args) {
  LogTrace("Main enter");
  Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
  Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs e){ LogError(e.Exception); MessageBox.Show("界面发生异常："+e.Exception.Message,"Legion 轻量模式控制",MessageBoxButtons.OK,MessageBoxIcon.Error); };
  try {
   Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); LogTrace("styles ready"); MainForm form=new MainForm(); LogTrace("form constructed"); form.Shown+=delegate { LogTrace("form shown"); };
#if GUI_SMOKE
   string smokeLog=null; for(int i=0;i<args.Length-1;i++) if(args[i]=="--smoke-log") smokeLog=args[i+1];
   if(smokeLog!=null) form.Shown+=delegate { form.BeginInvoke((MethodInvoker)delegate { RunGuiSmoke(form,smokeLog); }); };
#endif
   Application.Run(form); LogTrace("message loop exit");
  } catch(Exception ex){ LogError(ex); LogTrace("startup exception "+ex.GetType().Name); MessageBox.Show("启动失败："+ShortError(ex),"Legion 轻量模式控制",MessageBoxButtons.OK,MessageBoxIcon.Error); }
 }
}