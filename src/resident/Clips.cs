using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.IO;
using F=System.Windows.Forms;
using Box=Win.Box;
class Picker:Surface {
 Rect area,box;Point first;bool active,batch,still;int added;string tip="";double mid;
 public Picker(Resident r,bool fixedOnly):base(r,true,true){still=fixedOnly;Title="FloatSpace · 框选";area=Win.Area(Win.At(Win.Mouse));foreach(var m in F.Screen.AllScreens)area.Union(Win.Area(m));Place(area);Cursor=Cursors.Cross;
  var a=Win.Area(Win.At(Win.Mouse));mid=a.X-area.X+a.Width/2;barY=a.Y-area.Y+16;
  Loaded+=delegate{Probe(true);};Closing+=(s,e)=>{if(!closing&&Host.picker==this){Host.picker=null;closing=true;edges=null;Host.Visibility();}};
  MouseWheel+=(s,e)=>{if(!active&&choices.Count>1){level=(level+(e.Delta>0?-1:1)+choices.Count)%choices.Count;SelectLevel();}};
  KeyDown+=(s,e)=>{if(e.Key==Key.Escape||e.Key==Key.Enter)Cancel();};MouseRightButtonDown+=delegate{Cancel();};
  MouseLeftButtonDown+=(s,e)=>{var p=e.GetPosition(this);if(p.Y>=barY&&p.Y<=barY+42&&Math.Abs(p.X-mid)<239){if(batch||still||p.X>mid+193){Cancel();return;}if(p.X>mid+111){Cancel();Host.Action("windowCut");}else if(p.X>mid+43){Cancel();Host.Action("tabCut");}else if(p.X>mid-48){batch=true;Draw();}return;}
    if((Win.Mouse-probe).Length>=4)Probe(true);first=p;manual=false;active=true;CaptureMouse();Draw();};
  MouseMove+=(s,e)=>{if(active){var current=e.GetPosition(this);if((current-first).Length>4)manual=true;if(manual){box=new Rect(first,current);Draw();}}else Probe();};
  LostMouseCapture+=delegate{if(active&&!closing){active=manual=false;box=Rect.Empty;choices.Clear();tip="已取消本次框选";Draw();}};
  MouseLeftButtonUp+=(s,e)=>{if(!active)return;if(manual||(first-e.GetPosition(this)).Length>4)box=new Rect(first,e.GetPosition(this));else if(choices.Count==0)box=Rect.Empty;active=false;ReleaseMouseCapture();if(box.Width<12||box.Height<10){tip="请重新框选";Draw();return;}
   var b=!manual&&choices.Count!=0&&(first-e.GetPosition(this)).Length<=4?choices[level]:new Box(Win.Px(Left+box.X),Win.Px(Top+box.Y),Win.Px(box.Width),Win.Px(box.Height));var mods=Keyboard.Modifiers;bool once=still||(mods&ModifierKeys.Shift)!=0;
   if(!still&&(mods&ModifierKeys.Control)!=0)batch=true;
   var h=once?IntPtr.Zero:Find(b);if(!once&&h==IntPtr.Zero){tip="请在同一窗口内框选";Draw();return;}
   Hide();Resident.Later(38,delegate{if(Host.picker!=this)return;try{
    if(b.W*1L*b.H>17000000||b.W>8192||b.H>8192)throw new Exception();
    if(!once&&Find(b)!=h)throw new Exception();var img=Snap(b);var c=new Clip(Host,img,"静态截图",once);
    if(!once)c.Bind(h,b);Host.Add(c);added++;tip="";
   }catch{tip="选区不可用，请重试";}
   if(batch||tip!=""){box=Rect.Empty;Show();Activate();Probe(true);Draw();}else Cancel();});};
 }
 Edges edges;readonly System.Collections.Generic.List<Box> choices=new System.Collections.Generic.List<Box>();int level;Point probe=new Point(-90000,-90000);bool manual,closing;long movedAt;bool queued;
 public void Prepare(){if(edges!=null)return;try{edges=Edges.Grab(Win.Area(Win.At(Win.Mouse)));}catch{} }
 void Probe(bool force=false){if(closing||active)return;var p=Win.Mouse;long now=Resident.Now;if(!force&&(p-probe).Length<3)return;
  if(!force&&now-movedAt<32){if(!queued){queued=true;Resident.Later(35,delegate{queued=false;Probe();});}return;}
  probe=p;movedAt=now;level=0;choices.Clear();int x=Win.Px(p.X),y=Win.Px(p.Y);choices.AddRange(SmartArea.At(x,y,H));
  if(choices.Count>0&&edges!=null){var inner=edges.Detect(choices[0],x,y);if(!SmartArea.Near(inner,choices[0]))choices.Insert(0,inner);}
  SelectLevel();}
 void SelectLevel(){if(choices.Count==0){box=Rect.Empty;Draw();return;}box=choices[level].Dip;box.Offset(-Left,-Top);Draw();}
 double barY;
 public void Cancel(){if(Host.picker!=this)return;closing=true;edges=null;Host.picker=null;Close();Host.Visibility();if(added>1)Host.Notify("已剪取 "+added+" 处");}
 public static IntPtr Find(Box b){int own=Process.GetCurrentProcess().Id,n=0;for(var h=Win.GetTopWindow(IntPtr.Zero);h!=IntPtr.Zero&&n++<1500;h=Win.GetWindow(h,2)){
  int pid,cloak;Win.GetWindowThreadProcessId(h,out pid);if(pid==own||!Win.IsWindowVisible(h)||Win.IsIconic(h)||(Win.GetWindowLongW(h,-20)&0x80020)==0x80020)continue;
  if(Win.DwmGetWindowAttribute(h,14,out cloak,4)==0&&cloak!=0)continue;var a=Win.Frame(h);if(Math.Min(a.r,b.r)-Math.Max(a.l,b.l)<2||Math.Min(a.b,b.b)-Math.Max(a.t,b.t)<2)continue;
  if(a.l>b.l||a.r<b.r||a.t>b.t||a.b<b.b||(Win.GetWindowLongW(h,-16)&0x40000000)!=0)break;
  var name=new StringBuilder(192);if(Win.GetWindowTextW(h,name,192)==0||name.ToString()=="Program Manager")break;return h;
 }return IntPtr.Zero;}
 public static BitmapSource Snap(Box b){using(var im=new System.Drawing.Bitmap(b.W,b.H,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
   using(var g=System.Drawing.Graphics.FromImage(im))g.CopyFromScreen(b.l,b.t,0,0,im.Size);
   IntPtr hb=im.GetHbitmap();try{var pic=System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(hb,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());pic.Freeze();return pic;}finally{Win.DeleteObject(hb);}
 }}
 protected override void Paint(double w,double h){var mask=B("#60101928");if(!box.IsEmpty&&box.Width>0&&box.Height>0){R(0,0,w,h,0,B("#01000000"));dc.DrawGeometry(mask,null,new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(new Rect(0,0,w,h)),new RectangleGeometry(box)));dc.DrawRectangle(null,new Pen(B("#3298FF"),2),box);double x=Win.Limit(box.Right-117,0,w-120),y=box.Top>35?box.Top-33:box.Bottom+4;R(x,y,117,28,14,Dark);T(Win.Px(box.Width)+" × "+Win.Px(box.Height),x,y+14,117,12,White,true,TextAlignment.Center);if(active)return;}
  else R(0,0,w,h,0,mask);R(mid-239,barY,478,42,21,Dark);Icon(0xE8A7,mid-215,barY+21,17,Green);T(tip!=""?tip:still?"框选静态画面":batch?"已剪取 "+added+" 处 · 继续框选":choices.Count>1?"单击选取 · 滚轮换层":"单击选取 · 拖动框选",mid-193,barY+21,batch||still?320:146,13,White);
  if(!batch&&!still){T("连续框选",mid-42,barY+21,76,12,Green);T("标签页",mid+50,barY+21,60,12,White);T("选窗口",mid+125,barY+21,65,12,White);}if(batch)T("完成",mid+176,barY+21,50,13,Green,true);else Icon(0xE711,mid+216,barY+21,13,White);
 }
}
partial class Clip:Surface {
 public BitmapSource Image;public new string Name;public bool stash,clean;public IntPtr src,thumb;int pid,tid,sw,sh;Box crop;bool moving,resize,pressed;Point start;Rect old;double zoom=1;long zoomAt;Process lease;bool stopped,mini;
 public double Ratio{get{return Image.PixelWidth/(double)Image.PixelHeight;}}double Bar{get{return clean?0:39;}}
 public string State{get{return CanReconnect?"待恢复":stopped?"已停止":src==IntPtr.Zero?"截图":mini?"已最小化":lease!=null?"后台":"实时";}}
 // Keep the target separate from the drawn size. Trackpad deltas and successive
 // wheel detents accumulate even if they arrive within the same display frame.
 bool zooming;double drawn,targetWidth,velocity,anchorX,anchorY;Point anchor;Rect bounds;
 readonly Stopwatch zoomClock=new Stopwatch();
 readonly System.Windows.Threading.DispatcherTimer badge=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(780)};
 int oldW,oldH,oldD,oldX,oldY;
 public void Wheel(Point pt,int delta){
  if(flying){if(stash)return;EndFlight();}if(pressed||delta==0||Image==null||!IsVisible||stash)return;
  double step=1+Win.Limit(Host.Num("wheel",10),1,100)/100;
  if(!zooming){drawn=targetWidth=View.Width;velocity=0;}
  if(!zooming||(pt-anchor).Length>1.25){
   bounds=Win.Area(Win.At(pt));anchor=pt;var v=View;anchorX=(pt.X-v.Left)/v.Width;anchorY=Math.Max(0,pt.Y-v.Top-Bar)/v.Width;headerGrip=Math.Min(Bar,Math.Max(0,pt.Y-v.Top));
  }
  double dest=LimitWidth(targetWidth*Math.Pow(step,delta/120.0),bounds);
  if(Math.Abs(dest-targetWidth)<.0001)return;
  if((dest-targetWidth)*velocity<0)velocity=0;
  targetWidth=dest;zoomAt=Resident.Now;badge.Stop();badge.Start();
  if(!Host.Yes("motion")||!SystemParameters.ClientAreaAnimation){CancelZoom();FinishZoom();return;}
  if(!zooming){zooming=true;zoomClock.Restart();CompositionTarget.Rendering+=ZoomFrame;}
 }
 void ZoomFrame(object sender,EventArgs args){
  if(!zooming)return;if(!IsVisible||stash||Image==null){CancelZoom();return;}

  // Integrate the measured interval. A fixed 32 ms cap left the spring
  // running long after the last wheel event on slow compositor frames.
  double dt=zoomClock.Elapsed.TotalSeconds;if(dt<.002)return;zoomClock.Restart();
  if(Resident.Now-zoomAt>420){FinishZoom();return;}
  dt=Math.Min(.055,dt);
  // Exact critically damped spring, independent of the display refresh interval.
  const double rate=35;double decay=Math.Exp(-rate*dt),error=drawn-targetWidth,v=velocity+rate*error;
  drawn=targetWidth+(error+v*dt)*decay;velocity=(velocity-rate*v*dt)*decay;
  if(Math.Abs(drawn-targetWidth)<.22||!Host.Yes("motion")){FinishZoom();return;}RenderSizeAt(drawn);
 }
 Rect view=Rect.Empty;double headerGrip;
 public Rect View{get{return view.IsEmpty?new Rect(Left,Top,Width,Height):view;}}
 Rect AtWidth(double w){return Win.Bound(new Rect(anchor.X-anchorX*w,anchor.Y-headerGrip-anchorY*w,w,Bar+w/Ratio),bounds,5);}
 // The native surface is allocated before first show. Only the rounded card
 // participates in hit testing. Never resize WPF's swap chain for each notch.
 void PrepareHost(Rect area,Rect card){
  double cap=Math.Max(card.Width,LimitWidth(area.Width,area));
  double w=Math.Ceiling(cap)+2,h=Math.Ceiling(Math.Max(card.Height,Bar+cap/Ratio))+2;
  if(H==IntPtr.Zero){Place(new Rect(card.X,card.Y,w,h));return;}
  if(Win.Px(Width)<Win.Px(w)||Win.Px(Height)<Win.Px(h))Win.SetWindowPos(H,IntPtr.Zero,Win.Px(card.X),Win.Px(card.Y),Win.Px(Math.Max(Width,w)),Win.Px(Math.Max(Height,h)),0x14);
 }
 void SetHost(Rect r){
  view=r;if(H==IntPtr.Zero)return;int x=Win.Px(r.X),y=Win.Px(r.Y);
  if(x!=Win.Px(Left)||y!=Win.Px(Top))Win.SetWindowPos(H,IntPtr.Zero,x,y,0,0,0x215);
 }
 void CancelZoom(){if(zooming){CompositionTarget.Rendering-=ZoomFrame;zooming=false;}zoomClock.Stop();velocity=0;}
 void FinishZoom(){drawn=targetWidth;CancelZoom();RenderSizeAt(drawn);}
 void RenderSizeAt(double w){var r=AtWidth(w);zoom=w*Win.S/Image.PixelWidth;SetHost(r);Shape();Draw();}
 public bool Zooming{get{return zooming;}}
 public Clip(Resident r,BitmapSource image,string title,bool still=false):base(r,still,false){Image=image;Name=title;Title="FloatSpace · 悬浮窗";clean=r.Yes("cleanDefault",false);Background=still?null:Brushes.Black;ShowActivated=false;FocusVisualStyle=null;
  ForceCursor=true;
  MouseMove+=(s,e)=>{if(!pressed&&!flying)HoverTool(e.GetPosition(this));};
  MouseEnter+=delegate{HoverTool(Mouse.GetPosition(this));Draw();};MouseLeave+=delegate{Cursor=null;Draw();};MouseRightButtonUp+=delegate{Menu();};
  MouseWheel+=(s,e)=>{if((Keyboard.Modifiers&ModifierKeys.Control)!=0){EndPeek();Opacity=Win.Limit(Opacity+Math.Sign(e.Delta)*.05,.2,1);return;}
   Wheel(Win.Mouse,e.Delta);e.Handled=true;};
  SourceInitialized+=delegate{Shape();};RenderOptions.SetBitmapScalingMode(ink,BitmapScalingMode.Linear);badge.Tick+=delegate{badge.Stop();Draw();};IsVisibleChanged+=delegate{if(!IsVisible){EndPeek();if(flying&&!masked)EndFlight();CancelZoom();badge.Stop();}};
  MouseLeftButtonDown+=(s,e)=>{AbortFollow();if(flying){if(stash)return;EndFlight();}CancelZoom();Point p=Win.Mouse- (Vector)View.TopLeft;double w=View.Width;if(e.ClickCount==2&&Host.Yes("double")){Stash();return;}
   switch(ToolAt(p)){case "menu":Menu();return;case "clean":Clean();return;case "freeze":Advanced("freeze");return;case "resume":Reconnect();return;}
   Cursor=null;
   resize=p.Y>View.Height-18&&p.X>w-18;start=Win.Mouse;old=View;pressed=true;CaptureMouse();Raise();Follow(start,DragStep,DragEnd,CancelMove);};
  MouseLeftButtonUp+=delegate{ReleaseHere();};
  Keys();
 }
 public void DragStep(Point p){if(!pressed)return;var d=p-start;if(!moving&&d.Length<4)return;moving=true;
   if(resize){if(Math.Abs(old.Width+d.X-View.Width)>.01)SetRect(old.X,old.Y,old.Width+d.X);return;}var a=Host.island.visual;a.Inflate(26,22);bool hit=a.Contains(p);if(Host.island.target!=hit){Host.island.target=hit;Host.island.Wake();Host.island.Draw();}
   double x=old.X+d.X,y=old.Y+d.Y;if(!hit&&Host.Yes("floatSnap")&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))foreach(var c in Host.clips){if(c==this||c.stash)continue;
    if(y<c.View.Top+c.View.Height+26&&y+old.Height>c.View.Top-26){if(Math.Abs(x-c.View.Left-c.View.Width-10)<10)x=c.View.Left+c.View.Width+10;else if(Math.Abs(x+old.Width+10-c.View.Left)<10)x=c.View.Left-old.Width-10;else if(Math.Abs(x-c.View.Left)<8)x=c.View.Left;}
    if(x<c.View.Left+c.View.Width+26&&x+old.Width>c.View.Left-26){if(Math.Abs(y-c.View.Top-c.View.Height-10)<10)y=c.View.Top+c.View.Height+10;else if(Math.Abs(y+old.Height+10-c.View.Top)<10)y=c.View.Top-old.Height-10;else if(Math.Abs(y-c.View.Top)<8)y=c.View.Top;}}
   SetHost(new Rect(x,y,old.Width,old.Height));
  }
 void CancelMove(){pressed=moving=resize=false;Host.island.target=false;Host.island.Draw();if(IsVisible&&!Host.exiting)Clamp();}
 void DragEnd(Point p){if(!pressed)return;DragStep(p);EndFollow();pressed=false;bool place=moving&&!resize&&Host.island.target;moving=resize=false;ReleaseMouseCapture();Host.island.target=false;Host.island.Draw();if(place)StashAt(old);else Clamp();}
 void Keys(){
  KeyDown+=(s,e)=>{var k=e.Key;var m=Keyboard.Modifiers;if(k==Key.Delete)Remove();else if(k==Key.Escape){EndPeek();Passive();Host.Notify("已退出微调");}else if(m==ModifierKeys.Control&&(k==Key.C||k==Key.S))Output(k==Key.C?"copyImage":"saveImage");else if(k>=Key.Left&&k<=Key.Down){int step=m==ModifierKeys.Shift?10:1;SetRect(View.Left+(k==Key.Left?-step:k==Key.Right?step:0),View.Top+(k==Key.Up?-step:k==Key.Down?step:0),View.Width);}else if(k==Key.Space&&!e.IsRepeat)BeginPeek();};KeyUp+=(s,e)=>{if(e.Key==Key.Space)EndPeek();};Deactivated+=delegate{EndPeek();Passive();};
  Closing+=(s,e)=>{if(!Host.exiting&&Host.clips.Contains(this)){e.Cancel=true;Resident.Later(1,Stash);}};SizeChanged+=delegate{Shape();};Closed+=delegate{StopFlight();view=Rect.Empty;CancelZoom();badge.Stop();Detach();Unpark(false);};
 }
 public void EditKeys(){
  // Explicit keyboard editing is opt-in. A regular drag never activates this HWND.
  if(H==IntPtr.Zero||stash)return;interactive=true;Win.SetWindowLongW(H,-20,Win.GetWindowLongW(H,-20)&~0x8000000);Activate();Focus();Host.Notify("键盘微调 · Esc 退出");
 }
 void Passive(){if(H==IntPtr.Zero)return;interactive=false;Win.SetWindowLongW(H,-20,Win.GetWindowLongW(H,-20)|0x8000000);}
 public void Bind(IntPtr h,Box b){var bounds=Win.Frame(h);src=h;ClearPrior();stopped=mini=false;tid=Win.GetWindowThreadProcessId(h,out pid);sw=bounds.W;sh=bounds.H;crop=new Box(b.l-bounds.l,b.t-bounds.t,b.W,b.H);var name=new StringBuilder(160);Win.GetWindowTextW(h,name,160);Name=name.ToString();interactive=false;}
 bool Valid(){int owner;return src!=IntPtr.Zero&&Win.GetWindowThreadProcessId(src,out owner)==tid&&owner==pid&&Win.IsWindowVisible(src);}
 public void Raise(){if(H!=IntPtr.Zero){Win.SetWindowPos(H,Host.Yes("top")?(IntPtr)(-1):IntPtr.Zero,0,0,0,0,19);if(Host.Yes("top"))Win.SetWindowPos(Host.island.H,(IntPtr)(-1),0,0,0,0,19);}}
 double LimitWidth(double w,Rect a){return Win.Limit(w,Math.Min(120,(a.Height-58)*Ratio),Math.Min(a.Width-12,(a.Height-Bar-12)*Ratio));}
 public Box VisibleBox{get{return new Box(Win.Px(View.X),Win.Px(View.Y),Win.Px(View.Width),Win.Px(View.Height));}}
 public void SetRect(double x,double y,double w){EndFlight();CancelZoom();var a=Win.Area(Win.At(new Point(x+w/2,y+15)));w=LimitWidth(w,a);var r=Win.Bound(new Rect(x,y,w,Bar+w/Ratio),a,5);view=r;PrepareHost(a,r);SetHost(r);zoom=w/Image.PixelWidth*Win.S;Shape();Draw();}
 public void Clamp(){EndFlight();CancelZoom();SetRect(View.Left,View.Top,View.Width);}
 public void Spot(){var a=Win.Area(Win.At(Win.Mouse));double w=LimitWidth(Host.Num("floatWidth",356),a),h=w/Ratio+Bar;double x=a.Right-w-22,y=a.Y+82;
  for(int n=0;n<Host.clips.Count;n++){if(!Host.clips.Any(c=>c!=this&&!c.stash&&c.View.IntersectsWith(new Rect(x,y,w,h))))break;y+=h+12;if(y+h>a.Bottom-12){y=a.Y+82;x-=w+12;if(x<a.Left+5){x=a.Right-w-24-18*n;y+=18*n;break;}}}SetRect(x,y,w);}
 public void Sync(){Topmost=Host.Yes("top");if(Host.away||Host.advanced||Host.locked||Host.picker!=null){if(flying)EndFlight();if(IsVisible)Hide();return;}if(flying&&!CanFly)EndFlight();if(masked)return;if(stash){if(!flying&&IsVisible)Hide();return;}
  if(!IsVisible){Show();Shape();Raise();}if(src!=IntPtr.Zero&&thumb==IntPtr.Zero&&!mini){if(!Attach()){Host.Notify("改用兼容采集");Advanced("shelf");}}Draw();}
 public void Shape(){if(masked||H==IntPtr.Zero||Width<2||AllowsTransparency)return;var r=View;int x=0,y=0,w=Win.Px(r.Width),h=Win.Px(r.Height),d=Win.Px((clean?24:34)*Math.Max(.45,Scale));if(oldW==w&&oldH==h&&oldD==d&&oldX==x&&oldY==y)return;oldX=x;oldY=y;oldW=w;oldH=h;oldD=d;UpdateThumb();var rg=Win.CreateRoundRectRgn(x,y,x+w+1,y+h+1,d,d);if(rg==IntPtr.Zero||Win.SetWindowRgn(H,rg,false)==0){if(rg!=IntPtr.Zero)Win.DeleteObject(rg);oldW=0;if(!IsVisible)Place(r);}}
 bool UpdateThumb(){if(thumb==IntPtr.Zero)return false;if(masked)return true;var r=View;var p=new Win.Props{flags=31,src=crop,dest=new Box(0,Win.Px(Header),Win.Px(r.Width),Math.Max(1,Win.Px(r.Height)-Win.Px(Header))),alpha=255,visible=1};return Win.DwmUpdateThumbnailProperties(thumb,ref p)==0;}
 public bool Attach(){if(!Valid()||Win.IsIconic(src))return false;
  if(Win.DwmRegisterThumbnail(H,src,out thumb)!=0){thumb=IntPtr.Zero;return false;}System.Drawing.Size size;
  if(Win.DwmQueryThumbnailSourceSize(thumb,out size)!=0||Math.Abs(size.Width-sw)>2||Math.Abs(size.Height-sh)>2||!UpdateThumb()){Detach();return false;}return true;}
 void Detach(){if(thumb!=IntPtr.Zero)Win.DwmUnregisterThumbnail(thumb);thumb=IntPtr.Zero;}
 public void Check(){if(src==IntPtr.Zero)return;if(!Valid()){Stop();return;}
  if(lease!=null){if(lease.HasExited)Unpark(false);else try{lease.StandardInput.WriteLine(".");}catch{Unpark(false);}}
  if(!Host.Yes("keepRunning")||!Host.Yes("videoMode"))Unpark(false);
  bool m=Win.IsIconic(src);if(m&&!mini&&Host.Yes("keepRunning")){if(Host.Yes("videoMode"))Park(false);else{Win.ShowWindowAsync(src,4);Resident.Later(80,delegate{if(Valid())Win.SetWindowPos(src,(IntPtr)1,0,0,0,0,19);});}}
  if(m!=mini){mini=m;Draw();Host.island.Draw();if(!mini){if(thumb==IntPtr.Zero)Sync();else UpdateThumb();}}
  if(!m&&lease==null){var box=Win.Frame(src);if(Math.Abs(box.W-sw)>2||Math.Abs(box.H-sh)>2){Stop();Host.Notify("来源尺寸变化 · 请重选");}}
 }
 public void Park(bool direct){if(lease!=null||!Valid()||Host.clips.Any(c=>c.src==src&&c.lease!=null))return;
  try{var p=lease=Process.Start(Resident.Child("LiveWindow.exe",src+" "+pid+" "+tid+(direct?" direct":" minimized")));p.BeginOutputReadLine();Resident.Later(650,delegate{if(lease==p&&p.HasExited&&direct)Host.Notify("此窗口不支持后台看");});}catch{lease=null;}Draw();}
 public void Unpark(bool show){var p=lease;lease=null;if(p==null)return;try{p.StandardInput.WriteLine(show?"show":"end");p.StandardInput.Close();}catch{}p.Dispose();Draw();}
 public void Return(bool focus=true){if(!Valid())return;var h=src;foreach(var c in Host.clips.Where(c=>c.src==h))c.Unpark(true);if(focus){if(Win.IsIconic(h))Win.ShowWindowAsync(h,9);Win.SetForegroundWindow(h);}}
 public void Stop(){pocketFrame=null;bool pending=CanReconnect;ClearPrior();if(src==IntPtr.Zero){if(pending){Draw();Host.island.Refresh();}return;}Detach();Unpark(false);src=IntPtr.Zero;stopped=true;Draw();Host.island.Refresh();}
 public void Clean(){EndFlight();CancelZoom();double y=View.Top+Bar;clean=!clean;SetRect(View.Left,y-Bar,View.Width);}
 // Keep the same HWND and thumbnail. A temporary non-interactive mesh handles
 // both directions. The original card stays ready behind the mesh.
 readonly Stopwatch clock=new Stopwatch();Rect home,flightStart,flightEnd;bool flying,pulling,ending;double duration;
 public bool InFlight{get{return flying;}}

 bool CanFly{get{return !Host.away&&!Host.locked&&!Host.advanced&&!Host.exiting&&Host.picker==null&&Host.island.IsVisible&&Host.Yes("motion")&&SystemParameters.ClientAreaAnimation;}}
 double Scale{get{return flying?Math.Min(1,View.Width/home.Width):1;}}
 double Header{get{return Bar*Scale;}}
 static Point Mid(Rect r){return new Point(r.Left+r.Width*.5,r.Top+r.Height*.5);}
 Rect Small(Point p,double width){double k=Math.Min(.8,Math.Min(width/home.Width,width*.78/home.Height));double w=Math.Max(4,home.Width*k),h=Math.Max(4,home.Height*k);return new Rect(p.X-w/2,p.Y-h/2,w,h);}
 Rect DropRect(Point p){var screen=Win.Area(Win.At(p));return Win.Bound(new Rect(p.X-home.Width/2,p.Y-Math.Min(18,home.Height/2),home.Width,home.Height),screen,5);}
 void BeginFlight(Rect start){
  flightLimit.Stop();ReleaseFold();CompositionTarget.Rendering-=FlightTick;clock.Reset();flying=true;pulling=false;view=start;
  if(H==IntPtr.Zero)new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
  MoveFlight(start);if(!IsVisible)Show();Shape();Raise();Draw();
 }
 void MoveFlight(Rect next){
  SetHost(next);
  Shape();Draw();
 }
 void Fly(Rect dest){
  pulling=false;flightStart=view;flightEnd=dest;double length=(Mid(dest)-Mid(view)).Length;
  duration=(stash?238:275)+Math.Min(56,length*.05);
  if(!CanFly||view==dest){EndFlight();return;}
  if(stash&&StartFold())duration=342+Math.Min(78,length*.085);
  clock.Restart();ArmFlightLimit();CompositionTarget.Rendering+=FlightTick;
 }
 // Rendering can pause briefly during a GPU or desktop transition. A
 // one-shot check commits the same final state even without another frame.
 readonly System.Windows.Threading.DispatcherTimer flightLimit=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input);
 void ArmFlightLimit(){
  flightLimit.Stop();flightLimit.Tick-=CommitFlight;flightLimit.Tick+=CommitFlight;
  flightLimit.Interval=TimeSpan.FromMilliseconds(duration+56);flightLimit.Start();
 }
 void CommitFlight(object o,EventArgs e){flightLimit.Stop();if(flying&&!pulling)EndFlight();}
 void FlightTick(object sender,EventArgs args){
  if(!flying||pulling)return;double t=clock.Elapsed.TotalMilliseconds/duration;
  if(foldLayer!=null){
   phase=phaseStart+(stash?t:-t);
   if(!CanFly||phase>=1&&stash||phase<=0&&!stash){if(phase>=1&&stash&&!received&&CanFly)Host.island.ReceiveClip();EndFlight();return;}
   if(!ReadyToFold()){
    if(foldLayer==null){flightStart=view;clock.Restart();}return;
   }
   AdvanceFold();return;
  }
  if(t>=1||!CanFly){EndFlight();return;}
  double p=stash?t*t*(3-2*t):1-Math.Pow(1-t,3)*(1+3*t);
  double size=stash?p+.12*Math.Sin(Math.PI*p):p-.085*Math.Sin(Math.PI*p)+.027*Math.Pow(Math.Sin(Math.PI*t),2);
  var a=Mid(flightStart);var b=Mid(flightEnd);var pt=a+(b-a)*p;
  double arc=Math.Min(36,(b-a).Length*.062)*4*p*(1-p);
  pt.Y-=Math.Min(arc,Math.Max(0,pt.Y-Math.Min(a.Y,b.Y)));
  double w=flightStart.Width+(flightEnd.Width-flightStart.Width)*size;
  double h=flightStart.Height+(flightEnd.Height-flightStart.Height)*size;
  MoveFlight(new Rect(pt.X-w/2,pt.Y-h/2,w,h));
 }
 void StopFlight(){flightLimit.Stop();ReleaseFold();CompositionTarget.Rendering-=FlightTick;clock.Stop();pulling=flying=false;}
 void EndFlight(){
  if(!flying||ending)return;ending=true;
  try{if(stash&&IsVisible)Hide();if(!stash&&masked)RevealOriginal();
   StopFlight();if(!stash)pocketFrame=null;
   if(H!=IntPtr.Zero&&!Host.exiting){SetHost(home);Shape();Draw();}
  }finally{ending=false;}
 }
 // While pulling from the shelf show a miniature at the grab point. Only
 // the final button-up commits a new home. Capture loss rolls back the pull.
 public void PullTo(Point p){
  if(!CanFly||!stash||Image==null)return;
  if(!pulling){if(!flying){CancelZoom();home=View;}BeginFlight(Small(p,112));pulling=true;}
  var r=Small(p,112);r.Y=p.Y-r.Height*.28;if(view!=r)MoveFlight(r);
 }
 public void CancelPull(){if(pulling)EndFlight();}
 public void CheckRelease(){
  if(!Host.testing)return;var a=Win.Area(Win.At(View.TopLeft));SetRect(a.Left+160,a.Top+170,240);
  for(int i=0;i<3;i++){
   old=View;start=new Point(old.X+40,old.Y+16);pressed=true;resize=i==2;Follow(start,DragStep,DragEnd,CancelMove);
   var last=start+new Vector(24,18);TestSample(true,last);var expected=View;
   if(i==1)AbortFollow();else TestSample(false,last+new Vector(170,190));
   TestSample(true,last+new Vector(200,220));if(pressed||moving||Following||Host.island.target||(View.TopLeft-expected.TopLeft).Length>1.5||Math.Abs(View.Width-expected.Width)>1.5)throw new Exception("stale clip gesture");
  }
  old=View;start=old.TopLeft+new Vector(35,17);pressed=true;Follow(start,DragStep,DragEnd,CancelMove);var p=Mid(Host.island.visual);TestSample(true,p);TestSample(false,p);if(!stash||IsVisible)throw new Exception("drag to stash");Restore(null);if((old.TopLeft-View.TopLeft).Length>1.5)throw new Exception("home lost");Resident.Log("clip fallback / cancel / resize / drag home OK");
 }
 public void Stash(){StashAt(null);}
 void StashAt(Rect? original){
  if(stash||Image==null)return;EndPeek();AbortFollow();CancelZoom();
  Rect start=View;if(!flying)home=original??start;
  if(foldLayer!=null){ReverseFold(true);Host.island.FoldForClip();return;}
  stash=true;Host.island.FoldForClip();
  if(CanFly&&IsVisible){BeginFlight(start);Fly(Small(Host.island.ClipOrigin(this),26));}
  else{EndFlight();Sync();if(original.HasValue){SetHost(home);Shape();}}Host.island.Draw();
 }
 public void Restore(Point? p){
  if(Image==null)return;Host.packed.Remove(this);bool was=stash;
  if(was&&CanFly&&Host.island.open)Host.island.FoldForClip();
  var origin=Host.island.ClipOrigin(this);
  if(!flying){CancelZoom();home=View;}
  if(p.HasValue)home=DropRect(p.Value);
  if(was&&CanFly&&foldLayer!=null&&!p.HasValue&&flightStart==home){ReverseFold(false);return;}
  if(was&&CanFly){
   Rect? pickup=p.HasValue&&pulling?(Rect?)view:null;
   if(!Unfold(origin,pickup)){
    var start=flying?view:Small(origin,54);stash=false;BeginFlight(start);Fly(home);
   }
  }
  else{stash=false;EndFlight();pocketFrame=null;if(p.HasValue){SetHost(home);Shape();}}
  Sync();Raise();Host.island.Draw();
 }
 public void Remove(){if(!Host.clips.Remove(this))return;Host.packed.Remove(this);AbortFollow();if(flying)StopFlight();var c=Host.clips.FirstOrDefault(v=>v.src==src);if(c!=null&&lease!=null){c.lease=lease;lease=null;}Close();Image=null;Host.island.Refresh();}
 public object Export(){EndPeek();EndFlight();CancelZoom();return new{name=Name,stash=stash,packed=Host.packed.Contains(this),clean=clean,alpha=Opacity,live=Valid(),hwnd=src.ToInt64(),pid=pid,tid=tid,box=new[]{sw,sh},area=new[]{crop.l,crop.t,crop.W,crop.H},pos=new[]{Win.Px(View.Left),Win.Px(View.Top),Win.Px(View.Width)},image=Convert.ToBase64String(Win.Png(Image))};}
 public void Advanced(string k){Host.Engine(k,this);}
 void Output(string op){EndPeek();if(src!=IntPtr.Zero||op=="ocr"){Advanced(op);return;}
  try{if(op=="copyImage"){Clipboard.SetImage(Image);Host.Notify("已复制图片");}else{var d=new Microsoft.Win32.SaveFileDialog{Filter="PNG 图片|*.png",FileName="FloatSpace-"+Resident.Now+".png"};if(d.ShowDialog()==true)File.WriteAllBytes(d.FileName,Win.Png(Image));}}catch{Host.Notify("图片保存失败");}}
 public void Menu(){if(flying&&stash)return;EndPeek();EndFlight();CancelZoom();var menu=new ContextMenu{Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint,FontSize=13,Padding=new Thickness(4),MaxHeight=Win.Area(Win.At(Win.Mouse)).Height-32};
  Action<string,Action> item=(name,fn)=>{var m=new MenuItem{Header=name,Padding=new Thickness(9,6,9,6)};m.Click+=delegate{fn();};menu.Items.Add(m);};
  if(CanReconnect)item("恢复原窗口画面",delegate{Reconnect();});
  if(src!=IntPtr.Zero){if(Host.Yes("keepRunning")&&Host.Yes("videoMode"))item(lease!=null?"找回窗口":"后台看",delegate{if(lease!=null)Return();else Park(true);});item("回到源窗口",delegate{Return();});item("留一帧",()=>Advanced("keep"));item("定格画面",()=>Advanced("freeze"));item("文字出现时提醒",()=>Advanced("watch"));item("从这里再剪一块",()=>Advanced("another"));item("调整选区",()=>Advanced("adjust"));}
  item(stash?"恢复悬浮":"收进灵动岛",delegate{if(stash)Restore(null);else Stash();});item(clean?"退出沉浸":"沉浸模式",Clean);item("鼠标穿透画面",()=>Advanced("through"));
  if(F.Screen.AllScreens.Length>1)item("移到下一屏",delegate{var screens=F.Screen.AllScreens;var a=Win.Area(screens[(Array.IndexOf(screens,Win.At(Mid(View)))+1)%screens.Length]);SetRect(a.Left+20,a.Top+72,View.Width);});
  if(!stash)item("键盘微调与快捷键",EditKeys);item("复制图片",()=>Output("copyImage"));item("另存为 PNG",()=>Output("saveImage"));item("提取文字",()=>Output("ocr"));item("重命名",()=>Advanced("rename"));item("更换来源",()=>Advanced("recut"));item("移到画布",()=>Advanced("toBoard"));item("移除片段",Remove);menu.IsOpen=true;}
 protected override void Paint(double w,double h){if(Image==null)return;var r=View;if(AllowsTransparency){double radius=(clean?12:17)*Scale;dc.PushClip(new RectangleGeometry(new Rect(0,0,r.Width,r.Height),radius,radius));dc.DrawRectangle(White,null,new Rect(0,0,r.Width,r.Height));}if(flying){dc.PushTransform(new ScaleTransform(r.Width/home.Width,r.Height/home.Height));PaintCard(home.Width,home.Height);dc.Pop();}else PaintCard(r.Width,r.Height);if(AllowsTransparency)dc.Pop();}
 void PaintCard(double w,double h){
  if(thumb==IntPtr.Zero)dc.DrawImage(Image,new Rect(0,Bar,w,Math.Max(1,h-Bar)));
  if(!clean){R(0,0,AllowsTransparency?w:Math.Max(w,Width),39,0,White);Icon(0xE8B9,21,20,14,B("#3967DD"));if(w>177){dc.PushClip(new RectangleGeometry(new Rect(36,0,w-173,39)));Glyph(Name,36,19,13,Dark,true);dc.Pop();}
   if(w>=164)Glyph(Resident.Now-zoomAt<750?Math.Round(zoom*100)+"%":State,w-98,20,11,src==IntPtr.Zero?Grey:B("#008162"),false,TextAlignment.Right);
   if(CanReconnect)Icon(0xE768,w-85,20,13,B("#095DC9"));else if(src!=IntPtr.Zero)Icon(0xE769,w-85,20,12,Dark);Icon(0xE740,w-53,20,13,Grey);Icon(0xE712,w-21,20,16,Dark);}
  else if(IsMouseOver&&thumb==IntPtr.Zero){R(w-76,6,70,28,14,B("#DD191C21"));Icon(0xE73F,w-54,20,14,White);Icon(0xE712,w-22,20,15,White);}
 }
}
