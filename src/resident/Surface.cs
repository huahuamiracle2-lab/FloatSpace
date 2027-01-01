using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.IO;
using F=System.Windows.Forms;
static class Win {
 [StructLayout(LayoutKind.Sequential)] public struct Box {
  public int l,t,r,b;
  public Box(int x,int y,int w,int h){l=x;t=y;r=x+w;b=y+h;}
  public int W{get{return r-l;}}public int H{get{return b-t;}}
  public Rect Dip{get{return new Rect(l/S,t/S,W/S,H/S);}}
 }
 [StructLayout(LayoutKind.Sequential)] public struct Props {public int flags;public Box dest,src;public byte alpha;public int visible,client;}
 public static Box Frame(IntPtr h){Box b;if(DwmGetWindowAttribute(h,9,out b,16)!=0)GetWindowRect(h,out b);return b;}
 public static double S=1;
 public static int Px(double x){return (int)Math.Round(x*S);}
 public static Point Mouse {get{var p=F.Cursor.Position;return new Point(p.X/S,p.Y/S);}}
 public static Rect Area(F.Screen s){var r=s.WorkingArea;return new Rect(r.X/S,r.Y/S,r.Width/S,r.Height/S);}
 public static F.Screen At(Point p){return F.Screen.FromPoint(new System.Drawing.Point(Px(p.X),Px(p.Y)));}
 public static double Limit(double a,double l,double h){return Math.Max(l,Math.Min(h,a));}
 public static Rect Bound(Rect b,Rect a,double pad){return new Rect(Limit(b.X,a.Left+pad,a.Right-b.Width-pad),Limit(b.Y,a.Top+pad,a.Bottom-b.Height-pad),b.Width,b.Height);}
 public static BitmapSource Load(byte[] data,int limit=0){using(var s=new MemoryStream(data)){
  var i=new BitmapImage();i.BeginInit();i.CacheOption=BitmapCacheOption.OnLoad;if(limit>0)i.DecodePixelWidth=limit;i.StreamSource=s;i.EndInit();i.Freeze();return i;}}
 public static byte[] Png(BitmapSource img){var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(img));using(var s=new MemoryStream()){e.Save(s);return s.ToArray();}}
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] public static extern int GetWindowLongW(IntPtr h,int key);
 [DllImport("user32.dll")] public static extern int SetWindowLongW(IntPtr h,int key,int val);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr z,int x,int y,int w,int ht,int flags);
 [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,int mod,int key);
 [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out Box b);
 [DllImport("user32.dll")] public static extern IntPtr GetTopWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h,int i);
 [DllImport("user32.dll")] public static extern int GetWindowTextW(IntPtr h,[Out,MarshalAs(UnmanagedType.LPWStr)]System.Text.StringBuilder text,int n);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h,int i);
 [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
 [DllImport("gdi32.dll")] public static extern IntPtr CreateRoundRectRgn(int l,int t,int r,int b,int w,int h);
 [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr g);
 [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h,int a,out Box b,int size);
 [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h,int a,out int b,int size);
 [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr src,out IntPtr thumb);
 [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
 [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(IntPtr thumb,out System.Drawing.Size size);
 [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb,ref Props p);
}
abstract class Surface:Window {
 public IntPtr H;public Resident Host;protected CanvasInk ink;
 protected bool interactive;
 public Surface(Resident r,bool transparent=true,bool input=false){
  Host=r;interactive=input;Title="FloatSpace";ShowInTaskbar=false;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
  AllowsTransparency=transparent;Background=transparent?null:Brushes.Black;ShowActivated=input;Topmost=true;
  WindowStartupLocation=WindowStartupLocation.Manual;SizeToContent=SizeToContent.Manual;
  Content=ink=new CanvasInk(this);Width=Height=1;Left=Top=0;UseLayoutRounding=true;
  // Coalesce high-rate mouse packets. Poll the newest physical location once
  // per composition tick, but a release still terminates the gesture immediately.
  MouseMove+=delegate{if(Following&&!Host.testing&&!Held())CheckUp();};
  releaseCheck.Tick+=delegate{CheckUp();};LostMouseCapture+=delegate{CaptureLost();};
  IsVisibleChanged+=delegate{if(!IsVisible)AbortFollow();};Closed+=delegate{EndFollow();};
  SourceInitialized+=delegate{H=new WindowInteropHelper(this).Handle;int ex=Win.GetWindowLongW(H,-20);Win.SetWindowLongW(H,-20,ex|128|(interactive?0:0x8000000));
   HwndSource.FromHwnd(H).AddHook(Method);};
 }
 protected virtual IntPtr Method(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){if(msg==31&&Following)AbortFollow();if(msg==33&&!interactive){handled=true;return (IntPtr)3;}return IntPtr.Zero;}
 // Only inspect the physical primary button while one of our own drags is active.
 // Windows can stop posting button messages to non-activating windows when the
 // pointer crosses a process boundary. The queue's mouse state is stale then.
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")]static extern int GetMessagePos();
 Action<Point> tracking;Action<Point> release;Action abandon;
 int primary;Point lastHeld;bool hasMoved,stepping;int gesture;
 readonly System.Windows.Threading.DispatcherTimer releaseCheck=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(12)};
 bool Held(){return (GetAsyncKeyState(primary)&0x8000)!=0;}
 protected bool Following{get{return tracking!=null;}}
 protected void Follow(Point origin,Action<Point> step,Action<Point> end,Action cancel){
  EndFollow();primary=F.SystemInformation.MouseButtonsSwapped?2:1;
  tracking=step;release=end;abandon=cancel;lastHeld=origin;hasMoved=false;
  CompositionTarget.Rendering+=FollowFrame;releaseCheck.Start();
 }
 protected void EndFollow(){gesture++;tracking=null;release=null;abandon=null;releaseCheck.Stop();CompositionTarget.Rendering-=FollowFrame;}
 protected void AbortFollow(){if(!Following)return;var cancel=abandon;EndFollow();if(IsMouseCaptured)ReleaseMouseCapture();cancel();}
 void CompleteFollow(Point pt){if(!Following)return;var done=release;EndFollow();done(pt);}
 void CheckUp(){if(!Following)return;if(!IsVisible){AbortFollow();return;}if(!Held())Sample(false,Win.Mouse);}
 protected void TestSample(bool held,Point pt){if(Host.testing)Sample(held,pt);}
 void Sample(bool held,Point pt){
  if(!Following||stepping)return;
  if(!held){
   // A missed button-up cannot turn into a new drag or a click off the control.
   if(!hasMoved&&(pt-lastHeld).Length>5){AbortFollow();return;}
   CompleteFollow(lastHeld);return;
  }
  if((pt-lastHeld).LengthSquared>0)hasMoved=true;lastHeld=pt;stepping=true;try{tracking(pt);}finally{stepping=false;}
 }
 void FollowFrame(object sender,EventArgs e){if(!Following)return;
  if(!IsVisible){AbortFollow();return;}if(Host.testing)return;var pt=Win.Mouse;Sample(Held(),pt);
 }
 void CaptureLost(){if(!Following)return;int id=gesture;
  Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(delegate{
   if(!Following||id!=gesture||IsMouseCaptured)return;
   if(!Held()&&hasMoved)CompleteFollow(lastHeld);else AbortFollow();
  }));
 }
 protected void ReleaseHere(){if(!Following)return;
  // GetMessagePos is latched when the message is posted, even if the UI thread
  // handles it after the pointer has already travelled further.
  int packed=GetMessagePos();var point=new Point((short)(packed&65535)/Win.S,(short)(packed>>16)/Win.S);
  CompleteFollow(point);
 }
 public bool RejectsActivation(){bool handled=false;return (Win.GetWindowLongW(H,-20)&0x8000000)!=0&&Method(H,33,IntPtr.Zero,IntPtr.Zero,ref handled)==(IntPtr)3&&handled;}
 public void Place(Rect b){Left=b.X;Top=b.Y;Width=b.Width;Height=b.Height;}
 public void Draw(){ink.InvalidateVisual();}
 public class CanvasInk:FrameworkElement {
  Surface owner;public CanvasInk(Surface w){owner=w;}
  protected override void OnRender(DrawingContext dc){base.OnRender(dc);owner.dc=dc;owner.Paint(RenderSize.Width,RenderSize.Height);owner.dc=null;}
 }
 protected abstract void Paint(double w,double h);
 protected DrawingContext dc;
 static Dictionary<string,Brush> palette=new Dictionary<string,Brush>();
 protected static readonly Brush White=Brushes.White, Dark=B("#20232B"), Grey=B("#737984"), Green=B("#82F2CC");
 protected static Brush B(string hex){Brush b;if(palette.TryGetValue(hex,out b))return b;var r=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));r.Freeze();if(palette.Count<200)palette.Add(hex,r);return r;}
 static readonly FontFamily Family=new FontFamily("Segoe UI, Microsoft YaHei UI");
 static readonly Typeface Normal=new Typeface(Family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal), Bold=new Typeface(Family,FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
 static readonly Typeface Symbols=new Typeface("Segoe Fluent Icons");
 readonly Dictionary<Tuple<string,double,Brush,bool,TextAlignment,bool>,DrawingGroup> labels=new Dictionary<Tuple<string,double,Brush,bool,TextAlignment,bool>,DrawingGroup>();
 protected void Glyph(string text,double x,double y,double size,Brush color,bool bold=false,TextAlignment align=TextAlignment.Left,bool symbol=false){
  if(String.IsNullOrEmpty(text))return;
  var k=Tuple.Create(text,size,color,bold,align,symbol);DrawingGroup drawing;
  if(!labels.TryGetValue(k,out drawing)){
   var f=new FormattedText(text.Replace('\n',' ').Replace('\r',' '),CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,symbol?Symbols:bold?Bold:Normal,size,color,Win.S);
   drawing=new DrawingGroup();using(var layer=drawing.Open()){layer.DrawText(f,new Point(align==TextAlignment.Right?-f.Width:align==TextAlignment.Center?-f.Width*.5:0,-f.Height*.5));}
   drawing.Freeze();if(labels.Count>=512)labels.Clear();labels[k]=drawing;
  }
  dc.PushTransform(new TranslateTransform(x,y));dc.DrawDrawing(drawing);dc.Pop();
 }
 protected void T(string s,double x,double center,double w,double size,Brush c,bool bold=false,TextAlignment align=TextAlignment.Left,bool icon=false){
  if(w<2||String.IsNullOrEmpty(s))return;
  var f=new FormattedText(s.Replace('\n',' ').Replace('\r',' '),CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,icon?Symbols:bold?Bold:Normal,size,c,Win.S);
  f.MaxTextWidth=w;f.MaxLineCount=1;f.Trimming=TextTrimming.CharacterEllipsis;f.TextAlignment=align;dc.DrawText(f,new Point(x,center-f.Height/2));
 }
 protected new void Icon(int code,double x,double y,double size,Brush c){Glyph(((char)code).ToString(),x,y,size,c,false,TextAlignment.Center,true);}
 protected void R(double x,double y,double w,double h,double rad,Brush b){if(w>0&&h>0)dc.DrawRoundedRectangle(b,null,new Rect(x,y,w,h),rad,rad);}
 protected void Pic(BitmapSource img,Rect dest,double radius){if(img==null)return;dc.PushClip(new RectangleGeometry(dest,radius,radius));double z=Math.Max(dest.Width/img.PixelWidth,dest.Height/img.PixelHeight),w=img.PixelWidth*z,h=img.PixelHeight*z;dc.DrawImage(img,new Rect(dest.X+(dest.Width-w)/2,dest.Y+(dest.Height-h)/2,w,h));dc.Pop();}
 public void SavePreview(string file){UpdateLayout();var img=new RenderTargetBitmap((int)Math.Ceiling(ActualWidth*1.25),(int)Math.Ceiling(ActualHeight*1.25),120,120,PixelFormats.Pbgra32);img.Render(ink);File.WriteAllBytes(file,Win.Png(img));}
}
