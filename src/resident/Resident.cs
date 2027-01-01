using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
using System.Threading;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using F=System.Windows.Forms;
using Microsoft.Win32;
using System.IO.Pipes;


partial class Resident {
 public static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
 public static string AppDir=Path.Combine(Root,"resources","app");
 static BitmapSource appLogo;
 public static BitmapSource AppLogo {
  get { return appLogo??(appLogo=Win.Load(File.ReadAllBytes(Path.Combine(AppDir,"FloatSpace.png")),64)); }
 }
 public static readonly string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"FloatSpace");
 public static string FileName=Path.Combine(Data,"resident.json");
 public static JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=128*1024*1024};
 public Dictionary<string,object> Pref=new Dictionary<string,object>();
 public string Str(string key,string def=""){return Pref.ContainsKey(key)?Convert.ToString(Pref[key]):def;}
 public double Num(string k,double def=0){double d;return Double.TryParse(Str(k),out d)&&!Double.IsNaN(d)&&!Double.IsInfinity(d)?d:def;}
 public bool Yes(string key,bool def=true){bool v;return Boolean.TryParse(Str(key),out v)?v:def;}
 public static long Now{get{return (DateTime.UtcNow.Ticks-621355968000000000L)/10000;}}
 public static void Later(int ms,Action a){var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};t.Tick+=delegate{t.Stop();a();};t.Start();}
 public Island island;public readonly List<Clip> clips=new List<Clip>();public bool away,locked,advanced,testing,exiting;public Picker picker;
 public string song="",artist="",source="",id="",keys="000",agent="",clock="",artId="",hint="";
 public bool playing,local,approx;public long duration,origin=-1,started,finishAt;public double speed=1;public BitmapSource cover;public int count;
 public F.NotifyIcon tray;Process worker,engine;long deadline;int poll;bool busy;long hintUntil;HashSet<long> seen=new HashSet<long>();
 public static ProcessStartInfo Child(string name,string args=""){return new ProcessStartInfo(Path.Combine(AppDir,name),args){WorkingDirectory=AppDir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8};}
 public void Post(Action a){if(!exiting)island.Dispatcher.BeginInvoke(a);}
 public void Save(){if(testing)return;try{Directory.CreateDirectory(Data);string tmp=FileName+".tmp";File.WriteAllText(tmp,Json.Serialize(Pref),new UTF8Encoding(false));if(File.Exists(FileName))File.Replace(tmp,FileName,null);else File.Move(tmp,FileName);}catch{Notify("设置保存失败");}}
 public void Notify(string s){hint=s;hintUntil=Now+2500;island.Wake();island.Refresh();}
 static string Decode(string text){return Encoding.UTF8.GetString(Convert.FromBase64String(text)).Trim();}
 public static string Time(long sec){sec=Math.Max(0,sec);return sec/60+":"+(sec%60).ToString("00");}
 public void Receive(string line){
  if(line=="done"){busy=false;return;}if(line=="reject"){Notify("播放器暂时无法执行");return;}
  string[] a=line.Split('|');if(a.Length<2)return;
  if(a[0]=="art"&&a.Length==3&&Yes("songArt")&&Yes("trackNames")){try{cover=Win.Load(Convert.FromBase64String(a[2]),112);artId=a[1];}catch{cover=null;}}
  if(a[0]=="media"){
   if(a.Length<8){song=id=artist=source="";playing=false;cover=null;}else{
    string old=id;id=a[1];playing=a[2]=="1";keys=a[3];song=Decode(a[4]);artist=Decode(a[5]);source=Decode(a[6]);local=a[7]=="local";
    if(artId!=id)cover=null;duration=0;origin=-1;approx=false;
    if(a.Length>=12){long.TryParse(a[8],out duration);long.TryParse(a[9],out origin);approx=a[10]=="1";speed=Math.Max(.01,Convert.ToDouble(a[11])/1000);}
    if(old!=id||playing&&Yes("keepSong"))island.Wake();
   }
  }
  if(a[0]=="agents"&&a[1]!="busy"){
   long now=Now/1000,start=now;int live=0,wait=0;string finish="";
   foreach(var row in a[1].Split(';')){var f=row.Split(',');if(f.Length!=4)continue;long t=long.Parse(f[0]),last=long.Parse(f[3]);
    if(f[2]=="1"&&now-last<=1800){if(now-last>300)wait++;else live++;seen.Add(t);start=Math.Min(start,t);}
    else if(f[2]!="1"&&seen.Remove(t)&&now-long.Parse(f[1])<22&&Yes("endHint"))finish=f[2]=="2"?"任务完成":f[2]=="3"?"任务失败":"任务中断";
   }
   seen.RemoveWhere(t=>now-t>86400);count=live+wait;started=start;
   if(finish!=""){finishAt=Now+8000;Notify(finish);island.ReactToTask();}
   if(count>0||Now>=finishAt||finish!="")agent=live>0?(live==1?"Codex 工作中":live+" 个任务进行中"):wait>0?"等待更新":finish;
   UpdateTime();
  }island.Refresh();
 }
 void UpdateTime(){long s=Now/1000-started;clock=count==0?"":s>=3600?s/3600+"h"+(s%3600/60).ToString("00"):Time(s);}
 void StopWorker(){var w=worker;worker=null;busy=false;if(w!=null){try{w.StandardInput.WriteLine("quit");w.StandardInput.Close();}catch{}ThreadPool.QueueUserWorkItem(delegate{try{if(!w.WaitForExit(4000))w.Kill();}catch{}w.Dispose();});}}
 void Poll(string cmd="media"){
  if(testing||advanced||locked||exiting||!Yes("music")&&!Yes("agents"))return;
  if(busy&&Now>deadline)StopWorker();if(busy&&cmd=="media")return;
  try{
   if(worker==null||worker.HasExited){StopWorker();var w=worker=Process.Start(Child("Activity.exe"));poll=0;
    w.OutputDataReceived+=(o,e)=>{if(e.Data!=null)Post(delegate{if(worker==w)try{Receive(e.Data);}catch{}});};w.BeginOutputReadLine();
    w.StandardInput.WriteLine("prefs:"+(Yes("trackNames")&&Yes("songArt")?"1":"0")+(Yes("songProgress")?"1":"0"));}
   busy=true;deadline=Now+9500;var input=worker.StandardInput;
   if(Yes("agents")&&poll++%2==0)input.WriteLine("agents");if(Yes("music"))input.WriteLine(cmd);input.WriteLine("flush");input.Flush();
  }catch{StopWorker();}
 }
 public void Media(string cmd,string session){if(id==""||session!=id)return;Poll(cmd+":"+id);Later(410,delegate{Poll();});}
 void Tick(){if(exiting)return;if(focus.Expire(Now))FocusChanged();if(advanced||locked)return;if(hint!=""&&Now>hintUntil){hint="";island.Refresh();}UpdateTime();island.Tick();Poll();foreach(var c in clips.ToArray())c.Check();}
 public void ResetActivity(){StopWorker();agent=clock=song=artist=id=source="";count=0;cover=null;playing=false;Poll();}
 public void Apply(){island.Topmost=Yes("top");island.Refresh();foreach(var c in clips)c.Sync();ScheduleSave();}
 public void Visibility(){bool show=!away&&!advanced&&!locked&&picker==null;if(show){island.Show();island.Refresh();}else island.Hide();foreach(var c in clips)c.Sync();}
 public void Add(Clip c){clips.Add(c);c.Spot();c.Sync();island.Wake();island.Refresh();}
 public void Tile(){var list=clips.Where(c=>!c.stash).ToArray();if(list.Length==0)return;var a=Win.Area(Win.At(Win.Mouse));int cols=(int)Math.Ceiling(Math.Sqrt(list.Length));double w=(a.Width-36)/cols,h=(a.Height-90)/Math.Ceiling((double)list.Length/cols);for(int i=0;i<list.Length;i++){var c=list[i];double size=Math.Min(w-12,(h-52)*c.Ratio);c.SetRect(a.X+18+i%cols*w+(w-size)/2,a.Y+72+i/cols*h,size);}}
 public void Action(string k){
  if(exiting)return;if(k=="quit"){RequestExit();return;}if(locked)return;
  if(advanced){Send(k);return;}if(engine!=null&&!settingsOnly)return;if(k=="hide"){away=!away;Visibility();return;}
  if(away){away=false;Visibility();}if(picker!=null)return;island.Open(false);
  if(k=="shelf"){island.Open(true,true);return;}
  if(k=="pasteImage"){try{var img=Clipboard.GetImage();if(img==null||img.PixelWidth*1L*img.PixelHeight>17000000){Notify("请先复制一张合适大小的图片");return;}img.Freeze();Add(new Clip(this,img,"剪贴板图片",true));}catch{Notify("剪贴板暂不可用");}return;}
  if(k=="cut"||k=="stillCut"){if(k=="cut"&&!Yes("nativeView")){Engine(k);return;}picker=new Picker(this,k=="stillCut");Visibility();var active=picker;Later(32,delegate{if(active!=picker||locked)return;active.Prepare();active.Show();active.Activate();});return;}
  if(k=="stopLive"||k=="showAll"){foreach(var c in clips.ToArray())if(k=="stopLive")c.Stop();else c.Return(false);return;}
  Engine(k);
 }
 // Private child pipe. No temporary screenshot files. Keep original crops until the receiver confirms import.
 NamedPipeServerStream pipe;StreamWriter output;bool settingsOnly,ready,transferring,interrupted;Clip queuedClip;string queued="";
 public void Send(string command){if(!ready){if(command!="prefs"&&command!="dismiss")queued=command;return;}try{lock(output){output.WriteLine(Json.Serialize(new{cmd=command,prefs=Pref,focus=focus.Snapshot}));}}catch{}}
 public void Engine(string cmd,Clip target=null){
  if(locked||exiting)return;
  if(engine!=null){if(settingsOnly&&cmd!="settings"){queued=cmd;queuedClip=target;if(ready)Send("dismiss");}else Send(cmd);return;}
  settingsOnly=cmd=="settings"||cmd=="import";ready=false;queued="";transferring=!settingsOnly;interrupted=false;
  string name="FloatSpace-"+Guid.NewGuid().ToString("N");
  var spec=new ProcessStartInfo(Path.Combine(Root,"FloatSpace.Workspace.exe"),"--resident="+name){WorkingDirectory=Root,UseShellExecute=false};
  spec.EnvironmentVariables.Remove("ELECTRON_RUN_AS_NODE");if(testing)spec.EnvironmentVariables["FLOATSPACE_SELFTEST"]=testDir;
  try{
   var security=new PipeSecurity();security.AddAccessRule(new PipeAccessRule(System.Security.Principal.WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,System.Security.AccessControl.AccessControlType.Allow));
   var channel=pipe=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,65536,65536,security);
   var data=settingsOnly?null:clips.Select(c=>c.Export()).ToArray();
   var packet=new{cmd=cmd,exitGuard=true,focus=focus.Snapshot,prefs=new Dictionary<string,object>(Pref),clips=data,target=clips.IndexOf(target),monitor=Win.Area(island.Monitor).X,screenY=Win.Area(island.Monitor).Y};
   var child=engine=Process.Start(spec);child.EnableRaisingEvents=true;
   child.Exited+=delegate{Post(delegate{if(engine==child)Back();});};if(child.HasExited){Back();return;}
   ThreadPool.QueueUserWorkItem(delegate{
    try{channel.WaitForConnection();using(var read=new StreamReader(channel,new UTF8Encoding(false)))using(var write=new StreamWriter(channel,new UTF8Encoding(false)){AutoFlush=true}){
      write.WriteLine(Json.Serialize(packet));Post(delegate{if(child!=engine)return;output=write;ready=true;if(interrupted){Send("shutdown");return;}if(settingsOnly&&queued!="")Send("dismiss");});
      string s;while((s=read.ReadLine())!=null){string msg=s;Post(delegate{if(child==engine)Message(msg);});}
    }}catch{Post(delegate{if(engine==child&&!ready){Notify("工作区连接失败");try{child.Kill();}catch{}}});}
   });
   Later(12500,delegate{if(child==engine&&!ready){try{child.Kill();}catch{}Notify("工作区启动超时");}});
  }catch{Back();Notify("工作区启动失败");}
 }
 public void Message(string msg){
  if(testing&&!msg.StartsWith("prefs:"))Log(msg);if(interrupted)return;if(msg=="take"){advanced=true;StopWorker();Visibility();foreach(var c in clips)c.Unpark(false);var child=engine;Later(100,delegate{if(child==engine&&child!=null&&transferring&&!locked&&!interrupted)Send("go");});return;}
  if(msg.StartsWith("focus:")&&advanced){FocusAction(msg.Substring(6));return;}
  if(msg.StartsWith("quick:")&&advanced){island.RemoteQuick(msg.Substring(6));return;}
  if(msg=="imported"){transferring=false;foreach(var c in clips.ToArray())c.Remove();return;}
  if(msg=="request-quit"){RequestExit();return;}
  if(msg.StartsWith("clip-count:")&&advanced){int v;if(int.TryParse(msg.Substring(11),out v)&&v>=0)workspaceClips=v;return;}
  if(msg.StartsWith("action:")){queued=msg.Substring(7);return;}
  if(msg.StartsWith("prefs:"))try{var next=Json.Deserialize<Dictionary<string,object>>(msg.Substring(6));if(next!=null&&next.ContainsKey("theme")){
   string prev=WatchKey();double prevFace=Num("defaultFace");Pref=next;
   if(prevFace!=Num("defaultFace"))island.ResetFace();if(prev!=WatchKey()){ResetActivity();PinKeys();}Apply();if(testing)Log("prefs "+Str("theme"));}}
  catch{}
 }
 string WatchKey(){return String.Join(",",new[]{"snipKeys","music","agents","songArt","trackNames","songProgress"}.Select(k=>Str(k)));}
 public void Back(){Log("returned");if(pipe!=null)pipe.Dispose();pipe=null;output=null;ready=false;if(engine!=null)engine.Dispose();engine=null;
  bool resume=advanced;advanced=false;workspaceClips=0;transferring=interrupted=false;if(resume){ResetActivity();Visibility();}else island.Wake();string k=queued;queued="";var target=queuedClip;queuedClip=null;if(k!=""&&!exiting)Later(80,delegate{if(target!=null&&clips.Contains(target))Engine(k,target);else Action(k);});}
 public void Hot(int id){string[] keys={"","cut","tabCut","hide","pasteImage","stillCut","pasteImage"};if(id>0&&id<keys.Length)Action(keys[id]);}
 void PinKeys(){if(testing)return;Win.UnregisterHotKey(island.H,5);Win.UnregisterHotKey(island.H,6);if(!Yes("snipKeys",false))return;
  if(!Win.RegisterHotKey(island.H,5,16384,112)||!Win.RegisterHotKey(island.H,6,16384,114)){Win.UnregisterHotKey(island.H,5);Win.UnregisterHotKey(island.H,6);Pref["snipKeys"]=false;Notify("F1 或 F3 已占用");Send("prefs");}}
 public static string testDir;public static void Log(string s){if(testDir!=null)File.AppendAllText(Path.Combine(testDir,"run.log"),s+Environment.NewLine);}
 public void Locked(bool value){if(locked==value)return;locked=value;if(locked){
  // Drop a pending hand-off, including delayed "go". Keep the disconnected originals.
  if(transferring){interrupted=true;if(ready)Send("shutdown");}
  if(picker!=null)picker.Cancel();foreach(var c in clips.ToArray())c.DisconnectForPrivacy();}ResetActivity();Visibility();}
 void Setup(){
  if(!testing&&File.Exists(FileName))try{Pref=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(FileName))??Pref;}catch{}
  if(!Pref.ContainsKey("liquid"))Pref["liquid"]=true;if(!Pref.ContainsKey("thinEdge"))Pref["thinEdge"]=false;
  island=new Island(this);new System.Windows.Interop.WindowInteropHelper(island).EnsureHandle();Win.S=System.Windows.Interop.HwndSource.FromHwnd(island.H).CompositionTarget.TransformToDevice.M11;
  if(Yes("motion")&&SystemParameters.ClientAreaAnimation&&(!testing||File.Exists(Path.Combine(testDir,"trip")))){FoldMesh.Warm();FoldLayer.Prime(Yes("top"));}
  island.Topmost=Yes("top");island.Refresh();if(testing){island.Opacity=0;island.Show();RunTest();return;}
  island.Show();tray=new F.NotifyIcon{Icon=new System.Drawing.Icon(Path.Combine(AppDir,"FloatSpace.ico"),F.SystemInformation.SmallIconSize),Text="FloatSpace · 随地，去看",Visible=true};
  var menu=new F.ContextMenuStrip();string[] captions={"新剪取      Ctrl+Shift+1","独立标签页      Ctrl+Shift+2","粘贴图片      Ctrl+Shift+4","从窗口列表剪取","临时隐藏 / 恢复      Ctrl+Shift+3","找回后台窗口","停止全部实时剪取","展开灵动岛","打开画布","FloatSpace 设置","退出 FloatSpace"};
  string[] cmds={"cut","tabCut","pasteImage","windowCut","hide","showAll","stopLive","shelf","board","settings","quit"};for(int i=0;i<cmds.Length;i++){string k=cmds[i];if(i==4||i==7||i==10)menu.Items.Add(new F.ToolStripSeparator());menu.Items.Add(captions[i],null,delegate{Action(k);});}
  tray.ContextMenuStrip=menu;tray.MouseClick+=(s,e)=>{if(e.Button==F.MouseButtons.Left)Action(new[]{"settings","shelf","cut","pasteImage"}[(int)Win.Limit(Num("trayAction"),0,3)]);};
  for(int i=1;i<=4;i++)if(!Win.RegisterHotKey(island.H,i,16390,48+i))Notify("快捷键已占用 · 请使用托盘");PinKeys();
  SystemEvents.SessionSwitch+=(s,e)=>{if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.SessionUnlock)Post(delegate{SessionLocked(e.Reason==SessionSwitchReason.SessionLock);});};
  SystemEvents.PowerModeChanged+=(s,e)=>{if(e.Mode!=PowerModes.StatusChange)Post(delegate{Suspended(e.Mode==PowerModes.Suspend);});};
  SystemEvents.DisplaySettingsChanged+=delegate{Post(delegate{island.Refresh();foreach(var c in clips)c.Clamp();});};
  var tick=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};tick.Tick+=delegate{Tick();};tick.Start();Tick();
  if(!File.Exists(FileName))Engine("import");
 }
 void Shutdown(){exiting=true;FlushSettings();if(engine!=null)Send("shutdown");StopWorker();if(pipe!=null)pipe.Dispose();if(tray!=null){tray.Visible=false;tray.Dispose();}foreach(var c in clips)c.Unpark(false);}
 [STAThread] static void Main(string[] args){
  Win.SetProcessDPIAware();var r=new Resident();r.testing=args.Length>1&&args[0]=="--self-test";if(r.testing){testDir=args[1];Directory.CreateDirectory(testDir);if(!Directory.Exists(AppDir))AppDir=Path.GetDirectoryName(typeof(Resident).Assembly.Location);}
  bool fresh;using(var gate=new Mutex(true,r.testing?Guid.NewGuid().ToString():@"Local\FloatSpace.Resident.09",out fresh))using(var repeat=new EventWaitHandle(false,EventResetMode.AutoReset,r.testing?Guid.NewGuid().ToString():@"Local\FloatSpace.Open.09")){
   if(!fresh){if(!args.Contains("--login"))repeat.Set();return;}
   var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};app.Exit+=delegate{r.Shutdown();};
   app.DispatcherUnhandledException+=(s,e)=>{Log(e.Exception.ToString());if(!r.testing)try{Directory.CreateDirectory(Data);File.WriteAllText(Path.Combine(Data,"resident-error.log"),DateTime.Now+" "+e.Exception.GetType()+" "+e.Exception.StackTrace);}catch{}e.Handled=true;app.Shutdown(2);};
   app.Startup+=delegate{r.Setup();ThreadPool.RegisterWaitForSingleObject(repeat,delegate{r.Post(delegate{r.Action("settings");});},null,-1,false);};app.Run();
  }
 }
 void TestMotion(){
  var pic=new WriteableBitmap(240,120,96,96,PixelFormats.Bgr32,null);var pixels=new int[240*120];var src=new Clip(this,pic,"FloatSpace · 动态测试源");var dest=new Clip(this,AppLogo,"实时验证");
  var a=Win.Area(F.Screen.PrimaryScreen);var first=Win.GetForegroundWindow();int lost=0,delta=0,samples=0,draws=0,updates=0;IntPtr t=IntPtr.Zero;
  src.clean=true;src.SetRect(a.Left+21,a.Bottom-146,220);src.Show();src.Shape();src.Raise();dest.clean=true;dest.Image=pic;dest.SetRect(a.Left+276,a.Bottom-146,220);island.Opacity=0;
  var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
  tick.Tick+=delegate{draws++;int col=(draws/3)%2==0?0x165B94:0x00B88E;for(int j=0;j<pixels.Length;j++)pixels[j]=col;pic.WritePixels(new Int32Rect(0,0,240,120),pixels,960,0);
   if(draws==7){var box=src.VisibleBox;dest.Bind(src.H,box);dest.Show();dest.Shape();dest.Raise();Log("attached "+dest.Attach()+" passive "+dest.RejectsActivation());t=dest.thumb;}
   if(draws>9){if(Win.GetForegroundWindow()!=first)lost++;dest.SetRect(dest.View.Left+1.5,dest.View.Top,dest.View.Width);island.Left+=.5;int x=Win.Px(dest.Left+80),y=Win.Px(dest.Top+42);
    if(Win.Frame(dest.H).Dip.Contains(new Point(x/Win.S,y/Win.S))){var frame=Picker.Snap(new Win.Box(x,y,2,2));byte[] rgb=new byte[16];frame.CopyPixels(rgb,8,0);int n=rgb[1];if(Math.Abs(n-91)<6||Math.Abs(n-184)<6){samples++;if(delta!=0&&Math.Abs(n-delta)>60)updates++;delta=n;}}}
   if(draws==45){tick.Stop();Log("frames "+samples+" transitions "+updates+" lostFocus "+lost+" stable "+(dest.thumb==t&&t!=IntPtr.Zero));dest.Close();src.Close();Application.Current.Shutdown();}
  };tick.Start();
 }
 void TestFold(){
  Pref["motion"]=true;Pref["idle"]=0;Pref["hover"]=false;Pref["playfulness"]=87;
  var art=AppLogo;cover=art;id="1";song="山间来信";artist="FloatSpace";keys="111";playing=true;agent="工作中";clock="12:34";count=1;duration=205000;origin=Now-65000;
  for(int i=0;i<3;i++){var c=new Clip(this,art,"模拟片段 "+(i+1));c.stash=true;clips.Add(c);}
  int pass=0;Action run=null;run=delegate{
   if(pass==5){Pref["motion"]=false;island.Open(true);island.Open(false);if(!island.Settled(false))throw new Exception("motion");Log("motion off OK");Application.Current.Shutdown();return;}
   string edge=new[]{"top","right","bottom","left","free"}[pass];Pref["edge"]=edge;Pref["px"]=.5;Pref["py"]=.35;island.Open(true);island.Finish();
   Later(140,delegate{
    double w=island.Width,h=island.Height;island.frames.Clear();island.Open(false);
    Later(335,delegate{
     if(!island.Settled(false)||w!=island.Width||h!=island.Height)throw new Exception("unstable fold");
     Log(edge+" stable host, closed "+island.frames.Count+" render intervals");island.Open(true);
     Later(96,delegate{Rect current=island.visual;island.Open(false);if(island.visual!=current)throw new Exception("jump on close");});
     Later(156,delegate{Rect current=island.visual;island.Open(true);if(island.visual!=current)throw new Exception("jump on reopen");});
     Later(525,delegate{if(!island.Settled(true))throw new Exception("reopen");island.Open(false);island.sleeping=true;island.Refresh();});
     Later(840,delegate{if(!island.Settled(false)||Math.Min(island.visual.Width,island.visual.Height)!=12)throw new Exception("sleep");island.Wake();});
     Later(1160,delegate{if(!island.Settled(false)||island.sleeping)throw new Exception("wake");Log(edge+" reverse/sleep/wake OK");island.sleeping=true;island.Refresh();island.Finish();island.Open(true);});
     Later(1530,delegate{if(!island.Settled(true))throw new Exception("wake directly to panel");Log(edge+" direct wake OK");pass++;run();});
    });
   });};run();
 }
 void TestZoom(){
  Pref["wheel"]=10;Pref["motion"]=true;Pref["hover"]=false;
  var pic=new WriteableBitmap(600,360,96,96,PixelFormats.Bgr32,null);
  var src=new Clip(this,pic,"测试源");var c=new Clip(this,pic,"测试缩放",File.Exists(Path.Combine(testDir,"static")));var a=Win.Area(F.Screen.PrimaryScreen);
  src.Opacity=c.Opacity=0;src.SetRect(a.Left+40,a.Top+30,300);src.Show();c.SetRect(a.Left+220,a.Top+155,320);c.Show();var fg=Win.GetForegroundWindow();
  Later(220,delegate{
   if(!File.Exists(Path.Combine(testDir,"static"))){c.Bind(src.H,src.VisibleBox);if(!c.Attach())throw new Exception("attach");}var initial=c.thumb;
   double w0=c.View.Width;var pt=new Point(c.View.Left+.37*w0,c.View.Top+39+.21*w0);int changes=0;double last=w0,err=0;bool lost=false,activated=false;
   EventHandler sample=null;sample=(s,e)=>{var v=c.View;if(Math.Abs(v.Width-last)>.05){last=v.Width;changes++;}err=Math.Max(err,Math.Max(Math.Abs(v.Left+v.Width*.37-pt.X),Math.Abs(v.Top+39+v.Width*.21-pt.Y)));var front=Win.GetForegroundWindow();lost|=fg!=front;activated|=front==c.H||front==src.H||front==island.H;};CompositionTarget.Rendering+=sample;
   c.Wheel(pt,120);c.Wheel(pt,60);c.Wheel(pt,60);c.Wheel(pt,120);
   Later(650,delegate{
    CompositionTarget.Rendering-=sample;Log("zoom in width="+c.View.Width+" expected="+w0*1.331+" sizes="+changes+" anchor error="+err+" focusChanged="+lost+" activated="+activated);
    if(activated||changes<5||err>1.6||c.Zooming||Math.Abs(c.View.Width-w0*1.331)>1.1)throw new Exception("anchor/scale");
    c.Wheel(pt,120);Later(46,delegate{c.Wheel(pt,-480);});
    Later(660,delegate{
     Log("reverse width="+c.View.Width+" DWM="+(initial==c.thumb));if(c.Zooming||Math.Abs(c.View.Width-w0)>1.2||c.thumb!=initial)throw new Exception("reverse");
     c.SetRect(a.Right-253,a.Bottom-198,240);var p=new Point(c.View.Left+22,c.View.Top+80);c.Wheel(p,1080);
     Later(660,delegate{var r=c.View;if(!a.Contains(r)||c.Zooming)throw new Exception("bounds");Log("bounds OK");
      c.Wheel(p,-120);c.Hide();if(c.Zooming)throw new Exception("hidden");c.Show();Pref["motion"]=false;double old=c.View.Width;c.Wheel(new Point(c.View.Left+50,c.View.Top+70),-120);if(c.Zooming||Math.Abs(c.View.Width-old/1.1)>1.1)throw new Exception("instant");
      c.Close();src.Close();Log("zoom OK");Application.Current.Shutdown();});
    });
   });
  });
 }
 void TestTrip(){
  Pref["hover"]=false;Pref["motion"]=true;Pref["edge"]="top";Pref["idle"]=0;Pref["snap"]=24;
  var area=Win.Area(F.Screen.PrimaryScreen);var image=AppLogo;
  var src=new Clip(this,image,"测试来源");var c=new Clip(this,image,"收放测试",File.Exists(Path.Combine(testDir,"static")));src.Opacity=c.Opacity=0;
  src.SetRect(area.Left+68,area.Top+110,185);src.Show();c.SetRect(area.Left+192,area.Top+220,264);c.Show();clips.Add(c);island.Refresh();island.Finish();
  Later(210,delegate{
   if(!File.Exists(Path.Combine(testDir,"static"))){c.Bind(src.H,src.VisibleBox);if(!c.Attach())throw new Exception("DWM init");}else{c.Clean();Pref["edge"]="left";island.Refresh();island.Finish();}
   var thumb=c.thumb;var original=c.View;int steps=0,foldChecks=0,openChecks=0;bool activated=false;var prev=c.View;
   EventHandler sample=null;sample=(o,e)=>{var r=c.View;if(c.InFlight&&r!=prev){steps++;prev=r;}
    if(c.IsBending&&c.FoldProgress>.11&&c.FoldProgress<.89&&c.Masked){
     if(c.stash)foldChecks++;else openChecks++;
     if(c.IsVisible||Win.IsWindowVisible(c.H)||!src.IsVisible||!Win.IsWindowVisible(src.H))throw new Exception("flight visibility");
    }
    var fg=Win.GetForegroundWindow();activated|=fg==c.H||fg==src.H||fg==island.H;};CompositionTarget.Rendering+=sample;
   var preparation=System.Diagnostics.Stopwatch.StartNew();c.Stash();Log("fold prepare ms "+preparation.Elapsed.TotalMilliseconds.ToString("F1"));if(!c.InFlight||!c.stash||!c.IsBending)throw new Exception("departure");
   Later(540,delegate{Log("stash frames "+steps+" hidden "+!c.IsVisible);if(c.InFlight||c.IsVisible||c.IsBending||steps<3)throw new Exception("stash");
    steps=0;island.Open(true);island.Finish();island.UpdateLayout();preparation.Restart();c.Restore(null);island.FoldForClip();
    Log("unfold prepare ms "+preparation.Elapsed.TotalMilliseconds.ToString("F1"));
    if(!c.IsBending||!c.Masked||c.stash||c.FoldProgress<.9)throw new Exception("missing outward mesh");
    Later(610,delegate{Log("arrival frames "+steps+" visible "+c.IsVisible+" origin error "+(c.View.TopLeft-original.TopLeft).Length);if(steps<3||c.InFlight||c.IsBending||c.Masked||!c.IsVisible||!Win.IsWindowVisible(c.H)||c.stash||(c.View.TopLeft-original.TopLeft).Length>1.5)throw new Exception("arrival");
     Log("single visible layer, covered HWND checks in="+foldChecks+" out="+openChecks);
    if(foldChecks<1||openChecks<1)throw new Exception("missing visibility probes");
    bool reversed=false;EventHandler reverse=null;reverse=(o,e)=>{if(!c.InFlight||!c.stash||c.View.Width>=original.Width-2)return;CompositionTarget.Rendering-=reverse;var now=c.View;c.Restore(null);reversed=true;if((now.TopLeft-c.View.TopLeft).Length>1.5)throw new Exception("reversal jump");};CompositionTarget.Rendering+=reverse;c.Stash();
     Later(790,delegate{CompositionTarget.Rendering-=reverse;if(!reversed||!c.IsVisible||c.InFlight||c.stash||c.IsBending||c.View!=original)throw new Exception("reverse");Log("reversal OK");
      c.Stash();Later(510,delegate{
       if(c.InFlight||!c.stash||c.IsVisible)throw new Exception("second stash");
       c.Restore(null);
       Later(145,delegate{
        if(!c.IsBending||c.stash||!c.Masked)throw new Exception("premature return");
        var prior=c.View;c.Sync();c.Stash();
        if(!c.IsBending||!c.stash||c.IsVisible||prior!=c.View)throw new Exception("reverse on outward");
       });
       Later(650,delegate{
        if(c.InFlight||c.IsVisible||!c.stash||c.IsBending||c.Masked)throw new Exception("reverse cleanup");
        Log("unfold to fold reversal OK");
        var drop=new Point(area.Left+area.Width*.63,area.Top+area.Height*.43);c.PullTo(drop);if(!c.IsVisible||!c.InFlight||c.View.Width>113)throw new Exception("preview");c.CancelPull();if(c.IsVisible||!c.stash)throw new Exception("cancel");c.PullTo(drop);var carried=c.View;c.Restore(drop);
       if(!c.IsBending||!c.Masked||c.View!=carried)throw new Exception("drop continuity");
       Later(560,delegate{CompositionTarget.Rendering-=sample;var err=(c.View.TopLeft-new Point(drop.X-original.Width/2,drop.Y-18)).Length;
        Log("end "+c.View+" target "+drop+" flight "+c.InFlight+" masked "+c.Masked+" phase "+c.FoldProgress); Log("drop error "+err+" live "+(thumb!=IntPtr.Zero)+" same thumb "+(c.thumb==thumb)+" activated "+activated);if(err>1.5||activated||thumb!=c.thumb||c.InFlight||c.Masked)throw new Exception("drop");
        Win.Box windowBounds;
        if(!Win.GetWindowRect(c.H,out windowBounds)||Math.Abs(windowBounds.l-Win.Px(c.View.X))>2||Math.Abs(windowBounds.t-Win.Px(c.View.Y))>2)throw new Exception("window position");
        c.Stash();away=true;Visibility();if(c.InFlight||c.IsVisible)throw new Exception("hide");away=false;Visibility();Pref["motion"]=false;c.Restore(null);if(c.InFlight||!c.IsVisible)throw new Exception("off");
        c.CheckRelease();island.CheckRelease();Log("release tests OK");c.Remove();src.Close();Log("trip OK");Application.Current.Shutdown();
       });
       });
      });
     });
    });
   });
  });
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern int GetWindowRgnBox(IntPtr hwnd,out Win.Box box);
 void CheckSurface(Clip c,bool live){
  int w=Win.Px(c.View.Width),h=Win.Px(c.View.Height);Win.Box box;
  if(live){if(!c.AllowsTransparency&&GetWindowRgnBox(c.H,out box)>0&&box.l==0&&box.t==0&&Math.Abs(box.W-w)<=1&&Math.Abs(box.H-h)<=1)return;throw new Exception("native region");}
  if(!c.AllowsTransparency)throw new Exception("missing alpha surface");
  var target=new RenderTargetBitmap(w+16,h+12,96*Win.S,96*Win.S,PixelFormats.Pbgra32);target.Render((System.Windows.Media.Visual)c.Content);byte[] p=new byte[4];
  foreach(var x in new[]{w/2,w-3,w+7}){target.CopyPixels(new Int32Rect(x,h/2,1,1),p,4,0);if(x>w?p[3]!=0:p[3]!=255||p[0]>8)throw new Exception("edge gap or overspill");}
 }
 void TestPacing(){
  Pref["motion"]=true;Pref["hover"]=false;Pref["wheel"]=10;Pref["idle"]=0;
  var a=Win.Area(F.Screen.PrimaryScreen);bool live=!File.Exists(Path.Combine(testDir,"static"));
  var pic=new WriteableBitmap(1920,1080,96,96,PixelFormats.Bgr32,null);pic.Freeze();
  var src=new Clip(this,pic,"测试源");var c=new Clip(this,pic,"浮窗 · 连续滚轮测试",!live);src.Opacity=c.Opacity=0;src.clean=true;
  src.SetRect(a.Left+24,a.Top+32,320);src.Show();c.SetRect(a.Left+265,a.Top+190,460);c.Show();
  Later(360,delegate{
   if(live){c.Bind(src.H,src.VisibleBox);if(!c.Attach())throw new Exception("no thumbnail");}
   double initial=c.View.Width;var pt=new Point(c.View.Left+.35*initial,c.View.Top+39+.19*initial);
   var sw=Stopwatch.StartNew();int next=0,stale=0,frames=0,resizes=0;double last=initial,host=c.Width,err=0;var times=new List<double>();
   bool feeding=false;EventHandler step=null;step=(o,e)=>{if(feeding)return;
    double now=sw.Elapsed.TotalMilliseconds;var v=c.View;
    if(now<2520){
     if(Math.Abs(host-c.Width)>.01){host=c.Width;resizes++;}
     if(Math.Abs(last-v.Width)>.001){last=v.Width;times.Add(now);}else if(frames>0)stale++;
     err=Math.Max(err,Math.Abs(pt.X-v.Left-.35*v.Width));frames++;
    }
    if(next<36&&now>=next*70){feeding=true;int i=next++;c.Wheel(pt,(i%12<6?120:-120));feeding=false;}
    if(now<3070)return;CompositionTarget.Rendering-=step;
    if(next!=36||resizes!=0||times.Count<12||c.Zooming||Math.Abs(c.View.Width-initial)>1.1||err>1.5)throw new Exception("scale stability");
    var intervals=times.Skip(1).Select((x,j)=>x-times[j]).OrderBy(x=>x).ToArray();
    Log("width "+c.View.Width+" original="+initial+" next="+next+" zooming="+c.Zooming);
    Log("live="+live+" tier="+(RenderCapability.Tier>>16)+" events="+frames+" changes="+times.Count+" repeats="+stale+" resizes="+resizes+" error="+err.ToString("F2"));
    Log("median="+intervals[intervals.Length/2].ToString("F2")+" p95="+intervals[(int)(intervals.Length*.95)].ToString("F2")+" max="+intervals.Last().ToString("F2")+" over20="+intervals.Count(x=>x>20));
    CheckSurface(c,live);Pref["motion"]=false;c.Wheel(pt,480);Later(140,delegate{CheckSurface(c,live);c.Wheel(pt,-960);Later(140,delegate{CheckSurface(c,live);Log("surface bounds OK");c.Close();src.Close();Log("pace OK");Application.Current.Shutdown();});});
   };CompositionTarget.Rendering+=step;
  });
 }
 void RunTest(){
  if(File.Exists(Path.Combine(testDir,"review"))){Pref["motion"]=false;Pref["hover"]=false;Later(140,ReviewLifecycle);return;}
  if(File.Exists(Path.Combine(testDir,"station"))){Pref["hover"]=false;Later(130,island.TestStation);return;}
  if(File.Exists(Path.Combine(testDir,"mesh"))){Pref["hover"]=false;var demo=AppLogo;var clip=new Clip(this,demo,"FloatSpace · 随地，去看",true);clip.SetRect(100,200,290);Later(120,delegate{clip.TestFoldMesh();Application.Current.Shutdown();});return;}
  if(File.Exists(Path.Combine(testDir,"pet"))){Pref["hover"]=false;Later(150,delegate{island.TestPet();Application.Current.Shutdown();});return;}
  if(File.Exists(Path.Combine(testDir,"liquid"))){Pref["hover"]=false;Pref["motion"]=false;Pref["liquid"]=true;
   var demoArt=AppLogo;cover=demoArt;id="1";song="山间来信";artist="FloatSpace";keys="111";playing=true;agent="工作中";clock="12:34";count=1;duration=205000;origin=Now-65000;
   for(int j=0;j<7;j++){var c=new Clip(this,demoArt,"动态画面 "+(j+1));c.stash=j%2==0;clips.Add(c);}Later(180,delegate{island.TestLiquid();Application.Current.Shutdown();});return;}
  if(File.Exists(Path.Combine(testDir,"pace"))){TestPacing();return;}
  if(File.Exists(Path.Combine(testDir,"trip"))){TestTrip();return;}
  if(File.Exists(Path.Combine(testDir,"zoom"))){TestZoom();return;}
  if(File.Exists(Path.Combine(testDir,"dock"))){Pref["motion"]=true;Pref["hover"]=false;Pref["snap"]=24;agent="Codex 工作中";clock="2:47";count=1;Later(160,delegate{island.CheckDock();Application.Current.Shutdown();});return;}
  if(File.Exists(Path.Combine(testDir,"pointer"))){
   Pref["motion"]=false;Pref["hover"]=false;id="1";song="测试";playing=true;origin=Now;keys="111";
   int round=0;Action run=null;run=delegate{if(round==10){Log("pointer OK");Application.Current.Shutdown();return;}
    Pref["edge"]=new[]{"top","left","right","bottom","free"}[round/2];keys=round%2==0?"111":"010";island.Open(true);island.Finish();
    Later(120,delegate{island.CheckPointers();Log(Str("edge")+" "+keys+" OK");round++;run();});};run();return;}

  if(File.Exists(Path.Combine(testDir,"fold"))){TestFold();return;}
  if(File.Exists(Path.Combine(testDir,"motion"))){TestMotion();return;}
  if(File.Exists(Path.Combine(testDir,"workspace"))){
   Pref["theme"]="ice";Log("init");Engine("import");
   Later(2800,delegate{if(engine==null){Log("settings");Engine("settings");}});
   Later(5400,delegate{Send("dismiss");});
   Later(6600,delegate{if(engine!=null){Log("still open");return;}var c=new Clip(this,AppLogo,"测试");c.Opacity=0;Add(c);Log("board");Engine("toBoard",c);});
   Later(10700,delegate{Log("handoff "+advanced+" "+clips.Count);Send("shutdown");});
   Later(12500,delegate{Log("end "+advanced);Application.Current.Shutdown();});return;}
  var grid=new int[600*380];for(int y=60;y<310;y++)for(int x=85;x<495;x++)grid[y*600+x]=0xEEEEEE;
  var b=new Win.Box(0,0,600,380);var one=new Edges(b,grid).Detect(b,190,140);Log("region "+one.l+","+one.t+","+one.W+","+one.H);if(one.W!=410||one.H!=250)throw new Exception("auto area");
  Log("noactivate island "+island.RejectsActivation());island.Close();Log("island X "+island.IsVisible);
  Pref["idle"]=5;Pref["edge"]="top";Pref["device"]=F.Screen.PrimaryScreen.DeviceName;Pref["theme"]="smoke";Pref["motion"]=true;Pref["opacity"]=96;
  var art=Win.Png(AppLogo);Receive("art|3|"+Convert.ToBase64String(art));
  Receive("media|3|1|111|"+Convert.ToBase64String(Encoding.UTF8.GetBytes("山间来信"))+"|RmxvYXRTcGFjZQ==|"+Convert.ToBase64String(Encoding.UTF8.GetBytes("网易云音乐"))+"|system|212000|"+(Now-98100)+"|1|1000");Receive("agents|"+(Now/1000-481)+",0,1,"+Now/1000);
  island.Finish();Log("start");
  Later(480,delegate{island.SavePreview(Path.Combine(testDir,"fold.png"));island.frames.Clear();island.Open(true);});
  Later(970,delegate{island.SavePreview(Path.Combine(testDir,"panel.png"));Log("frames "+String.Join(",",island.frames));Pref["edge"]="right";Pref["theme"]="mist";island.Open(false);island.Finish();});
  Later(1200,delegate{island.SavePreview(Path.Combine(testDir,"right.png"));island.Open(true);island.Finish();});
  Later(1440,delegate{island.SavePreview(Path.Combine(testDir,"side.png"));island.Open(false);Pref["edge"]="top";var img=Win.Load(art);for(int i=0;i<4;i++){
    var pic=new WriteableBitmap(1920,1080,96,96,PixelFormats.Bgr32,null);pic.Lock();pic.AddDirtyRect(new Int32Rect(0,0,1920,1080));pic.Unlock();pic.Freeze();var c=new Clip(this,pic,"测试画面");c.Opacity=0;Add(c);
   }Tile();Pref["motion"]=false;var clip=clips.Last();clip.Clean();clip.Stash();if(clip.IsVisible)throw new Exception("stash");clip.Restore(null);if(!clip.IsVisible)throw new Exception("restore");Log("four "+clip.RejectsActivation());clip.Close();Later(60,delegate{Log("close to stash "+(clip.stash&&!clip.IsVisible));clip.Restore(null);Pref["motion"]=true;});});
  Later(2550,delegate{var c=clips.Last();var s=clips.First();var box=s.VisibleBox;c.Bind(s.H,box);Log("DWM "+c.Attach());var t=c.thumb;c.SetRect(c.View.Left+48,c.View.Top,c.View.Width*.94);Log("move "+(t!=IntPtr.Zero&&t==c.thumb));Log("live passive "+c.RejectsActivation());var before=Win.GetForegroundWindow();int events=0,lost=0;var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(12)};timer.Tick+=delegate{if(Win.GetForegroundWindow()!=before)lost++;events++;c.Left+=.5;island.Left+=.5;s.Draw();if(events==34){timer.Stop();Log("drag ticks "+events+" focus changed "+lost+" same thumbnail "+(c.thumb==t));c.Stop();foreach(var item in clips.ToArray())item.Remove();island.Refresh();Log("removed");}};timer.Start();});
  Later(4000,delegate{Log("complete");Application.Current.Shutdown();});
 }
}
