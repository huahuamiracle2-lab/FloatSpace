using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

partial class Resident {
 // Session and power events arrive independently and in either order.
 bool sessionBlocked, asleep, askingExit;
 int workspaceClips;
 void SessionLocked(bool value){sessionBlocked=value;Locked(sessionBlocked||asleep);}
 void Suspended(bool value){asleep=value;Locked(sessionBlocked||asleep);}

 DispatcherTimer pendingSave;
 void ScheduleSave(){
  if(testing)return;
  if(pendingSave==null){
   pendingSave=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(200)};
   pendingSave.Tick+=delegate{FlushSettings();};
  }
  pendingSave.Stop();pendingSave.Start();
 }
 void FlushSettings(){if(pendingSave!=null&&pendingSave.IsEnabled){pendingSave.Stop();Save();}}
 string ExitWarning(){
  int number=Math.Max(clips.Count,advanced?workspaceClips:0);
  string message=number==0?"":"退出将清除本次的 "+number+" 个画面，包括已收起的画面。需要保留的图片请先另存。";
  if(focus.Active&&!focus.finished)message+=(message==""?"":"\n")+"当前的"+focus.Label+"计时将结束。";
  return message;
 }
 void RequestExit(){
  if(askingExit||exiting||locked)return;
  string reason=ExitWarning();
  if(reason.Length!=0){
   askingExit=true;
   try{
    if(testing){Log("exit cancelled in self-test");return;}
    if(MessageBox.Show(reason+"\n\n确定退出 FloatSpace 吗？","退出 FloatSpace",MessageBoxButton.OKCancel,
        MessageBoxImage.Information,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
   }finally{askingExit=false;}
  }
  if(!locked)Application.Current.Shutdown();
 }
}

partial class Island {
 void EnterIsland(Point p){
  inside=true;Hover(p);last=Resident.Now;int generation=++token;
  if(drag||press||transforming||open)return;
  Action reveal=delegate{
   if(generation!=token||!inside||press||suppress||target||transforming||open||!IsVisible)return;
   if(Host.Yes("hover"))Open(true);else Wake();
  };
  int delay=(int)Host.Num("delay");if(delay>0)Resident.Later(delay,reveal);else reveal();
 }
 // Keep pixel-like deltas for lists. Pages and volume need a full wheel step.
 int wheelRemainder,wheelZone=-1;
 long wheelLast;
 bool StepWheel(int zone,int delta){
  long now=Resident.Now;
  if(wheelZone!=zone||now-wheelLast>260||(long)delta*wheelRemainder<0)wheelRemainder=0;
  wheelLast=now;wheelZone=zone;wheelRemainder+=delta;
  if(Math.Abs(wheelRemainder)<120)return false;
  wheelRemainder%=120;return true;
 }
 void IslandWheel(Point p,int delta){
  if(delta==0||press||drag)return;
  if(!liquid){scroll=Win.Limit(scroll-delta*.45,0,Math.Max(0,rows-viewport));Draw();return;}
  if(!open){if(StepWheel(0,delta))SetFace((face+(delta>0?2:1))%3);return;}
  if((Host.Yes("volumeWheel")&&music&&(page==0||page==2)&&OnMedia(p))||hot=="up"||hot=="down"||hot=="mute"){
   if(StepWheel(1,delta))Volume(delta>0?"up":"down");return;
  }
  double y=p.Y+Top-visual.Y+(edge=="bottom"?43:0);
  double max=Host.clips.Count*60-goal.Height+126;
  if(page==1&&max>0&&y>=58&&y<goal.Height-68){
   wheelRemainder=0;scroll=Win.Limit(scroll-delta*.45,0,max);Draw();return;
  }
  if(StepWheel(2,delta))ChangePage((page+(delta>0?4:1))%5);
 }
}

partial class Clip {
 double? peekOpacity;
 internal void BeginPeek(){if(!peekOpacity.HasValue&&Host.Yes("peek")){peekOpacity=Opacity;Opacity=.06;}}
 internal void EndPeek(){if(peekOpacity.HasValue){Opacity=peekOpacity.Value;peekOpacity=null;}}
 internal string ToolAt(Point p){
  double dx=View.Width-p.X;
  if(dx<0||p.Y<0||p.Y>=37)return "";
  if(clean){
   if(thumb!=IntPtr.Zero||!IsMouseOver||p.Y<6||p.Y>=34||dx<6||dx>76)return "";
   return dx<38?"menu":"clean";
  }
  if(dx<37)return "menu";
  if(dx<70)return "clean";
  if(dx<101)return CanReconnect?"resume":src!=IntPtr.Zero?"freeze":"";
  return "";
 }
 void HoverTool(Point p){
  Cursor next=ToolAt(p)!=""?Cursors.Hand:null;
  if(Cursor!=next)Cursor=next;
 }
 // No active DWM thumbnail or process lease is kept across a lock. A manual
 // request must match the same HWND, owner, process lifetime, title and size.
 IntPtr priorSource;
 long priorStart;
 string priorTitle;
 internal bool CanReconnect{get{return priorSource!=IntPtr.Zero;}}
 void ClearPrior(){priorSource=IntPtr.Zero;priorStart=0;priorTitle=null;}
 long ProcessStart(){try{using(var p=Process.GetProcessById(pid))return p.StartTime.ToUniversalTime().Ticks;}catch{return 0;}}
 string SourceTitle(IntPtr window){var text=new StringBuilder(1024);int size=Win.GetWindowTextW(window,text,text.Capacity);return size>0&&size<text.Capacity-1?text.ToString():null;}
 internal void DisconnectForPrivacy(){
  EndPeek();if(src==IntPtr.Zero)return;
  var window=src;long epoch=Valid()?ProcessStart():0;var title=epoch!=0?SourceTitle(window):null;
  Stop();if(title!=null){priorSource=window;priorTitle=title;priorStart=epoch;Draw();}
 }
 internal bool Reconnect(){
  if(!CanReconnect||Host.locked||Host.advanced||Host.away||Host.picker!=null||Host.exiting||!Host.clips.Contains(this))return false;
  int owner;IntPtr window=priorSource;
  if(Win.GetWindowThreadProcessId(window,out owner)!=tid||owner!=pid||ProcessStart()!=priorStart){
   Stop();Host.Notify("原窗口已关闭 · 请重选");return false;
  }
  if(!Win.IsWindowVisible(window)||Win.IsIconic(window)){Host.Notify("请先还原原窗口");return false;}
  var box=Win.Frame(window);
  if(Math.Abs(box.W-sw)>2||Math.Abs(box.H-sh)>2||SourceTitle(window)!=priorTitle){Host.Notify("来源变化 · 请重选");return false;}
  src=window;
  if(!Attach()){src=IntPtr.Zero;Host.Notify("无法恢复 · 请重选");return false;}
  ClearPrior();stopped=mini=false;Draw();Host.island.Refresh();
  if(IsMouseOver)HoverTool(Mouse.GetPosition(this));
  return true;
 }
}

partial class Island {
 internal void CheckLifecycle(){
  Host.Pref["hover"]=true;Host.Pref["delay"]=0;Host.Pref["idle"]=1;
  Open(true,true);Finish();EnterIsland(new Point(4,4));inside=false;last=Resident.Now-10000;Tick();
  CheckStation(pin&&open&&!sleeping,"pin survives hover and idle");
  Open(false);Finish();EnterIsland(new Point(4,4));Finish();
  CheckStation(open&&!pin,"hover reopens unpinned");
  ChangePage(1);var p=new Point(40,100);
  for(int i=0;i<7;i++)IslandWheel(p,-15);
  CheckStation(page==1,"partial wheel");IslandWheel(p,-15);CheckStation(page==2,"short list page wheel");
  CheckStation(!StepWheel(2,30)&&!StepWheel(2,-100)&&!StepWheel(0,-90),"wheel direction and target reset");
  Open(false);Finish();inside=false;Host.Pref["hover"]=false;
 }
}
partial class Resident {
 static void VerifyReview(bool ok,string check){if(!ok)throw new Exception(check);Log(check+" OK");}
 void ReviewLifecycle(){
  island.CheckLifecycle();
  VerifyReview(ExitWarning()=="","empty exit");
  focus.Change("focusWork",Now,25,5);focus.Change("focusToggle",Now,25,5);
  VerifyReview(ExitWarning().Contains("专注"),"paused timer exit");focus.Change("focusStop",Now,25,5);
  advanced=true;Message("clip-count:3");VerifyReview(ExitWarning().Contains("3 个"),"workspace count");
  Message("request-quit");advanced=false;workspaceClips=0;
  var image=AppLogo;
  var source=new Clip(this,image,"source");source.Title="FloatSpace demo A";source.Opacity=0;
  var c=new Clip(this,image,"capture");c.Opacity=0;
  var b=new Clip(this,image,"second",true);b.Opacity=0;
  var probe=new Clip(this,image,"opacity",true);probe.Opacity=.53;
  probe.BeginPeek();probe.BeginPeek();VerifyReview(probe.Opacity==.06,"hold space");probe.EndPeek();probe.EndPeek();
  VerifyReview(probe.Opacity==.53,"restore custom opacity");probe.Close();
  source.SetRect(80,118,210);source.Show();c.SetRect(322,120,300);c.Show();clips.Add(c);
  Later(160,delegate{
   c.Bind(source.H,source.VisibleBox);VerifyReview(c.Attach(),"DWM connected");
   var pt=new Point(c.View.Width-22,20);
   VerifyReview(c.ToolAt(pt)=="menu","toolbar visible");c.Clean();
   VerifyReview(c.ToolAt(pt)==""&&c.ToolAt(new Point(c.View.Width-54,20))=="","no invisible buttons");c.Clean();
   transferring=true;SessionLocked(true);Suspended(true);Suspended(false);
   Message("take");Message("imported");VerifyReview(interrupted&&!advanced&&clips.Contains(c),"lock cancels pending import");transferring=interrupted=false;
   VerifyReview(locked&&!c.IsVisible&&c.src==IntPtr.Zero&&c.thumb==IntPtr.Zero&&!c.Reconnect(),"resume before unlock blocked");
   SessionLocked(false);
   VerifyReview(c.IsVisible&&c.CanReconnect&&c.State=="待恢复"&&c.thumb==IntPtr.Zero&&c.ToolAt(new Point(c.View.Width-85,20))=="resume","no auto reconnect");
   c.SavePreview(Path.Combine(testDir,"resume.png"));
   source.Title="FloatSpace demo B";VerifyReview(!c.Reconnect()&&c.thumb==IntPtr.Zero,"changed title blocked");
   source.Title="FloatSpace demo A";VerifyReview(c.Reconnect()&&c.thumb!=IntPtr.Zero&&!c.CanReconnect,"explicit reconnect");
   GroupAction();VerifyReview(c.stash&&ExitWarning().Contains("1 个"),"stashed exit");
   Suspended(true);SessionLocked(true);SessionLocked(false);VerifyReview(locked,"unlock before resume blocked");Suspended(false);
   VerifyReview(!c.IsVisible&&c.Reconnect()&&!c.IsVisible&&c.stash,"explicit restore stays stashed");
   Add(b);GroupAction();GroupAction();VerifyReview(c.stash&&!b.stash&&packed.Count==0,"restore latest batch only");
   c.Restore(null);SessionLocked(true);SessionLocked(false);c.Stop();VerifyReview(!c.CanReconnect&&!c.Reconnect(),"manual stop forgets source");
   c.Bind(source.H,source.VisibleBox);c.Sync();SessionLocked(true);SessionLocked(false);
   int originalWidth=Win.Frame(source.H).W;source.Width+=55;source.UpdateLayout();
   Later(110,delegate{
    VerifyReview(Win.Frame(source.H).W!=originalWidth&&!c.Reconnect()&&c.thumb==IntPtr.Zero,"resized source blocked");
    source.Close();VerifyReview(!c.Reconnect()&&!c.CanReconnect,"closed source blocked");
    c.Remove();b.Remove();VerifyReview(ExitWarning()=="","removed all");Log("review complete");Application.Current.Shutdown();
   });
  });
 }
}
