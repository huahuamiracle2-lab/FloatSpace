using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;
using F=System.Windows.Forms;
partial class Island:Surface {
 // Geometry adapted from Wisland's anchored_path and neck_path (MIT).
 // A local along-edge axis keeps all four orientations on the same curve.
 // Fixed app targets, invoked only by a click. Never interpolate config or captions into a command.
 public static bool Quick(string key,bool dry){
  string app=key=="files"?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"):
   key=="notes"?Path.Combine(Environment.SystemDirectory,"notepad.exe"):key=="calc"?Path.Combine(Environment.SystemDirectory,"calc.exe"):key=="sound"?"ms-settings:sound":"";
  if(app=="")return false;if(dry)return true;
  try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(app){UseShellExecute=true});return true;}catch{return false;}
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr SendMessageW(IntPtr h,int msg,IntPtr w,IntPtr l);
 public void RemoteQuick(string k){if(k=="up"||k=="down"||k=="mute")Volume(k);else Quick(k,Host.testing);}
 void Volume(string k){if(!Host.testing){int code=k=="mute"?8:k=="down"?9:10;SendMessageW(H,0x319,H,(IntPtr)(code<<16));}}
 void ControlPanel(double w,double h,double oy){
  string[] names={"文件","记事本","计算器","声音设置"};string[] actions={"files","notes","calc","sound"};int[] symbols={0xE8B7,0xE70B,0xE8EF,0xE9E9};
  for(int i=0;i<4;i++)HomeAction(actions[i],names[i],symbols[i],w*(.17+.22*i),112+oy);
  double y=202+oy;R(w*.5-165,y-28,330,56,28,over);T("系统音量",w*.5-137,y,90,13,fg,true);
  Button("down",w*.5-10,y,40,0xE993,fg);Button("mute",w*.5+55,y,40,0xE74F,fg);Button("up",w*.5+120,y,40,0xE995,fg);
  var power=F.SystemInformation.PowerStatus;double energy=power.BatteryLifePercent;
  bool battery=Host.Yes("showPower")&&energy>=0&&energy<=1&&power.BatteryChargeStatus!=F.BatteryChargeStatus.Unknown&&(power.BatteryChargeStatus&F.BatteryChargeStatus.NoSystemBattery)==0;
  string date=DateTime.Now.ToString("M 月 d 日  dddd    HH:mm",new System.Globalization.CultureInfo("zh-CN"));
  if(battery)date+="     ·     "+(power.PowerLineStatus==F.PowerLineStatus.Online?"已接电  ":"电池  ")+Math.Round(energy*100)+"%";
  T(date,20,261+oy,w-40,12,sub,false,TextAlignment.Center);
 }
 void WarmShelf(){
  if(!liquid||!open||anim||panelInk!=null||!IsVisible)return;
  panelWidth=Math.Max(224,goal.Width-(side?rail:0));panelHeight=goal.Height;
  panelInk=Record(delegate{Panel(panelWidth,panelHeight);});hits.Clear();
 }
 bool eyesOnly;
 void PaintEyes(){if(liquid&&page==0&&panelWidth>0)Eyes(panelWidth*.505,edge=="bottom"?94:137,1);}
 void SetFace(int value){face=value;foldInk=null;token++;suppress=inside;sleeping=false;last=Resident.Now;Refresh();}
 void CheckKey(string k){Rect b;if(!hits.TryGetValue(k,out b)||b.IsEmpty||Hit(new Point(visual.X-Left+b.Left+b.Width/2,visual.Y-Top+b.Top+b.Height/2))!=k)throw new Exception("no hit "+k);}
 public void TestLiquid(){
  if(!Host.testing)return;
  foreach(var edgeName in new[]{"top","bottom","left","right","free"}){
   Host.Pref["edge"]=edgeName;Host.Pref["px"]=.5;Host.Pref["py"]=.5;Host.Pref["theme"]=edgeName=="top"?"ice":edgeName=="bottom"?"rouge":"smoke";
   Open(true);Finish();
   for(int j=0;j<5;j++){ChangePage(j);SavePreview(Path.Combine(Resident.testDir,edgeName+j+".png"));
    foreach(var k in new[]{"nav0","nav1","nav2","nav3","nav4","fold","settings"})CheckKey(k);
    if(j==0)foreach(var k in new[]{"cut","tabCut","pin","board","library","pet","pick6"})CheckKey(k);
    if(j==4){CheckKey("focusWork");CheckKey("focusRest");}
    if(j==1){CheckKey("pack");CheckKey("pick6");CheckKey("more6");CheckKey("keep6");scroll=Host.clips.Count*60-goal.Height+126;Draw();UpdateLayout();CheckKey("pick0");}
    if(j==3){foreach(var k in new[]{"files","notes","calc","sound","up","mute","down"}){CheckKey(k);Click(k);}}
   }
   ChangePage(0);Open(false);Finish();sleeping=true;Host.Pref["thinEdge"]=true;Refresh();Finish();if(Math.Min(visual.Width,visual.Height)!=(attached?4:12))throw new Exception("thin");
   Wake();Finish();for(int j=1;j<=3;j++){SetFace(j%3);Finish();UpdateLayout();}
   Resident.Log(edgeName+" pages, faces, thin edge OK");
  }
  Host.Pref["liquid"]=false;Open(true);Finish();SavePreview(Path.Combine(Resident.testDir,"classic.png"));CheckKey("settings");CheckKey("cut");Resident.Log("liquid OK");
 }
 bool liquid{get{return Host.Yes("liquid");}}
 bool attached{get{return liquid&&edge!="free";}}
 double Pad{get{return attached?0:Host.Num("margin",10);}}
 int page,face;
 public void ResetFace(){face=(int)Win.Limit(Host.Num("defaultFace"),0,2);foldInk=null;}
 Brush pill;static readonly Brush sky=Wash("#70BBF5","#BDD3E5","#F6E9DA"),dusk=Wash("#303F64","#332F52","#58454C"),milk=Wash("#E6EEFA","#F3F5FA","#F7F3F0"),rose=Wash("#211D2B","#261E2A","#492733");
 static Brush Wash(string a,string b,string c){var g=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.65)};g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(a),0));g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(b),.52));g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(c),1));g.Freeze();return g;}
 Rect work;
 Geometry LiquidSkin(double w,double h,double rad){
  var e=drag?candidate:edge;if(e=="free"&&drag)e=edge;if(e=="free"||work.IsEmpty)return Skin(w,h,rad);
  bool vert=SideOf(e);double len=vert?h:w,depth=vert?w:h;
  var screen=drag?area:work;
  double gap=Math.Max(0,e=="left"?visual.X-screen.Left:e=="right"?screen.Right-visual.Right:e=="bottom"?screen.Bottom-visual.Bottom:visual.Y-screen.Top);
  if(gap>=42||(!drag&&gap>1&&!transforming))return Skin(w,h,rad);
  Func<double,double,Point> pt=(u,v)=>e=="top"?new Point(u,v):e=="bottom"?new Point(u,h-v):e=="left"?new Point(v,u):new Point(w-v,u);
  double r=Math.Min(rad,depth*.55),f=Math.Min(13,Math.Min(depth-r,len*.17)),k=.55228475;
  if(gap>.6){
   double t=gap/42,half=len*.5,waist=half+(Math.Min(5,half)-half)*Math.Sqrt(t),b=Math.Min(half-r*.45,waist+10),join=Math.Min(12,depth*.4);
   var bridge=new StreamGeometry();using(var path=bridge.Open()){
    path.BeginFigure(pt(half-waist-f,-gap),true,true);path.LineTo(pt(half+waist+f,-gap),true,false);
    path.BezierTo(pt(half+waist,-gap),pt(half+waist*.62,-gap*.4),pt(half+b,join),true,true);
    path.LineTo(pt(half-b,join),true,false);path.BezierTo(pt(half-waist*.62,-gap*.4),pt(half-waist,-gap),pt(half-waist-f,-gap),true,true);
   }
   var group=new GeometryGroup{FillRule=FillRule.Nonzero};group.Children.Add(new RectangleGeometry(new Rect(0,0,w,h),rad,rad));
   if(e=="bottom"||e=="left")bridge.Transform=vert?new ScaleTransform(1,-1,0,h/2):new ScaleTransform(-1,1,w/2,0);
   group.Children.Add(bridge);return group;
  }
  var skin=new StreamGeometry();using(var p=skin.Open()){
   p.BeginFigure(pt(-f,0),true,true);p.LineTo(pt(len+f,0),true,false);
   p.BezierTo(pt(len+f*(1-k),0),pt(len,f*(1-k)),pt(len,f),true,true);
   p.LineTo(pt(len,depth-r),true,false);p.BezierTo(pt(len,depth-r+r*k),pt(len-r+r*k,depth),pt(len-r,depth),true,true);
   double bend=dent+stretch*Math.Min(22,depth*.19);
   if(Math.Abs(bend)>.01&&len>2*r+8){
    double mid=Win.Limit(len*(dentLive?dentAt:.5),r+2,len-r-2);
    double span=Math.Min(len*.45,dentLive?99:len*.43),a=Math.Max(r,mid-span),b=Math.Min(len-r,mid+span);
    p.LineTo(pt(b,depth),true,false);
    p.BezierTo(pt(Mix(b,mid,.48),depth),pt(Mix(mid,b,.48),depth+bend),pt(mid,depth+bend),true,true);
    p.BezierTo(pt(Mix(mid,a,.48),depth+bend),pt(Mix(a,mid,.48),depth),pt(a,depth),true,true);
   }
   p.LineTo(pt(r,depth),true,false);p.BezierTo(pt(r-r*k,depth),pt(0,depth-r+r*k),pt(0,depth-r),true,true);
   p.LineTo(pt(0,f),true,false);p.BezierTo(pt(0,f*(1-k)),pt(-f*(1-k),0),pt(-f,0),true,true);
  }skin.Freeze();return skin;
 }
 // Keep the docked edge fixed. Only deform the free lip under the finger.
 double dent,dentSpeed,dentAt,dentTime;bool dentLive;
 public void ReactToTask(){if(HasPet&&motion){pet.React(PetFace.Mood.Surprise,1.25);EyeWake();}}
 public void ReceiveClip(){
  if(!motion||!IsVisible||anim||drag||press||open||sleeping)return;
  if(HasPet){pet.React(PetFace.Mood.Happy,.84);EyeWake();}
  if(!liquid)return;
  dentAt=.5;dentSpeed=132;dentTime=petClock.Elapsed.TotalSeconds;
  if(!dentLive){dentLive=true;CompositionTarget.Rendering+=DentFrame;}
 }
 void Squeeze(){
  if(!attached||!motion||anim||drag||sleeping||Host.testing||(down!="head"&&down!="pet"))return;
  dentAt=Win.Limit(side?(start.Y-visual.Y)/visual.Height:(start.X-visual.X)/visual.Width,.16,.84);
  dentSpeed=Math.Max(-60,dentSpeed-57);dentTime=petClock.Elapsed.TotalSeconds;
  if(!dentLive){dentLive=true;CompositionTarget.Rendering+=DentFrame;}
 }
 void ClearSqueeze(){
  if(dentLive)CompositionTarget.Rendering-=DentFrame;dentLive=false;dent=dentSpeed=0;
 }
 void DentFrame(object o,EventArgs e){
  double n=petClock.Elapsed.TotalSeconds,dt=Math.Min(.046,n-dentTime);dentTime=n;
  if(!IsVisible||!motion||drag||!liquid||anim||sleeping){ClearSqueeze();Draw();return;}
  double target=press?(down=="pet"?-5.2:-4.2):0;
  int count=Math.Max(1,(int)Math.Ceiling(dt*180));double part=dt/count;
  for(int j=0;j<count;j++){dentSpeed+=((target-dent)*(press?420:465)-dentSpeed*(press?30:14.7))*part;dent+=dentSpeed*part;}
  if(Math.Abs(dent-target)<.018&&Math.Abs(dentSpeed)<.30){dent=target;dentSpeed=0;if(!press)ClearSqueeze();else if(target!=0)return;}
  if(panelInk!=null&&hot=="pet")eyesOnly=true;Draw();
 }
 static double Response(double progress,double damping,double rate){
  if(progress<=0)return 0;if(progress>=1)return 1;
  double z=Math.Sqrt(1-damping*damping),t=progress*rate;
  return 1-Math.Exp(-damping*t)*(Math.Cos(z*t)+damping/z*Math.Sin(z*t))*(1-Ease((progress-.72)/.28));
 }
 DrawingGroup leaving;int pageDirection;double pageBlend=1;readonly System.Diagnostics.Stopwatch pageClock=new System.Diagnostics.Stopwatch();
 void StopPage(){CompositionTarget.Rendering-=PageFrame;pageBlend=1;leaving=null;pageClock.Stop();}
 void PageFrame(object o,EventArgs e){double t=pageClock.Elapsed.TotalMilliseconds/155;
  if(t>=1||anim||!open||!motion||!IsVisible){StopPage();Draw();return;}
  pageBlend=1-Math.Pow(1-t,3);eyesOnly=panelInk!=null;Draw();
 }
 void ChangePage(int n){StopPage();if(page!=n&&open&&!anim&&motion&&panelInk!=null){leaving=page==0?Record(delegate{dc.DrawDrawing(panelInk);PaintEyes();}):panelInk;pageDirection=n>page?1:-1;pageBlend=0;pageClock.Restart();CompositionTarget.Rendering+=PageFrame;}
  page=n;panelInk=null;scroll=0;hot="";eyesOnly=false;hits.Clear();Draw();
 }
 void HomeAction(string key,string label,int icon,double x,double y,bool on=false){
  hits[key]=new Rect(x-34,y-24,68,60);if(hot==key||on)R(x-31,y-23,62,58,15,on?pill:over);
  if(key=="cut")CutMark(x,y-4,fg);else Icon(icon,x,y-4,19,fg);T(label,x-36,y+19,72,11.5,fg,false,TextAlignment.Center);
 }
 void MediaBlock(double cx,double y,double width){
  double x=cx-width/2;
  if(music){
   R(cx-23,y,46,46,12,pill);Logo(cx,y+23,46);
   T(Host.Yes("trackNames")&&Host.song!=""?Host.song:"系统媒体",x,y+61,width,14,fg,true,TextAlignment.Center);
   T(Host.Yes("trackNames")&&Host.artist!=""?Host.artist:Host.source,x,y+80,width,11.5,sub,false,TextAlignment.Center);
   if(Host.Yes("songProgress")&&Host.origin>=0){long ms=(long)Math.Max(0,Host.playing?(Resident.Now-Host.origin)*Host.speed:Host.origin);
    if(Host.duration>0){ms=Math.Min(ms,Host.duration);R(x,y+95,width,3.5,2,over);R(x,y+95,width*ms/Host.duration,3.5,2,fg);T(Resident.Time(Host.duration/1000),x+width-61,y+111,61,10,sub,false,TextAlignment.Right);}
    T((Host.approx?"约 ":"")+Resident.Time(ms/1000),x,y+111,85,10,sub);
   }
   if(Host.local){Button("open",cx,y+139,36,0xE8A7,fg);return;}
   string[] keys={"prev","toggle","next"};int[] icons={0xE892,Host.playing?0xE769:0xE768,0xE893};
   for(int j=0;j<3;j++){bool ok=Host.keys.Length==3&&Host.keys[j]=='1';double xx=cx+(j-1)*46;if(j==1)R(xx-19,y+120,38,38,19,over);dc.PushOpacity(ok?1:.32);Button(ok?keys[j]:"none"+j,xx,y+139,36,icons[j],fg);dc.Pop();}
  }else{
   T(DateTime.Now.ToString("HH:mm"),x,y+54,width,39,fg,false,TextAlignment.Center);
   T(DateTime.Now.ToString("M 月 d 日  dddd",new System.Globalization.CultureInfo("zh-CN")),x,y+91,width,12.5,sub,false,TextAlignment.Center);
   if(task)T(Host.agent+"   "+Host.clock,x,y+125,width,12,fg,true,TextAlignment.Center);
  }
 }
 void LiquidPanel(double w,double h){
  offset=side&&edge=="left"?rail:0;double y=edge=="bottom"?h-31:30;
  double oy=edge=="bottom"?-43:0;
  string[] labels={"主页","画面","活动","控制","专注"};int[] icons={0xE80F,0xE8B9,0xE9D9,0xE9E9,0xE916};double sx=w/2-176;
  for(int j=0;j<5;j++){string k="nav"+j;double width=page==j?92:56;
   hits[k]=new Rect(sx,y-17,width,34);if(page==j||hot==k)R(sx,y-16,width,32,16,page==j?pill:over);
   Icon(icons[j],sx+(page==j?23:width/2),y,15,page==j?fg:sub);
   if(page==j)T(labels[j],sx+39,y,49,13,fg,true);else if(j==1&&Host.clips.Count>0||j==4&&Host.focus.Active)R(sx+37,y-10,5,5,3,accent);sx+=width+9;
  }
  Button("settings",w-33,y,34,0xE713,fg);Button("fold",32,y,32,edge=="bottom"?0xE70E:0xE70D,sub);
  if(ShowTimer&&Host.focus.finished&&page!=0&&page!=4&&w>545){
   double dx=w-125;hits["focusHome"]=new Rect(dx, y-15,70,30);R(dx,y-15,70,30,15,hot=="focusHome"?pill:over);
   T(Host.focus.Label+"结束",dx,y,70,11.5,accent,true,TextAlignment.Center);
  }
  if(page==0){
   MediaBlock(w*.192,64+oy,w*.30);double mid=w*.505;
   if(!anim)hits["pet"]=new Rect(mid-68,84+oy,136,110);

   if(Host.focus.Active){
    var f=Host.focus;string label=f.finished?f.Label+"结束  ›":f.Status+"   "+f.Remaining+"  ›";
    hits["focusHome"]=new Rect(mid-62,194+oy,124,30);R(mid-62,194+oy,124,30,15,hot=="focusHome"?pill:over);
    T(label,mid-62,209+oy,124,12,fg,true,TextAlignment.Center);
   }else if(task&&music)T(Host.agent+"  "+Host.clock,mid-93,200+oy,186,12,sub,false,TextAlignment.Center);
   double xx=w*.732;HomeAction("cut","新剪取",0,xx,105+oy);HomeAction("tabCut","标签页",0xE8A7,xx+84,105+oy);
   HomeAction("pin",pin?"取消固定":"保持展开",pin?0xE77A:0xE718,xx,184+oy,pin);HomeTool(xx+84,184+oy);
   double row=h-42+oy;int n=Math.Min(Host.clips.Count,Math.Min(6,(int)((w-157)/76)));
   if(n==0){Icon(0xE765,35,row,15,sub);T("Ctrl + Shift + 1   框选屏幕",53,row,w-215,12,sub);}
   for(int j=0;j<n;j++){int i=Host.clips.Count-j-1;var c=Host.clips[i];double left=23+j*76;string key="pick"+i;
    if(hot==key)R(left-4,row-25,72,50,13,pill);Pic(c.Image,new Rect(left,row-21,64,42),9);
    if(!c.stash)R(left+26,row+25,12,2.8,1.4,fg);hits[key]=new Rect(left-3,row-24,70,49);
   }
   hits["library"]=new Rect(w-138,row-18,117,36);if(hot=="library")R(w-138,row-18,117,36,18,over);
   T(Host.clips.Count==0?"全部画面":"全部画面  "+Host.clips.Count,w-136,row,89,12,fg,false,TextAlignment.Right);Icon(0xE76C,w-32,row,12,fg);
  }else if(page==1){
   double top=58+oy,len=h-126;dc.PushClip(new RectangleGeometry(new Rect(0,top,w,len)));
   if(Host.clips.Count==0)T("剪取的画面会出现在这里",0,top+len/2,w,14,sub,false,TextAlignment.Center);
   for(int j=0;j<Host.clips.Count;j++){int i=Host.clips.Count-1-j;double cy=top+29+j*60-scroll;if(cy+28<top||cy-28>top+len)continue;
    var c=Host.clips[i];if(hot=="pick"+i)R(17,cy-27,w-129,54,14,over);Pic(c.Image,new Rect(25,cy-21,65,42),9);
    T(c.Name,105,cy-9,w-224,13.5,fg,true);T((c.stash?"岛内暂存":"桌面悬浮")+" · "+c.State,105,cy+11,w-224,11.5,sub);
    hits["pick"+i]=new Rect(17,cy-27,w-129,54);Button("keep"+i,w-83,cy,36,c.stash?0xE8A7:0xE7B8,fg);Button("more"+i,w-40,cy,36,0xE712,fg);
   }dc.Pop();double full=Host.clips.Count*60;if(full>len)R(w-10,top+scroll*len/full,3,len*len/full,2,sub);
   foreach(var key in hits.Keys.ToArray())if(key.StartsWith("pick")||key.StartsWith("keep")||key.StartsWith("more")){var r=hits[key];r.Intersect(new Rect(0,top,w,len));hits[key]=r;}
   double foot=h-31+oy;bool tile=Host.clips.Count(c=>!c.stash)>1;
   int shown=Host.clips.Count(c=>!c.stash);bool group=shown>0||Host.packed.Count>0;
   string[] actions={"cut","tabCut",tile?"tile":"board","pack"};string[] titles={"新剪取","独立标签页",tile?"平铺画面":"打开画布",shown>0?"全部收起 · "+shown:"取回这组 · "+Host.packed.Count};
   int slots=group?4:3;double step=Math.Min(130,(w-36)/slots);
   for(int i=0;i<slots;i++){string k=actions[i];double x=w*.5+(i-(slots-1)*.5)*step;
    R(x-step/2+6,foot-16,step-12,32,16,hot==k?pill:over);hits[k]=new Rect(x-step/2+6,foot-16,step-12,32);T(titles[i],x-step/2+6,foot,step-12,12,fg,true,TextAlignment.Center);}
  }else if(page==4){FocusPanel(w,oy);}else if(page==3){ControlPanel(w,h,oy);}else{
   MediaBlock(w*.245,84+oy,w*.32);double x=w*.49;
   R(x,85+oy,w-x-35,130,21,over);Icon(0xE756,x+32,118+oy,20,fg);T("Codex",x+54,118+oy,90,15,fg,true);
   T(Host.clock,x+138,118+oy,w-x-193,13,fg,false,TextAlignment.Right);T(task?Host.agent:"暂无进行中的任务",x+22,158+oy,w-x-77,14,fg,true);
   T(Host.Yes("agents")?"本机任务 · "+Host.count+" 项":"已关闭任务检测",x+22,188+oy,w-x-77,12,sub);
  }
  foreach(var key in hits.Keys.ToArray()){var b=hits[key];if(!b.IsEmpty)b.Offset(offset,0);hits[key]=b;}
 }

 public F.Screen Monitor{get{return F.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==Host.Str("device"))??F.Screen.PrimaryScreen;}}
 bool side{get{return SideOf(edge);}}
 string edge{get{return Host.Str("edge","top");}}
 bool music{get{return Host.id!="";}}bool task{get{return Host.agent!="";}}
 int total{get{return (music?1:0)+(task?1:0)+Host.clips.Count;}}
 bool compact{get{return Host.Yes("compact",false);}}
 double rail{get{return compact?38:44;}}
 double rows{get{return (music?(Host.origin>=0&&Host.Yes("songProgress")?90:70):0)+(task?61:0)+Host.clips.Count*66;}}
 double viewport{get{return Math.Max(0,Math.Min(264,Math.Min(Win.Area(Monitor).Height-160,rows)));}}
 double scroll;public bool open,sleeping,target;bool pin,inside,drag,press,suppress;long last=Resident.Now;int token;
 Point start;double stretch;string down="",hot="",session;Clip pull;
 public Rect visual,goal;Rect from;readonly System.Diagnostics.Stopwatch timer=new System.Diagnostics.Stopwatch();double duration,mini,startMini;bool anim;double fade,prior;bool first=true;
 public List<double> frames=new List<double>();double previous=-1;
 readonly Dictionary<string,Rect> hits=new Dictionary<string,Rect>();
 readonly Backdrop glass=new Backdrop();
 public Island(Resident host):base(host){ResetFace();InitPet();ForceCursor=true;IsVisibleChanged+=delegate{if(!IsVisible){ClearSqueeze();StopWave();StopPet();StopPage();inside=false;press=drag=suppress=false;pull=null;transforming=false;wideInk=tallInk=null;EndFollow();if(IsMouseCaptured)ReleaseMouseCapture();ClearHover();glass.Close();}else Draw();};Title="FloatSpace · 灵动岛";Closing+=(s,e)=>{if(!Host.exiting){e.Cancel=true;Open(false);}};
  MouseEnter+=delegate{EnterIsland(Mouse.GetPosition(this));};
  MouseLeave+=delegate{inside=false;suppress=false;ClearHover();Draw();last=Resident.Now;int t=++token;if(open&&!pin)Resident.Later(90,delegate{if(t==token&&!inside&&!press&&!pin&&open)Open(false);});};
  MouseRightButtonUp+=delegate{Host.Action("settings");};
  MouseWheel+=(s,e)=>{IslandWheel(e.GetPosition(this),e.Delta);e.Handled=true;};
  MouseLeftButtonUp+=delegate{ReleaseHere();};
  MouseLeftButtonDown+=(s,e)=>{AbortFollow();Hover(e.GetPosition(this));start=Win.Mouse;down=Hit(e.GetPosition(this));session=Host.id;press=true;pressBegan=petClock.Elapsed.TotalSeconds;Squeeze();EyeWake();CaptureMouse();Follow(start,DragStep,DragEnd,CancelMove);};
  MouseMove+=(s,e)=>{if(!press){var p=e.GetPosition(this);Hover(p);EyeWake();}};
 }
 // The island is a single custom-drawn surface. Use the same geometry for
 // cursor feedback and clicks, including scrolled rows and the side rail.
 void Hover(Point p){
  if(press||drag)return;
  string key=Hit(p);
  bool enabled=key!="head"&&key!="none";
  Cursor wanted=enabled?Cursors.Hand:null;
  if(Cursor!=wanted)Cursor=wanted;
  string next=enabled?key:"";
  if(hot!=next){hot=next;eyesOnly=false;if(open&&!anim&&liquid)panelInk=null;Draw();}
 }
 void ClearHover(){eyesOnly=false;hot="";if(!press&&!drag)Cursor=null;}
 bool hoverPending;
 void SyncHover(){
  if(hoverPending||!inside||anim||drag||Host.testing)return;
  // Hit regions are rebuilt by Paint, after the last MouseMove. Requery
  // once outside OnRender when a stationary pointer gets a new target.
  hoverPending=true;
  Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate{
   hoverPending=false;
   if(inside&&IsVisible&&!anim&&!drag)Hover(Mouse.GetPosition(this));
  }));
 }
 public void CheckRelease(){
  if(!Host.testing)return;
  Host.Pref["edge"]="free";Host.Pref["px"]=.5;Host.Pref["py"]=.42;Open(false);Finish();
  for(int i=0;i<2;i++){
   start=new Point(visual.X+visual.Width/2,visual.Y+visual.Height/2);press=true;down="head";Follow(start,DragStep,DragEnd,CancelMove);
   var to=start+new Vector(45,65);TestSample(true,to);if(i==0)TestSample(false,to+new Vector(180,200));else AbortFollow();
   var end=visual;TestSample(true,to+new Vector(-200,90));if(press||drag||Following||visual!=end||i==0&&Math.Abs(visual.Top+visual.Height/2-to.Y)>1.5)throw new Exception("island retained pointer");
  }
  Resident.Log("island fallback / cancel OK");
  Host.Pref["snap"]=0;Open(false);Finish();start=new Point(visual.X+visual.Width*.27,visual.Y+7);var hold=visual;
  down="head";press=true;Cursor=null;Follow(start,DragStep,DragEnd,CancelMove);
  double error=0;for(int j=1;j<=12;j++){
   var delta=new Vector(10*j,3*j);TestSample(true,start+delta);Hover(new Point(5,5));
   error=Math.Max(error,(visual.TopLeft-hold.TopLeft-delta).Length);if(Cursor!=null)throw new Exception("body cursor");
  }
  TestSample(false,start+new Vector(400,300));if(error>1||Math.Abs(visual.Top-hold.Top-36)>1)throw new Exception("grip drift "+error);
  Resident.Log("fixed arrow, grip error "+error);
 }
 public void CheckDock(){
  if(!Host.testing)return;var a=Win.Area(Monitor);var y=a.Top+a.Height*.48;
  foreach(var dir in new[]{"left","right"}){
   Host.Pref["edge"]="free";Host.Pref["px"]=.5;Host.Pref["py"]=.48;Open(false);Finish();UpdateLayout();
   start=new Point(visual.X+normalWidth*.76,y);drag=press=true;BeginMove();
   Point p=new Point(dir=="left"?a.Left+normalWidth*.76+12:a.Right-normalWidth*.24-12,y);
   MoveTo(p,15);MoveTo(p,92);var mid=visual;if(candidate!=dir||shape<.25||shape>.8)throw new Exception("missing morph "+dir);
   SavePreview(Path.Combine(Resident.testDir,dir+"-mid.png"));MoveTo(p,200);UpdateLayout();
   if(shape!=1||visual.Height<=visual.Width||!a.Contains(visual))throw new Exception("rail "+dir);
   SavePreview(Path.Combine(Resident.testDir,dir+"-rail.png"));
   var frame=Win.Frame(H).Dip;Resident.Log(dir+" cursor inset="+Math.Round(Math.Min(p.X-a.Left,a.Right-p.X))+" mid="+Math.Round(mid.Width)+"x"+Math.Round(mid.Height)+" rail="+visual.Width+"x"+visual.Height+" error="+Math.Abs(frame.Left-Left));
   if(Math.Abs(frame.Left-Left)>2||Math.Abs(frame.Top-Top)>2)throw new Exception("host location");
   drag=press=false;Dock(p);Finish();if(edge!=dir||!side)throw new Exception("dock");
   start=new Point(visual.X+rail/2,y);drag=press=true;BeginMove();var away=new Point(a.Left+a.Width*.5,y);MoveTo(away,10);MoveTo(away,190);
   if(candidate!="free"||shape!=0||visual.Height>visual.Width)throw new Exception("release");
   drag=press=false;Dock(away);Finish();if(edge!="free"||Math.Abs(visual.X+visual.Width/2-away.X)>1)throw new Exception("position");
  }
  Host.Pref["snap"]=0;start=new Point(visual.X+normalWidth/2,y);drag=press=true;BeginMove();MoveTo(new Point(a.Left+5,y),200);if(candidate!="free"||!a.Contains(visual))throw new Exception("snap disabled");drag=press=false;Resident.Log("drag OK");
 }
 public void CheckPointers(){
  if(!Host.testing)return;
  foreach(var k in new[]{"cut","tabCut","board","settings","toggle","prev","next"}){
   var key=Host.keys=="010"&&k=="prev"?"none0":Host.keys=="010"&&k=="next"?"none2":k;
   var b=hits[key];var p=new Point(visual.Left-Left+b.X+b.Width/2,visual.Top-Top+b.Y+b.Height/2);
   Hover(p);bool disabled=key.StartsWith("none");
   if(Hit(p)!=(disabled?"none":key)||Cursor!=(disabled?null:Cursors.Hand))throw new Exception("cursor "+k);
   if(!disabled){press=true;Hover(new Point(-10,-10));ClearHover();if(Cursor!=Cursors.Hand)throw new Exception("hand changed");press=false;}
  }
  Hover(new Point(visual.Left-Left+6,visual.Top-Top+40));if(Cursor!=null)throw new Exception("cursor left");ClearHover();
 }
 double normalWidth{get{if(Host.hint!="")return compact?164:186;if(ShowTimer)return compact?156:174;if(liquid&&face==1)return 126;if(liquid&&face==2)return 96;if(liquid&&music&&Host.playing)return compact?244:294;return total==0?(compact?130:150):music&&task?(compact?186:212):(compact?168:186);}}
 double normalHeight{get{return compact?33:38;}}double tallHeight{get{return compact?142:158;}}
 string candidate="free";double grabX,grabY,shape,shape0,shapeEnd,dragFade,dragMini,shapeAt,sourceW,sourceH;
 bool transforming;Rect dragRect,area;F.Screen monitor;Point center;DrawingGroup wideInk,tallInk;
 readonly System.Diagnostics.Stopwatch dragWatch=new System.Diagnostics.Stopwatch();
 static bool SideOf(string e){return e=="left"||e=="right";}
 static double Mix(double a,double b,double u){return a+(b-a)*u;}
 bool motion{get{return Host.Yes("motion")&&SystemParameters.ClientAreaAnimation;}}
 void BeginMove(){
  token++;pin=false;suppress=true;ClearHover();hits.Clear();Stop();stretch=0;candidate=edge;
  shape=shape0=shapeEnd=side?1:0;shapeAt=0;transforming=true;wideInk=tallInk=null;
  dragRect=visual;dragFade=fade;dragMini=mini;open=sleeping=false;
  // Grab relative to the visible header, not the centre of an expanded list.
  sourceW=side?rail:normalWidth;sourceH=side?tallHeight:normalHeight;
  grabX=Win.Limit((start.X-dragRect.X-(side&&edge=="right"?dragRect.Width-rail:0))/(side?rail:dragRect.Width),0,1);
  grabY=Win.Limit((start.Y-dragRect.Y-(edge=="bottom"?Math.Max(0,dragRect.Height-72):0))/(side?dragRect.Height:Math.Min(72,dragRect.Height)),0,1);
  // Preserve both coordinates of the original grip. Only centre the
  // perpendicular axis as the pill changes orientation.
  if(side&&dragRect.Width>rail+2)grabX=.5;
  if(!side&&dragRect.Height>normalHeight+2)grabY=.5;
  dragWatch.Restart();monitor=Win.At(start);area=Win.Area(monitor);
  // The layered HWND keeps one size while moving. Only its origin changes.
  if(Width<436)Width=436;if(Height<432)Height=432;
 }
 string ChooseEdge(Point p,double g,double snap){
  if(snap<=0)return "free";
  double x=p.X-grabX*sourceW,y=p.Y-grabY*sourceH;
  double l=x-area.Left-g,r=area.Right-x-sourceW-g,t=y-area.Top-g,b=area.Bottom-y-sourceH-g;
  // Prioritise a deliberate push against a side, even when the grab started at the top.
  double old=candidate=="left"?l:candidate=="right"?r:candidate=="top"?t:candidate=="bottom"?b:double.MaxValue;
  double nearest=Math.Min(Math.Min(l,r),Math.Min(t,b));
  if(old<=snap+10&&old<=nearest+9)return candidate;
  if(nearest>snap)return "free";
  return nearest==l?"left":nearest==r?"right":nearest==t?"top":"bottom";
 }
 void MoveTo(Point p,double ms){
  if(!area.Contains(p)){monitor=Win.At(p);area=Win.Area(monitor);if(!area.Contains(p)){p.X=Win.Limit(p.X,area.Left,area.Right);p.Y=Win.Limit(p.Y,area.Top,area.Bottom);}}
  double g=liquid?0:Host.Num("margin",10),snap=Host.Num("snap",24);string next=ChooseEdge(p,g,snap);
  bool edgeChanged=next!=candidate;if(edgeChanged){candidate=next;tallInk=null;double end=SideOf(next)?1:0;if(end!=shapeEnd){shape0=shape;shapeEnd=end;shapeAt=ms;}}
  double u=motion?Ease(ms/150):1;shape=Mix(shape0,shapeEnd,motion?Ease((ms-shapeAt)/155):1);
  // Gather the pill around the icon, then stretch along the new axis.
  double cross=4*shape*(1-shape);cross*=cross;
  double w=Mix(dragRect.Width,Mix(normalWidth,rail,shape)*(1-.37*cross),u),h=Mix(dragRect.Height,Mix(normalHeight,tallHeight,shape)*(1-.28*cross),u);
  double x=p.X-Mix(grabX,side?grabX:.5,shape)*w,y=p.Y-Mix(side?.5:grabY,grabY,shape)*h;
  x=Mix(dragRect.X+p.X-start.X,x,u);y=Mix(dragRect.Y+p.Y-start.Y,y,u);
  // Only the shape eases. The grab point stays under the pointer away from the edge.
  double attach=SideOf(candidate)?shape*shape:0;
  if(candidate=="left")x=Mix(x,area.Left+g,attach);if(candidate=="right")x=Mix(x,area.Right-w-g,attach);
  // Vertical snap is settled on release so the header never trails a horizontal drag.
  center=new Point(p.X+(.5-grabX)*(SideOf(candidate)?rail:normalWidth),
   p.Y+(.5-grabY)*(SideOf(candidate)?tallHeight:normalHeight));
  if(SideOf(candidate)!=side){if(side)center.Y=p.Y;else center.X=p.X;}
  var rect=Win.Bound(new Rect(x,y,w,h),area,Math.Min(4,g));
  fade=dragFade*(1-Ease(u/.55));mini=dragMini*(1-u);
  if(!edgeChanged&&rect==visual&&u==1&&shape==shapeEnd&&ms>170&&Math.Abs(Left+(Width-w)*.5-rect.X)<1&&Math.Abs(Top+(Height-h)*.5-rect.Y)<1)return;
  bool neck=liquid&&(edgeChanged||candidate!="free"||edge!="free"&&(Math.Min(Math.Min(rect.Left-area.Left,area.Right-rect.Right),Math.Min(rect.Top-area.Top,area.Bottom-rect.Bottom))<44||Math.Min(Math.Min(visual.Left-area.Left,area.Right-visual.Right),Math.Min(visual.Top-area.Top,area.Bottom-visual.Bottom))<44));
  bool changed=neck||rect.Size!=visual.Size||u<1||shape!=shapeEnd||fade>0||mini>0||ms<175;
  visual=goal=rect;var l=Win.Px(rect.X-(Width-w)*.5);var t=Win.Px(rect.Y-(Height-h)*.5);
  if(l!=Win.Px(Left)||t!=Win.Px(Top))Win.SetWindowPos(H,IntPtr.Zero,l,t,0,0,0x215);
  if(changed)Draw();
 }
 void DragStep(Point p){if(!press)return;
  if(!drag&&(p-start).Length>4){if(down.StartsWith("pick")){pull=Pick(down);if(pull==null)return;}else if(down!="head")return;
   drag=true;if(pull==null)BeginMove();else Stop();}
  if(drag){if(pull==null)MoveTo(p,dragWatch.Elapsed.TotalMilliseconds);else if(Host.clips.Contains(pull))pull.PullTo(p);else AbortFollow();}
 }
 void CancelMove(){
  bool moving=drag&&pull==null;press=drag=false;dragWatch.Stop();Cursor=null;down="";token++;
  if(pull!=null){var pending=pull;pull=null;pending.CancelPull();}
  if(moving){transforming=false;wideInk=tallInk=null;goal=Rect.Empty;Open(false);}else Draw();
 }
 public Point ClipOrigin(Clip c){Rect slot;
  if(open&&!anim&&hits.TryGetValue("pick"+Host.clips.IndexOf(c),out slot)&&!slot.IsEmpty)
   return new Point(visual.Left+slot.Left+37,visual.Top+slot.Top+slot.Height/2);
  var b=goal.IsEmpty?visual:goal;return new Point(b.Left+b.Width/2,b.Top+b.Height/2);
 }
 public void FoldForClip(){suppress=inside;Open(false);}
 void DragEnd(Point pos){if(!press)return;DragStep(pos);if(!press)return;EndFollow();var k=Hit(new Point(pos.X-Left,pos.Y-Top));press=false;ReleaseMouseCapture();if(drag||!inside)Cursor=null;else Hover(new Point(pos.X-Left,pos.Y-Top));
   if(drag){drag=false;if(pull!=null){var c=pull;pull=null;if(Host.clips.Contains(c))c.Restore(pos);FoldForClip();}else Dock(pos);return;}
   if(down==k)Click(k);
 }
 void Dock(Point pos){
  dragWatch.Stop();shape0=shape;shapeEnd=SideOf(candidate)?1:0;double s=Host.Num("snap",24);
  double x=center.X-area.Left,y=center.Y-area.Top;
  Host.Pref["edge"]=candidate;Host.Pref["px"]=Math.Abs(x-area.Width/2)<s?.5:Win.Limit(x/area.Width,0,1);
  Host.Pref["py"]=Math.Abs(y-area.Height/2)<s?.5:Win.Limit(y/area.Height,0,1);Host.Pref["device"]=monitor.DeviceName;
  suppress=visual.Contains(pos);goal=Rect.Empty;Open(false);
  // Saving preferences should never block the release frame.
  Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{if(!Host.exiting&&!Host.testing){Host.Save();Host.Send("prefs");}}));
 }
 void MorphContent(double w,double h){
  if(wideInk==null)wideInk=Record(delegate{Fold(normalWidth,normalHeight,false);});
  if(tallInk==null)tallInk=Record(delegate{Fold(rail,tallHeight,true);});
  double a=1-Ease((shape-.06)/.39),b=Ease((shape-.55)/.39);
  if(a>0)Stamp(wideInk,w,h,normalWidth,normalHeight,a);
  if(b>0)Stamp(tallInk,w,h,rail,tallHeight,b);
  if(a+b<1){dc.PushOpacity(1-a-b);Logo(w/2,h/2,22);dc.Pop();}
 }
 void Stamp(DrawingGroup inkLayer,double w,double h,double cw,double ch,double alpha){double k=Math.Min(1,Math.Min(w/cw,h/ch));
  dc.PushOpacity(alpha);dc.PushTransform(new MatrixTransform(k,0,0,k,(w-cw*k)/2,(h-ch*k)/2));dc.DrawDrawing(inkLayer);dc.Pop();dc.Pop();}
 protected override IntPtr Method(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){if(msg==786){handled=true;Host.Hot(w.ToInt32());return IntPtr.Zero;}return base.Method(h,msg,w,l,ref handled);}
 string Hit(Point p){p.X-=visual.X-Left;p.Y-=visual.Y-Top;foreach(var kv in hits)if(kv.Value.Contains(p))return kv.Key.StartsWith("none")?"none":kv.Key;return "head";}
 Clip Pick(string k){int i;if(!int.TryParse(k.Substring(4),out i)||i>=Host.clips.Count||i<0)return null;return Host.clips[i];}
 public void Click(string k){last=Resident.Now;
  if(k=="nav4"||k=="nav4home"||k=="focusHome"){ChangePage(4);return;}
  if(k.StartsWith("focus")){Host.FocusAction(k);return;}
  if(k=="nav3"){ChangePage(3);return;}if(k=="up"||k=="down"||k=="mute"){Volume(k);return;}if(k=="files"||k=="notes"||k=="calc"||k=="sound"){if(!Quick(k,Host.testing))Host.Notify("无法打开应用");else if(!pin&&!Host.testing)Open(false);return;}
  if(k=="pin"){pin=!pin;eyesOnly=false;panelInk=null;Draw();return;}if(k=="nav0"||k=="nav1"||k=="nav2"||k=="library"){ChangePage(k=="nav0"?0:k=="nav2"?2:1);return;}if(k=="pet"){PetClick();return;}
  if(k=="head"){if(!open||!pin)Open(true,true);else{suppress=true;Open(false);}return;}
  if(k=="fold"){suppress=true;Open(false);return;}
  if(k=="prev"||k=="next"||k=="toggle"||k=="open"){Host.Media(k,session);return;}
  if(k=="pack"){Host.GroupAction();return;}
  if(k=="tile"){Host.Tile();Open(false);return;}
  if(k.StartsWith("pick")||k.StartsWith("more")||k.StartsWith("keep")){var c=Pick(k);if(c==null)return;if(k.StartsWith("more")){c.Menu();return;}if(k.StartsWith("keep")&&!c.stash)c.Stash();else c.Restore(null);FoldForClip();return;}
  if(k!="none")Host.Action(k);
 }
 bool OnMedia(Point point){
  double x=point.X+Left-visual.X-offset,y=point.Y+Top-visual.Y+(edge=="bottom"?43:0);
  return x>8&&x<panelWidth*(page==0?.35:.42)&&y>62&&y<=(page==0?226:249);
 }
 public void Open(bool value,bool sticky=false){StopPage();
  if(value&&!open&&liquid){int n=(int)Host.Num("openPage",-1);if(n>=0&&n<=4&&page!=n){page=n;panelInk=null;scroll=0;}}eyesOnly=false;token++;if(value&&transforming){transforming=false;wideInk=tallInk=null;}pin=value&&(sticky||open&&pin);open=value;sleeping=false;last=Resident.Now;Refresh();}
 public void Wake(){last=Resident.Now;if(sleeping){sleeping=false;Refresh();}}
 public void Tick(){double idle=Host.Num("idle",5);if(!pin&&!press&&!inside&&!target&&!sleeping&&idle>0&&Resident.Now-last>=idle*1000&&!(Host.Yes("keepSong")&&Host.playing)&&!(ShowTimer&&(Host.focus.finished||Host.Yes("keepFocus")&&Host.focus.Running))){pin=open=false;sleeping=true;Refresh();}else if(!sleeping&&(task||open&&music||liquid&&(!music||face==1||Host.focus.Active))){
   if(!open&&!side&&Math.Abs(goal.Width-normalWidth)>.1)Refresh();else Draw();
  }}
 public void Refresh(){if(drag)return;var a=Win.Area(Monitor);work=a;double g=Pad,h=normalHeight,w=normalWidth;
  if(side){h=compact?142:158;w=rail;}foldWidth=w;foldHeight=h;if(open&&liquid){w=Math.Min(a.Width-36,608+(side?rail:0));h=Math.Min(306,a.Height-14);}else if(open){w=Math.Max(1,Math.Min(a.Width-16,side?360+rail:384));h=(side?98:134)+viewport;if(side)h=Math.Max(h,158);}else if(sleeping){double slim=attached&&Host.Yes("thinEdge",false)?4:12;w=side?slim:58;h=side?58:slim;}
  double x=edge=="left"?g:edge=="right"?a.Width-w-g:a.Width*Host.Num("px",.5)-w/2,y=edge=="top"?g:edge=="bottom"?a.Height-h-g:a.Height*Host.Num("py")-(open&&!side?36:h/2);
  if(attached){if(side)y=Win.Limit(y,16,a.Height-h-16);else x=Win.Limit(x,16,a.Width-w-16);}Rect dest=Win.Bound(new Rect(a.X+x,a.Y+y,w,h),a,g);scroll=Win.Limit(scroll,0,liquid?Math.Max(0,Host.clips.Count*60-h+126):rows-viewport);
  if(!first&&goal==dest){eyesOnly=false;if(anim&&!Host.Yes("motion"))Finish();else Draw();return;}from=visual;goal=dest;prior=fade;startMini=mini;foldInk=null;if(open&&!anim)panelInk=null;
  double distance=Math.Max(Math.Abs(from.Width-goal.Width),Math.Abs(from.Height-goal.Height));duration=(transforming?236.0:open?305.0:sleeping?255.0:262.0)*(.64+.36*Math.Min(1,distance/140));timer.Reset();
  if(!first&&transforming&&from==goal&&Math.Abs(shape0-shapeEnd)<.001&&fade==0&&mini==0){Finish();return;}
  if(first||!IsVisible||!Host.Yes("motion")||!SystemParameters.ClientAreaAnimation){first=false;Finish();return;}
  var box=Rect.Union(from,goal);if(box.Width>760||box.Height>760){Finish();return;}EnsureSurface(box);
  if(open&&liquid&&fg!=null&&!anim)WarmShelf();timer.Restart();ClearHover();hits.Clear();if(!anim){previous=-1;anim=true;CompositionTarget.Rendering+=Animate;}
 }
 DrawingGroup panelInk,foldInk;double panelWidth,panelHeight,foldWidth,foldHeight;
 // Keep the backing surface stable across repeated folds. Fully transparent pixels
 // in a layered window do not intercept mouse input. Dragging still moves the HWND.
 void EnsureSurface(Rect b){
  if(Width>=(liquid?700:436)&&Height>=432&&Left<=b.Left-16&&Top<=b.Top-10&&Left+Width>=b.Right+16&&Top+Height>=b.Bottom+11)return;
  Fit(b);
 }
 void Fit(Rect b){
  // Keep room for the expanded shelf even before the first hover.
  double w=Math.Max(liquid?700:436,Math.Ceiling(b.Width)+36),h=Math.Max(432,Math.Ceiling(b.Height)+30);
  double left=Math.Floor(b.X-(edge=="left"?20:edge=="right"?w-b.Width-20:(w-b.Width)/2));
  double top=Math.Floor(b.Y-(edge=="bottom"?h-b.Height-16:side?(h-b.Height)/2:12));
  if(H!=IntPtr.Zero&&Win.Px(Width)==Win.Px(w)&&Win.Px(Height)==Win.Px(h))Win.SetWindowPos(H,IntPtr.Zero,Win.Px(left),Win.Px(top),0,0,0x215);
  else Place(new Rect(left,top,w,h));
 }
 void Stop(){if(anim){CompositionTarget.Rendering-=Animate;anim=false;}}
 public void Finish(){Stop();transforming=false;wideInk=tallInk=null;stretch=0;visual=goal;fade=open?1:0;mini=sleeping?1:0;if(!open){ClearHover();hits.Clear();scroll=0;panelInk=null;}foldInk=null;EnsureSurface(visual);Draw();}
 public bool Settled(bool expanded){return !anim&&open==expanded&&visual==goal&&fade==(expanded?1:0)&&mini==(sleeping?1:0)&&(expanded?hits.ContainsKey("settings"):panelInk==null&&hits.Count==0);}
 static double Ease(double x){x=Win.Limit(x,0,1);return x*x*(3-2*x);}
 void Animate(object o,EventArgs e){
  double n=((RenderingEventArgs)e).RenderingTime.TotalMilliseconds;
  if(n==previous)return;
  if(Host.testing&&previous>=0&&n>previous&&n-previous<310)frames.Add(n-previous);previous=n;
  double t=timer.Elapsed.TotalMilliseconds/duration;
  if(t>=1){Finish();previous=-1;return;}
  // Start at the attached edge. The leading end stretches first, followed by
  // the shoulders. A single, damped rebound keeps the trailing end anchored.
  // Classic retains its original timing. The liquid face has a short overshoot.
  double speed=open?7.2:6.6;
  double u=(1-(1+speed*t)*Math.Exp(-speed*t))/(1-(1+speed)*Math.Exp(-speed));
  bool bounce=liquid&&!transforming;
  if(bounce)u=Response(t,sleeping?.91:open?.706:.805,open?7.65:8.55);
  double pop=Math.Sin(Math.PI*t)*Math.Sin(Math.PI*t);
  double tug=Math.Sin(Math.PI*t*2)*pop*(1-t);
  double dx=goal.Width-from.Width,dy=goal.Height-from.Height;
  bool horizontal=side;double ax=horizontal?.105:-.060,ay=horizontal?-.060:.105;
  double max=bounce?(open?1.05:sleeping?1.003:1.016):1;
  if(bounce){ax*=.64;ay*=.64;}
  double ux=Win.Limit(u+ax*tug,0,max),uy=Win.Limit(u+ay*tug,0,max);
  double w=Mix(from.Width,goal.Width,ux),h=Mix(from.Height,goal.Height,uy);
  double rebound=!bounce&&motion&&t>.58?Math.Pow(Math.Sin(Math.PI*(t-.58)/.42),2):0;
  double boost=Math.Min(1,Math.Max(Math.Abs(dx),Math.Abs(dy))/110);
  double dw=(horizontal?5:3)*rebound*boost,dh=(horizontal?3:5)*rebound*boost;
  if(transforming){shape=Mix(shape0,shapeEnd,u);double gather=pop*Math.Abs(shapeEnd-shape0);w*=1-.33*gather;h*=1-.25*gather;dw+=pop*2.8;dh+=pop*1.8;}
  double x=Mix(from.X,goal.X,ux)-(edge=="left"?0:edge=="right"?dw:dw/2);
  double y=Mix(from.Y,goal.Y,uy)-(edge=="top"?0:edge=="bottom"?dh:dh/2);
  visual=new Rect(x,y,Math.Max(2,w+dw),Math.Max(2,h+dh));
  if(bounce)visual=Win.Bound(visual,work,0);
  stretch=(open?1:-1)*tug*boost;
  fade=open?prior+(1-prior)*Ease((u-.29)/.65):prior*(1-Ease(u/.58));
  mini=sleeping?startMini+(1-startMini)*Ease((u-.12)/.78):startMini*(1-Ease(u/.52));Draw();

 }
 // Record vector drawings, so shrinking never reflows labels or thumbnails.
 DrawingGroup Record(Action draw){var saved=dc;var g=new DrawingGroup();try{using(var layer=g.Open()){dc=layer;draw();}}finally{dc=saved;}return g;}
 void DrawLayers(double w,double h){
  if(mini>0){dc.PushOpacity(mini);R((w-(side?3:32))/2,(h-(side?32:3))/2,side?3:32,side?32:3,2,task||music?accent:sub);dc.Pop();}
  if(mini>=1)return;
  double alpha=(side?1:1-Ease((fade-.05)/.82))*(1-mini);
  if(alpha>0){dc.PushOpacity(alpha);
   if(transforming)MorphContent(w,h);else if(side){double ch=Math.Max(1,Math.Min(foldHeight,h));double shift=(h-ch)/2;
    if(fade>0){dc.PushOpacity(fade);R(edge=="left"?0:w-rail,0,rail,h,0,over);dc.Pop();}
    if(foldInk==null||!anim)foldInk=Record(delegate{Fold(rail,foldHeight);});
    double scale=ch/foldHeight;dc.PushTransform(new MatrixTransform(scale,0,0,scale,(edge=="left"?0:w-rail)+rail*(1-scale)/2,shift));dc.DrawDrawing(foldInk);dc.Pop();
   }
   else if(anim){
    if(foldInk==null)foldInk=Record(delegate{Fold(foldWidth,foldHeight);});
    double k=Math.Min(1,Math.Min(w/foldWidth,h/foldHeight))*(1-.055*fade);
    dc.PushTransform(new MatrixTransform(k,0,0,k,(w-k*foldWidth)/2,(h-k*foldHeight)/2));dc.DrawDrawing(foldInk);dc.Pop();
   }else Fold(w,h);
   dc.Pop();
  }
  if(fade<=0)return;
  if(open&&((!anim&&!eyesOnly)||panelInk==null)){
   // Always lay out at the fully expanded size, including a wake from the 12px handle.
   panelWidth=Math.Max(224,goal.Width-(side?rail:0));panelHeight=goal.Height;
   panelInk=Record(delegate{Panel(panelWidth,panelHeight);});
  }
  eyesOnly=false;if(panelInk==null)return;
  double available=w-(side?rail:0),k1=.93+.07*fade;if(liquid&&open&&anim)k1+=.46*Win.Limit(Math.Min(available/panelWidth,h/panelHeight)-1,0,.05);
  if(side)dc.PushClip(new RectangleGeometry(new Rect(edge=="left"?rail:0,0,Math.Max(0,available),h)));
  double dx=(side&&edge=="left"?rail:0)+(available-panelWidth*k1)/2;
  double dy=edge=="bottom"?h-panelHeight*k1:side?(h-panelHeight*k1)/2:0;
  dc.PushOpacity(fade);dc.PushTransform(new MatrixTransform(k1,0,0,k1,dx,dy));if(leaving!=null){dc.PushOpacity(1-pageBlend);dc.PushTransform(new TranslateTransform(-pageBlend*pageDirection*9,0));dc.DrawDrawing(leaving);dc.Pop();dc.Pop();dc.PushOpacity(pageBlend);dc.PushTransform(new TranslateTransform((1-pageBlend)*pageDirection*9,0));}
  dc.DrawDrawing(panelInk);PaintEyes();if(leaving!=null){dc.Pop();dc.Pop();}dc.Pop();dc.Pop();if(side)dc.Pop();
  if(anim)hits.Clear();
 }
 Brush fg,sub,accent,over,bg;string title;
 void Button(string k,double x,double y,double d,int icon,Brush col,bool filled=false){hits[k]=new Rect(x-d/2,y-d/2,d,d);if(filled||hot==k)R(x-d/2,y-d/2,d,d,d/2,filled?fg:over);Icon(icon,x,y,16,col);}
 void CutMark(double x,double y,Brush b){for(int a=-1;a<=1;a+=2)for(int d=-1;d<=1;d+=2){R(x+(a<0?-7:2),y+(d<0?-7:5.5),5,1.5,.75,b);R(x+(a<0?-7:5.5),y+(d<0?-7:2),1.5,5,.75,b);}R(x-3,y-.65,6,1.3,.6,b);R(x-.65,y-3,1.3,6,.6,b);}
 void Logo(double x,double y,double size){
  var bounds=new Rect(x-size/2,y-size/2,size,size);
  if(!target&&!music&&!task)dc.DrawImage(Resident.AppLogo,bounds);
  else if(music&&Host.cover!=null&&Host.Yes("trackNames")&&Host.Yes("songArt")&&!target)Pic(Host.cover,bounds,size*.25);
  else Icon(target?0xE896:music?0xE8D6:0xE756,x,y,size*.88,accent);
 }
 // A shallow, rounded waist during pull and release. It vanishes at rest.
 Geometry Skin(double w,double h,double r){
  if(Math.Abs(stretch)<.001||Math.Min(w,h)<25)return new RectangleGeometry(new Rect(0,0,w,h),r,r);
  double m=Math.Min(1,Math.Min(w,h)/90),waist=stretch*9*m;
  double a=side?waist:0,b=side?0:waist;
  double k=r*.55228475;
  var shapePath=new StreamGeometry();using(var c=shapePath.Open()){
   c.BeginFigure(new Point(r,0),true,true);
   c.BezierTo(new Point(r+(w-2*r)*.35,a),new Point(w-r-(w-2*r)*.35,a),new Point(w-r,0),true,true);
   c.BezierTo(new Point(w-r+k,0),new Point(w,r-k),new Point(w,r),true,true);
   c.BezierTo(new Point(w-b,r+(h-2*r)*.35),new Point(w-b,h-r-(h-2*r)*.35),new Point(w,h-r),true,true);
   c.BezierTo(new Point(w,h-r+k),new Point(w-r+k,h),new Point(w-r,h),true,true);
   c.BezierTo(new Point(w-r-(w-2*r)*.35,h-a),new Point(r+(w-2*r)*.35,h-a),new Point(r,h),true,true);
   c.BezierTo(new Point(r-k,h),new Point(0,h-r+k),new Point(0,h-r),true,true);
   c.BezierTo(new Point(b,h-r-(h-2*r)*.35),new Point(b,r+(h-2*r)*.35),new Point(0,r),true,true);
   c.BezierTo(new Point(0,r-k),new Point(r-k,0),new Point(r,0),true,true);
  }shapePath.Freeze();return shapePath;
 }
 protected override void Paint(double width,double height){
  TrackPet();TrackWave();
  if(!eyesOnly||!open||anim||panelInk==null)hits.Clear();if(visual.Width<1||visual.Height<1)return;
  double w=visual.Width,h=visual.Height;string theme=Host.Str("theme","smoke");bool light=theme=="mist"||theme=="ice";
  fg=light?Dark:White;sub=light?B("#586276"):B("#BCC2D0");accent=light?B("#007965"):Green;over=light?B("#140A2030"):B("#19ffffff");bg=theme=="black"?Brushes.Black:theme=="mist"?B("#F1F3F6"):theme=="ice"?B("#D7EFFA"):B("#191B21");
  double t=Win.Limit(Host.Num("playfulness",75)/100,0,1),shorter=Math.Min(w,h),fold=side?rail:(compact?33:38),small=Math.Min(shorter,fold)/2,pill=Math.Min(3,small/3)+(small-Math.Min(3,small/3))*Math.Min(1,t/.75);
  double radius=Math.Min(shorter/2,pill+((side?3+28*t:4+36*t)-pill)*Win.Limit((shorter-fold)/(120-fold),0,1));
  if(transforming)radius=Mix(radius,shorter/2,4*shape*(1-shape));
  if(liquid){fg=light?B("#10243B"):White;accent=theme=="rouge"?B("#FF91B4"):light?B("#0C527E"):B("#C9E9FF");sub=light?B("#344B63"):B("#DADEEB");over=light?B("#39FFFFFF"):B("#1DFFFFFF");this.pill=light?B("#BAFFFFFF"):B("#34FFFFFF");bg=theme=="black"?Brushes.Black:theme=="ice"?sky:theme=="mist"?milk:theme=="rouge"?rose:dusk;}
  if(anim||drag)glass.Close();else glass.Apply(this,radius);
  dc.PushTransform(new TranslateTransform(drag&&pull==null?(Width-w)*.5:visual.X-Left,drag&&pull==null?(Height-h)*.5:visual.Y-Top));
  bool springFree=liquid&&!attached&&dentLive&&!anim&&!drag;
  if(springFree)dc.PushTransform(new ScaleTransform(1+dent*.009,1+dent*.022,w*.5,h*.5));
  var skin=liquid?LiquidSkin(w,h,radius):Skin(w,h,radius);
  if(liquid){for(int i=1;i<=4;i++)dc.DrawGeometry(null,new Pen(B("#0A081934"),i*2),skin);}else for(int i=1;i<=7;i++)R(-i,2-i*.55,w+2*i,h+i*1.55,radius+i,B("#06081934"));
  dc.PushClip(skin);
  dc.PushOpacity(theme=="black"?1:Win.Limit(Host.Num("opacity",90)/100,.55,1));R(-48,-48,w+96,h+96,0,bg);dc.Pop();
  if(!liquid&&theme!="black")R(-6,-6,w+12,h+12,0,new LinearGradientBrush(Color.FromArgb(17,255,255,255),Color.FromArgb(0,255,255,255),67));
  title=target?"松手收起":Host.hint!=""?Host.hint:music&&Host.playing?(Host.Yes("trackNames")&&Host.song!=""?Host.song:"正在播放"):task?Host.agent:music?"已暂停":Host.clips.Count>0?(Host.clips.All(c=>c.stash)?"岛内暂存":"桌面悬浮"):"FloatSpace";
  DrawLayers(w,h);dc.Pop();if(springFree)dc.Pop();dc.Pop();SyncHover();
 }
 void Fold(double w,double h,bool? vertical=null){
  double peek=Peek;
  if(peek>0){
   dc.PushOpacity(peek);Eyes(w/2,h/2,(vertical??side)?.38:.42);dc.Pop();
   if(peek>=1)return;dc.PushOpacity(1-peek);
  }
  FoldBody(w,h,vertical);
  if(peek>0)dc.Pop();
 }
 void FoldBody(double w,double h,bool? vertical){string right=Host.clock!=""?Host.clock:Host.clips.Count>0?Host.clips.Count+" 项":"";
  if(ShowTimer){TimerBadge(w,h,vertical??side);return;}
  if(vertical??side){double x=edge=="right"?w-rail/2:rail/2;if(liquid&&!target&&Host.hint==""&&(face==2||face==0&&total==0)){Eyes(x,h/2,.38);return;}if(liquid&&face==1&&!target&&Host.hint==""){T(DateTime.Now.ToString("HH"),x-20,h/2-13,40,17,fg,true,TextAlignment.Center);T(DateTime.Now.ToString("mm"),x-20,h/2+13,40,17,sub,true,TextAlignment.Center);return;}Logo(x,h/2-48,21);var name=target?"松手收起":Host.hint!=""&&Host.hint.Length<=4?Host.hint:music?Host.playing?"播放中":"已暂停":task?Host.count>0?"工作中":"待更新":Host.clips.Count>0?"悬浮窗":"随地去看";
   for(int i=0;i<name.Length;i++)T(name.Substring(i,1),x-14,h/2+1+(i-(name.Length-1)/2.0)*16,28,12,fg,true,TextAlignment.Center);
   if(liquid&&music&&Host.playing&&!target&&Host.hint=="")SoundMark(x,h/2+50);else if(right!="")T(right,x-21,h/2+51,42,10,accent,true,TextAlignment.Center);else Icon(edge=="left"?0xE76C:0xE76B,x,h/2+51,12,sub);return;}
  if(liquid&&!target&&Host.hint==""&&(face==2||total==0&&face==0)){Eyes(w/2,h/2,.42);return;}
  if(liquid&&!target&&Host.hint==""&&face==1){T(DateTime.Now.ToString("HH:mm"),0,h/2,w,15,fg,true,TextAlignment.Center);return;}
  if(liquid&&music&&Host.playing&&!target&&Host.hint==""){Logo(22,h/2,24);T(title+(Host.Yes("trackNames")&&Host.artist!=""?"  ·  "+Host.artist:""),42,h/2,w-86,13,fg,true);SoundMark(w-25,h/2);return;}
  Logo(22,h/2,compact?18:21);T(title,40,h/2,w-53-(right!=""?50:total==0?17:0),compact?12:13,fg,total==0);
  if(right!="")T(right,w-66,h/2,53,12.5,accent,true,TextAlignment.Right);else if(total==0)Icon(0xE70D,w-20,h/2,11,sub);
 }
 double offset;
 void Panel(double w,double h){if(liquid){LiquidPanel(w,h);return;}offset=side&&edge=="left"?rail:0;double y=side?35:edge=="bottom"?9:70,mid=edge=="bottom"?h-36:36;
  var names=new List<string>();if(task)names.Add(Host.agent);if(music)names.Add(Host.playing?"正在播放":"已暂停");if(Host.clips.Count>0)names.Add(Host.clips.Count+" 个画面");string desc=names.Count>0?String.Join(" · ",names):"随地，去看";
  if(!side){if(task||music)Icon(task?0xE756:0xE8D6,37,mid,29,accent);else Logo(37,mid,31);T(total==0?"FloatSpace":task||music?"实时活动":"悬浮与暂存",66,mid-9,w-172,17,fg,true);T(desc,66,mid+12,w-172,12,sub);if(total>0)T(total+" 项",w-110,mid,59,19,accent,true,TextAlignment.Right);Button("fold",w-31,mid,27,edge=="bottom"?0xE70D:0xE70E,sub);}
  else T(desc,18,19,w-34,12,sub);
  double bottom=y+viewport;
  dc.PushClip(new RectangleGeometry(new Rect(0,y,w,viewport)));double ry=y-scroll;
  if(music){bool progress=Host.Yes("songProgress")&&Host.origin>=0;double my=ry+34;Logo(44,my,49);
   T(Host.Yes("trackNames")?Host.song:"系统媒体",79,my-10,w-214,14,fg,true);T((Host.Yes("trackNames")&&Host.artist!=""?Host.artist+(Host.source!=""?" · ":""):"")+Host.source,79,my+12,w-214,11,sub);
   if(Host.local)Button("open",w-39,my,34,0xE8A7,fg);else{
    string[] actions={"prev","toggle","next"};int[] icons={0xE892,Host.playing?0xE769:0xE768,0xE893};
    for(int i=0;i<3;i++){bool able=Host.keys.Length==3&&Host.keys[i]=='1';dc.PushOpacity(able?1:.35);Button(able?actions[i]:"none"+i,w-113+i*39,my,i==1?36:32,icons[i],i==1?(fg==White?Dark:White):fg,i==1);dc.Pop();}}
   if(progress){long ms=(long)Math.Max(0,Host.playing?(Resident.Now-Host.origin)*Host.speed:Host.origin);if(Host.duration>0)ms=Math.Min(ms,Host.duration);
    T((Host.duration==0?"已播放 ":"")+(Host.approx?"约 ":"")+Resident.Time(ms/1000),20,ry+75,104,11,sub);
    if(Host.duration>0){double len=w-123;R(73,ry+73,len,4,2,over);R(73,ry+73,len*ms/Host.duration,4,2,fg);T(Resident.Time(Host.duration/1000),w-48,ry+75,29,11,sub,false,TextAlignment.Right);}}
   ry+=progress?90:70;R(15,ry,w-30,1,0,over);
  }
  if(task){R(21,ry+12,37,37,11,over);Icon(0xE756,39,ry+30,20,accent);T("Codex",70,ry+21,w-150,14,fg,true);T(Host.count>0?Host.count+" 个任务 · "+Host.agent:Host.agent,70,ry+42,w-126,11,sub);T(Host.clock,w-94,ry+31,73,13,accent,true,TextAlignment.Right);ry+=61;}
  for(int i=0;i<Host.clips.Count;i++,ry+=66){if(ry+66<=y||ry>=bottom)continue;var c=Host.clips[i];R(15,ry,w-30,1,0,over);if(hot=="pick"+i)R(12,ry+4,w-95,58,11,over);
   Pic(c.Image,new Rect(20,ry+14,58,38),7);T(c.Name,90,ry+23,w-180,13.5,fg,true);T((c.stash?"岛内暂存":"桌面悬浮")+" · "+c.State,90,ry+43,w-178,11,sub);
   hits["pick"+i]=new Rect(12,ry,Math.Max(0,w-95),66);Button("keep"+i,w-65,ry+33,32,c.stash?0xE8A7:0xE7B8,accent);Button("more"+i,w-30,ry+33,32,0xE712,fg);
  }
  dc.Pop();if(rows>viewport)R(w-7,y+scroll*viewport/rows,3,viewport*viewport/rows,2,sub);
  double bar=bottom+29;R(14,bottom,w-28,1,0,over);R(15,bar-19,w-193,38,19,fg);var inv=fg==White?Dark:White;T("新剪取",35,bar,w-212,13,inv,true,TextAlignment.Center);CutMark((w-193)/2-12,bar,inv);hits["cut"]=new Rect(15,bar-19,Math.Max(0,w-193),38);
  R(w-170,bar-19,69,38,19,over);T("标签页",w-170,bar,69,12.5,fg,true,TextAlignment.Center);hits["tabCut"]=new Rect(w-170,bar-19,69,38);bool tile=Host.clips.Count(c=>!c.stash)>1;R(w-95,bar-19,38,38,19,over);Button(tile?"tile":"board",w-76,bar,38,0xECAA,fg);R(w-51,bar-19,38,38,19,over);Button("settings",w-32,bar,38,0xE9E9,fg);
  foreach(var k in hits.Keys.ToArray()){if(k=="fold")continue;var b=hits[k];if(k!="cut"&&k!="tabCut"&&k!="tile"&&k!="settings"&&k!="board")b.Intersect(new Rect(0,y,w,viewport));if(!b.IsEmpty)b.Offset(offset,0);hits[k]=b;}
 }
}
