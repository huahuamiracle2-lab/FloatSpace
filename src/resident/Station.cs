using System;
using System.Windows;
using System.IO;
using System.Windows.Media;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;

// One shared meter for the default multimedia output. This interface only
// returns a scalar peak. We never request samples or open a recording device.
internal sealed class OutputPeak {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Enumerator{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Devices{
  void SkipEnum();void GetDefaultAudioEndpoint(int flow,int role,out Endpoint endpoint);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Endpoint{
  void Activate(ref Guid iid,int context,IntPtr param,[MarshalAs(UnmanagedType.IUnknown)]out object obj);
 }
 [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Meter{void GetPeakValue(out float peak);}
 volatile bool wanted;
 volatile float level=-1;
 public float Peak{get{return level;}}
 int running;
 public void Listen(bool enable){
  wanted=enable;
  if(enable&&Interlocked.CompareExchange(ref running,1,0)==0)ThreadPool.QueueUserWorkItem(Measure);
 }
 static void Free(object obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
 void Measure(object unused){
  try{
   while(wanted){
    Devices list=null;Endpoint device=null;object handle=null;
    try{
     list=(Devices)new Enumerator();list.GetDefaultAudioEndpoint(0,1,out device);
     var iid=typeof(Meter).GUID;device.Activate(ref iid,23,IntPtr.Zero,out handle);var meter=(Meter)handle;
     for(int i=0;i<240&&wanted;i++){
      float value;meter.GetPeakValue(out value);level=value;Thread.Sleep(22);
     }
    }catch{level=-1;for(int i=0;i<20&&wanted;i++)Thread.Sleep(65);}
    finally{Free(handle);Free(device);Free(list);}
   }
  }finally{level=-1;Interlocked.Exchange(ref running,0);if(wanted&&Interlocked.CompareExchange(ref running,1,0)==0)ThreadPool.QueueUserWorkItem(Measure);}
 }
}

// A wall-clock deadline survives sleep and changes of desktop renderer.
// Paused time is stored separately and never drifts during a pause.
internal sealed class FocusSession {
 public long end,held,length,remindUntil;
 public bool rest,finished;
 public bool Active{get{return length>0;}}
 public bool Running{get{return end>0;}}
 public long Left(long now){return Math.Max(0,Math.Min(length,Running?end-now:held));}
 public string Label{get{return rest?"休息":"专注";}}
 public string Status{get{return Label+(finished?"结束":Running?"中":"暂停");}}
 public string Remaining{get{return Resident.Time((Left(Resident.Now)+999)/1000).PadLeft(5,'0');}}
 public object Snapshot{get{return new{end,held,length,rest,finished,remindUntil};}}
 public bool Expire(long now){if(!Running||now<end)return false;end=held=0;finished=true;remindUntil=now+12000;return true;}
 public bool Change(string key,long now,int work,int relax){
  if(key=="focusStop"){end=held=length=0;rest=finished=false;return true;}
  if(key=="focusToggle"&&Active&&!finished){
   if(Expire(now))return true;
   if(Running){held=Left(now);end=0;}else{end=now+held;held=0;}return true;
  }
  if((key!="focusWork"&&key!="focusRest")||(Active&&!finished))return false;
  rest=key=="focusRest";finished=false;held=0;
  length=Math.Max(1,Math.Min(90,rest?relax:work))*60000L;end=now+length;return true;
 }
}
partial class Resident {
 // Only the clips stashed by the last group action belong to this batch.
 internal readonly System.Collections.Generic.HashSet<Clip> packed=new System.Collections.Generic.HashSet<Clip>();
 internal void GroupAction(){
  packed.RemoveWhere(c=>!clips.Contains(c)||!c.stash);
  var entries=clips.FindAll(c=>!c.stash);
  bool restore=entries.Count==0;
  if(restore)entries=clips.FindAll(c=>packed.Contains(c));
  if(entries.Count==0)return;
  if(!restore)packed.Clear();
  island.FoldForClip();
  foreach(var c in entries){if(restore)c.Restore(null);else{c.Stash();if(c.stash)packed.Add(c);}}
  island.Refresh();
 }
 internal readonly FocusSession focus=new FocusSession();
 internal int WorkMinutes{get{return (int)Win.Limit(Num("focusMinutes",25),1,90);}}
 internal int RestMinutes{get{return (int)Win.Limit(Num("restMinutes",5),1,30);}}
 internal void FocusAction(string key){
  if(focus.Change(key,Now,WorkMinutes,RestMinutes))FocusChanged();
 }
 void FocusChanged(){
  if(advanced){if(ready)Send("focus");return;}
  if(!locked&&!away){island.Wake();island.Refresh();if(focus.finished){island.ReactToTask();island.RemindFocus();}}
 }
}
partial class Island {
 readonly DrawingGroup waveInk=new DrawingGroup();
 readonly OutputPeak outputMeter=new OutputPeak();
 readonly Stopwatch waveWatch=Stopwatch.StartNew();
 readonly double[] heights={5,9,12,7,4};
 double waveTime,levelEnvelope;
 bool waving;Brush waveTint;
 int waveFrames;
 bool HasWave{get{return liquid&&music&&Host.playing&&!target&&!sleeping&&face==0&&Host.hint==""&&!ShowTimer&&(!open||side)&&IsVisible&&!Host.away&&!Host.locked&&!Host.advanced;}}
 int WaveMode{get{return (int)Host.Num("waveMode",1);}}
 void TrackWave(){
  bool active=HasWave&&motion&&WaveMode!=0;
  outputMeter.Listen(active&&WaveMode==1&&!Host.testing);
  if(active==waving)return;
  if(!active){StopWave();return;}
  waving=true;waveTime=waveWatch.Elapsed.TotalSeconds;levelEnvelope=0;
  DrawWave(waveTime,.016,-1);CompositionTarget.Rendering+=WaveFrame;
 }
 void StopWave(){outputMeter.Listen(false);if(waving){CompositionTarget.Rendering-=WaveFrame;waving=false;}}
 void WaveFrame(object sender,EventArgs args){
  if(!HasWave||!motion||WaveMode==0){StopWave();return;}
  double t=waveWatch.Elapsed.TotalSeconds,dt=t-waveTime;if(dt<.006)return;
  waveTime=t;DrawWave(t,Math.Min(dt,.06),WaveMode==1?outputMeter.Peak:-1);waveFrames++;
 }
 // Animate only this retained layer, never the window, labels or artwork.
 void DrawWave(double t,double dt,double peak){
  double p=peak>0?Math.Min(1,Math.Pow(peak,.42)*1.48):0;
  levelEnvelope+=(p-levelEnvelope)*(1-Math.Exp(-dt*(p>levelEnvelope?27:6.8)));
  using(var layer=waveInk.Open()){
   for(int i=0;i<5;i++){
    double beat=.5+.29*Math.Sin(t*(8.5+i*.75)+i*1.74)+.16*Math.Sin(t*15.2-i*1.18)+.05*Math.Cos(t*4.3+i*4);
    double shape=1-.17*Math.Abs(2-i);
    double aim=3+shape*((.08+beat)*10+levelEnvelope*(5+beat*6));
    heights[i]+=(aim-heights[i])*(1-Math.Exp(-dt*(aim>heights[i]?23:14)));
    double hh=heights[i];layer.DrawRoundedRectangle(waveTint??fg,null,new Rect(i*5.1-11.48,-hh/2,2.56,hh),1.28,1.28);
   }
  }
 }
 void SoundMark(double x,double y){
  if(!waving){Icon(0xE8D6,x,y,15,fg);return;}
  waveTint=fg;dc.PushTransform(new TranslateTransform(x,y));dc.DrawDrawing(waveInk);dc.Pop();
 }
 public void RemindFocus(){if(!liquid)Host.Notify(Host.focus.Label+"结束");}
 bool ShowTimer{get{return liquid&&Host.focus.Active&&(Host.focus.finished?Resident.Now<Host.focus.remindUntil:face==0)&&!target&&Host.hint=="";}}
 void TimerBadge(double w,double h,bool vertical){
  var f=Host.focus;double x=vertical?w*.5:23,y=vertical?h*.5-47:h*.5;
  Icon(f.finished?0xE73E:f.Running?0xE916:0xE769,x,y,16,fg);
  string label=f.finished?(f.rest?"休息结束":"专注完成"):f.Status;
  if(vertical){for(int i=0;i<label.Length;i++)Glyph(label.Substring(i,1),x,h*.5+(i-(label.Length-1)*.5)*15,12,fg,true,TextAlignment.Center);
   Glyph(f.finished?"✓":f.Remaining,x,h*.5+48,10.5,accent,true,TextAlignment.Center);}
  else{Glyph(label,40,y,13,fg,true);Glyph(f.finished?(f.rest?"继续吧":"歇一歇"):f.Remaining,w-17,y,13,accent,true,TextAlignment.Right);}
 }
 void HomeTool(double x,double y){
  int j=(int)Win.Limit(Host.Num("homeTool"),0,4);
  HomeAction(new[]{"board","pasteImage","stillCut","nav4home","windowCut"}[j],new[]{"画布","贴图","静态截图","专注","选窗口"}[j],new[]{0xECAA,0xE77F,0xE722,0xE916,0xE8B9}[j],x,y);
 }
 void TimeButton(string key,string text,double x,double y,double width,bool primary){
  hits[key]=new Rect(x,y,width,39);R(x,y,width,39,19.5,primary?fg:hot==key?pill:(Host.Str("theme")=="mist"||Host.Str("theme")=="ice"?B("#1414395B"):over));
  if(primary&&hot==key)R(x,y,width,39,19.5,B("#258998AC"));
  T(text,x,y+19.5,width,13,primary?(Host.Str("theme")=="mist"||Host.Str("theme")=="ice"?White:Dark):fg,true,TextAlignment.Center);
 }
 void FocusPanel(double w,double oy){
  var f=Host.focus;double x=w*.262,y=174+oy,r=76;
  var center=new Point(x,y);var progress=f.Active?1-f.Left(Resident.Now)/(double)f.length:0;
  bool pale=Host.Str("theme")=="mist"||Host.Str("theme")=="ice";
  dc.DrawEllipse(null,new Pen(pale?B("#2016365B"):B("#30FFFFFF"),6),center,r,r);
  if(progress>=.99999)dc.DrawEllipse(null,new Pen(accent,6),center,r,r);
  else if(progress>0){var curve=new StreamGeometry();using(var c=curve.Open()){
   c.BeginFigure(new Point(x,y-r),false,false);double theta=progress*2*Math.PI;
   c.ArcTo(new Point(x+r*Math.Sin(theta),y-r*Math.Cos(theta)),new Size(r,r),0,progress>.5,SweepDirection.Clockwise,true,false);
  }var pen=new Pen(accent,6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};dc.DrawGeometry(null,pen,curve);}
  Glyph(f.finished?"✓":f.Active?f.Remaining:Host.WorkMinutes.ToString("00")+":00",x,y-9,f.finished?40:33,fg,true,TextAlignment.Center);
  Glyph(!f.Active?"准备开始":f.finished?f.Label+"完成":f.Running?f.Label+"中":"已暂停",x,y+25,12,sub,false,TextAlignment.Center);
  double l=w*.493,b=w-l-40;
  Glyph(!f.Active?"留一段时间给自己":f.finished?(f.rest?"准备好继续了吗？":"起来活动一下吧"):f.Running?(f.rest?"让眼睛歇一会儿":"专心做手上的事"):"想好了再继续",l,115+oy,18,fg,true);
  var desc=!f.Active?"计时结束后，灵动岛会提醒你。":f.finished?"本轮"+f.Label+"了 "+f.length/60000+" 分钟。":f.Running?DateTime.Now.AddMilliseconds(f.Left(Resident.Now)).ToString("HH:mm")+" 结束   ·   本轮 "+f.length/60000+" 分钟":"倒计时已暂停，剩余 "+f.Remaining+"。";
  T(desc,l,151+oy,b,12.5,sub);
  bool idle=!f.Active||f.finished;
  TimeButton(idle?(f.finished&&!f.rest?"focusRest":"focusWork"):"focusToggle",idle?(f.finished&&!f.rest?"休息 "+Host.RestMinutes+" 分钟":"专注 "+Host.WorkMinutes+" 分钟"):f.Running?"暂停":"继续",l,192+oy,b*.51,true);
  TimeButton(!f.Active?"focusRest":"focusStop",f.Active?(f.finished?"完成":"取消"):"休息 "+Host.RestMinutes+" 分钟",l+b*.51+10,192+oy,b*.49-10,false);
 }
 void CheckStation(bool state,string label){if(!state)throw new Exception(label);Resident.Log(label+" OK");}
 public void TestStation(){
  var demo=Resident.AppLogo;
  Host.Pref["edge"]="top";Host.Pref["theme"]="mist";Host.Pref["idle"]=0;Host.Pref["hover"]=false;Host.Pref["motion"]=true;
  Host.cover=demo;Host.id="1";Host.song="山间来信";Host.artist="FloatSpace";Host.keys="111";Host.playing=true;
  Host.origin=Resident.Now-80000;Host.duration=224000;
  Open(false);Finish();UpdateLayout();
  var meter=new OutputPeak();meter.Listen(true);
  Resident.Later(840,delegate{
   Resident.Log("render callbacks "+waveFrames+", Windows output meter available "+(meter.Peak>=0));meter.Listen(false);
   CheckStation(waveFrames>5&&waving,"visible playback");
   string path=Resident.testDir;waveTint=fg;
   for(int i=0;i<100;i++){
    DrawWave(.025*i,.025,.26+.25*Math.Sin(.31*i));SavePreview(Path.Combine(path,"wave"+i.ToString("000")+".png"));
   }
   Host.playing=false;Refresh();Finish();UpdateLayout();CheckStation(!waving,"stop on pause");
   Host.playing=true;Host.Pref["motion"]=false;Refresh();Finish();UpdateLayout();CheckStation(!waving,"reduce motion");
   Host.Pref["motion"]=true;Host.Pref["waveMode"]=0;Refresh();Finish();UpdateLayout();CheckStation(!waving,"disable meter");
   Host.Pref["waveMode"]=1;Host.Pref["edge"]="left";Refresh();Finish();UpdateLayout();CheckStation(waving,"side meter");
   Hide();CheckStation(!waving,"hide detaches");Show();
   Host.Pref["edge"]="top";Host.Pref["motion"]=false;Host.Pref["homeTool"]=3;Host.Pref["openPage"]=0;
   Open(true);Finish();SavePreview(Path.Combine(path,"home.png"));CheckKey("nav4home");Click("nav4home");UpdateLayout();
   CheckKey("focusWork");CheckKey("focusRest");SavePreview(Path.Combine(path,"start.png"));Click("focusWork");UpdateLayout();
   var f=Host.focus;CheckStation(f.Running&&f.length==1500000,"start");f.end-=542000;Draw();SavePreview(Path.Combine(path,"running.png"));
   CheckKey("focusToggle");Click("focusToggle");UpdateLayout();long left=f.held;
   CheckStation(!f.Running&&left>950000&&left<960000&&f.Left(Resident.Now+50000)==left,"pause stable");
   Click("focusToggle");UpdateLayout();CheckStation(f.Running&&Math.Abs(f.Left(Resident.Now)-left)<300,"resume");
   Open(false);Finish();SavePreview(Path.Combine(path,"timer.png"));CheckStation(ShowTimer&&!waving,"countdown priority");
   Host.Pref["openPage"]=4;Open(true);Finish();UpdateLayout();CheckKey("focusStop");
   f.end=Resident.Now-10;CheckStation(f.Expire(Resident.Now)&&!f.Expire(Resident.Now),"single reminder");
   Host.Pref["defaultFace"]=2;ResetFace();CheckStation(ShowTimer,"finish overrides eyes");Host.Pref["defaultFace"]=0;ResetFace();
   Draw();SavePreview(Path.Combine(path,"done.png"));CheckKey("focusRest");Click("focusRest");UpdateLayout();
   CheckStation(f.rest&&f.length==300000&&f.Running,"rest");Click("focusStop");CheckStation(!f.Active,"clear");
   Open(false);Finish();Host.Pref["openPage"]=1;var group=new Clip[3];
   for(int i=0;i<group.Length;i++){
    var c=group[i]=new Clip(Host,demo,"画面 "+i,true);c.Opacity=0;c.stash=i==0;Host.Add(c);
    c.SetRect(95+i*145,180+i*40,165);
   }
   var at=group[1].View;Open(true);Finish();SavePreview(Path.Combine(path,"pack.png"));CheckKey("pack");Click("pack");
   CheckStation(Host.packed.Count==2&&group[1].stash&&group[2].stash,"pack visible");
   Open(true);Finish();UpdateLayout();CheckKey("pack");Click("pack");
   CheckStation(Host.packed.Count==0&&group[0].stash&&!group[1].stash&&!group[2].stash&&group[1].View==at,"restore exact batch");
   foreach(var c in group)c.Remove();
   Resident.Log("station complete");Application.Current.Shutdown();
  });
 }
}
