using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

// A strip of texture bends toward the island. Along the travel axis the
// leading edge arrives first. Across it the two sides ease in independently.
// There is one continuous mesh, including the title bar and the corner mask.
sealed class FoldMesh {
 const int N=64;
 readonly bool across;
 readonly double distance,sign,span,length,shift;
 readonly Point from,dock;
 readonly Rect pickup;
 readonly MeshGeometry3D mesh=new MeshGeometry3D();
 readonly ModelVisual3D plane=new ModelVisual3D();
 public readonly Rect area;
 public readonly Viewport3D viewport;
 public readonly int Direction;
 // Warm WPF 3D on an STA worker, without creating a window or sampling the screen.
 public static void Warm(){
  var thread=new System.Threading.Thread(delegate(){
   try{
    var test=new FoldMesh(new Rect(8,15,44,28),new Point(40,0),"top",new DrawingBrush(new GeometryDrawing(Brushes.White,null,new RectangleGeometry(new Rect(0,0,44,28),3,3))));
    test.viewport.Measure(test.area.Size);test.viewport.Arrange(new Rect(test.area.Size));test.viewport.UpdateLayout();test.At(.24);
    var img=new RenderTargetBitmap(82,64,96,96,PixelFormats.Pbgra32);img.Render(test.viewport);
   }catch{}finally{System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();}
  });
  thread.IsBackground=true;thread.SetApartmentState(System.Threading.ApartmentState.STA);thread.Start();
 }
 public FoldMesh(Rect start,Point end,string edge,Brush brush,Rect? held=null){
  pickup=held??Rect.Empty;
  from=new Point(start.X+start.Width/2,start.Y+start.Height/2);dock=end;
  double dx=Math.Abs(from.X-dock.X),dy=Math.Abs(from.Y-dock.Y);
  // Prefer the real edge when there is room. A window already against the
  // same edge travels lengthwise, avoiding a fold back through itself.
  across=dx>dy;
  if((edge=="top"||edge=="bottom")&&dy>start.Height*.52&&dy>dx*.46)across=false;
  if((edge=="left"||edge=="right")&&dx>start.Width*.52&&dx>dy*.46)across=true;
  distance=across?dx:dy;length=across?start.Width:start.Height;span=across?start.Height:start.Width;
  sign=(across?from.X-dock.X:from.Y-dock.Y)>=0?1:-1;
  Direction=(int)sign*(across?2:1);shift=across?from.Y-dock.Y:from.X-dock.X;
  var box=Rect.Union(start,pickup.IsEmpty?new Rect(end.X-16,end.Y-16,32,32):pickup);box.Inflate(4,4);
  area=new Rect(Math.Floor(box.X),Math.Floor(box.Y),Math.Ceiling(box.Width)+2,Math.Ceiling(box.Height)+2);
  if(area.Width*area.Height>6200000||area.Width>5120||area.Height>5120)throw new InvalidOperationException("flight exceeds viewport");
  viewport=new Viewport3D{IsHitTestVisible=false,Width=area.Width,Height=area.Height,ClipToBounds=true,
   Camera=new OrthographicCamera(new Point3D(area.Width*.5,-area.Height*.5,5),new Vector3D(0,0,-1),new Vector3D(0,1,0),area.Width){NearPlaneDistance=.1,FarPlaneDistance=12}};
  var uv=new PointCollection(2*(N+1));var indices=new Int32Collection(N*6);
  for(int i=0;i<=N;i++){
   double u=sign>0?i/(double)N:1-i/(double)N;
   uv.Add(across?new Point(u,0):new Point(0,u));uv.Add(across?new Point(u,1):new Point(1,u));
   if(i==N)break;int j=i*2;
   indices.Add(j);indices.Add(j+2);indices.Add(j+1);indices.Add(j+1);indices.Add(j+2);indices.Add(j+3);
  }
  uv.Freeze();indices.Freeze();mesh.TextureCoordinates=uv;mesh.TriangleIndices=indices;
  if(brush.IsFrozen)brush=brush.Clone();
  RenderOptions.SetCachingHint(brush,CachingHint.Cache);
  RenderOptions.SetCacheInvalidationThresholdMinimum(brush,.09);RenderOptions.SetCacheInvalidationThresholdMaximum(brush,1.5);
  RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.Linear);brush.Freeze();
  viewport.Children.Add(new ModelVisual3D{Content=new AmbientLight(Colors.White)});
  var material=new DiffuseMaterial(brush);material.Freeze();
  plane.Content=new GeometryModel3D(mesh,material){BackMaterial=material};viewport.Children.Add(plane);
  At(0);
 }
 public static double Smooth(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
 public Point Vertex(double s,double side,double t){
  double d=Smooth(s);
  double run=Smooth((t-.18*s)/(.695+.125*s));
  double bend=Smooth((t-.24*d)/(.64+.12*d));
  double squeeze=Smooth((t-.365*d)/.59);
  // The cursor can be inside the new card when a dragged preview is
  // dropped. Limit the lead in that case so that strips cannot turn over.
  double depth=distance+length*(s-.5);
  double z=depth*(1-(depth>=0?run:Smooth(t)));
  double v=shift*(1-bend)+side*.5*(span+(Math.Min(22,span*.12)-span)*squeeze);
  var pos=across?new Point(dock.X+sign*z,dock.Y+v):new Point(dock.X+v,dock.Y+sign*z);
  if(!pickup.IsEmpty){
   // Blend into the exact rectangle under the pointer, at full opacity.
   double u=sign>0?s:1-s,f=(side+1)*.5;
   var begin=new Point(pickup.X+(across?u:f)*pickup.Width,pickup.Y+(across?f:u)*pickup.Height);
   double w=Smooth((t-.24)/.76);
   pos+= (begin-pos)*w;
  }
  return pos;
 }
 public void At(double t){
  var table=new Point3DCollection(2*(N+1));
  for(int i=0;i<=N;i++)for(int sign=-1;sign<=1;sign+=2){
   Point p=Vertex(i/(double)N,sign,t);table.Add(new Point3D(p.X-area.Left,area.Top-p.Y,0));
  }
  table.Freeze();mesh.Positions=table;
  viewport.Opacity=pickup.IsEmpty?1-Smooth((t-.82)/.155):1;
 }
}

sealed class FoldLayer:Window {
 static FoldLayer ready;
 const int baseWidth=960,baseHeight=752;
 readonly System.Windows.Threading.DispatcherTimer shrink=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
 public FoldMesh sheet;
 IntPtr handle;
 FoldLayer(){
  Title="FloatSpace";ShowInTaskbar=false;ShowActivated=false;
  WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
  Background=null;Opacity=0;Focusable=false;IsHitTestVisible=false;
  WindowStartupLocation=WindowStartupLocation.Manual;Left=-30000;Top=-30000;Width=baseWidth;Height=baseHeight;
  shrink.Tick+=delegate{shrink.Stop();if(this==ready&&(ActualWidth>baseWidth+1||ActualHeight>baseHeight+1))Win.SetWindowPos(handle,IntPtr.Zero,-30000,-30000,Win.Px(baseWidth),Win.Px(baseHeight),0x214);};
  SourceInitialized+=delegate{handle=new WindowInteropHelper(this).Handle;Win.SetWindowLongW(handle,-20,Win.GetWindowLongW(handle,-20)|0x080000A0);};
 }
 // Reuse an input-transparent host with a preallocated composition surface.
 // The compositor can allocate it before the user's first double-click.
 public static void Prime(bool top){
  if(ready!=null)return;
  try{var w=new FoldLayer{Topmost=top};w.Show();ready=w;}catch{}
 }
 public static FoldLayer Borrow(FoldMesh surface,bool top,double opacity){
  var w=ready;ready=null;
  if(w==null){w=new FoldLayer();w.Show();}
  var a=surface.area;w.shrink.Stop();
  try{
   w.sheet=surface;w.Topmost=top;
   surface.viewport.HorizontalAlignment=HorizontalAlignment.Left;surface.viewport.VerticalAlignment=VerticalAlignment.Top;
   bool fits=w.ActualWidth>=a.Width&&w.ActualHeight>=a.Height;
   if(!Win.SetWindowPos(w.handle,top?(IntPtr)(-1):IntPtr.Zero,Win.Px(a.X),Win.Px(a.Y),Win.Px(Math.Max(baseWidth,a.Width+1)),Win.Px(Math.Max(baseHeight,a.Height+1)),fits?0x211:0x210))throw new InvalidOperationException("flight placement");
   w.Content=surface.viewport;w.Opacity=opacity;w.UpdateLayout();return w;
  }catch{w.Recycle();throw;}
 }
 public void Recycle(){
  Content=null;sheet=null;
  if(ready!=null||Application.Current.Dispatcher.HasShutdownStarted){Close();return;}
  Opacity=0;Win.SetWindowPos(handle,IntPtr.Zero,-30000,-30000,0,0,0x215);ready=this;shrink.Start();
 }
}
partial class Clip {
 FoldLayer foldLayer;
 double phase,phaseStart;
 bool masked,received,primed;
 BitmapSource pocketFrame;
 public bool Masked{get{return masked;}}
 public double FoldProgress{get{return phase;}}
 public bool IsBending{get{return foldLayer!=null;}}
 // DWM thumbnails are rectangular. Use the visible part of our own window
 // once, before masking. If another HWND covers it use our stored crop. No
 // desktop image is persisted or sent to any other process.
 Brush FoldTexture(Rect source,bool restoring=false){
  double w=source.Width,h=source.Height;
  var art=restoring?pocketFrame??Image:Image;
  // A hidden DWM thumbnail cannot be read. Reuse the same clip texture
  // that flew into the island. Do not sample the desktop on restoration.
  if(!restoring&&thumb!=IntPtr.Zero&&!Host.testing&&Opacity>.99&&IsVisible){
   try{
    var box=new Win.Box(Win.Px(source.X),Win.Px(source.Y+Header),Win.Px(w),Win.Px(h-Header));
    if(box.W>=5&&box.H>=5&&Uncovered(box))art=Picker.Snap(box);
   }catch{art=Image;}
  }
  if(!restoring)pocketFrame=art==Image?null:art;
  var v=new DrawingGroup();using(var brush=v.Open()){
   var saved=dc;dc=brush;
   try{
    double r=(clean?12:17)*Scale;
    brush.PushClip(new RectangleGeometry(new Rect(0,0,w,h),r,r));
    brush.DrawRectangle(White,null,new Rect(0,0,w,h));
    brush.DrawImage(art,new Rect(0,Header,w,Math.Max(1,h-Header)));
    if(!clean){brush.PushClip(new RectangleGeometry(new Rect(0,0,w,Header)));brush.PushTransform(new ScaleTransform(Scale,Scale));PaintCard(w/Scale,h/Scale);brush.Pop();brush.Pop();}
    brush.Pop();
   }finally{dc=saved;}
  }
  return new DrawingBrush(v){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,w,h),Stretch=Stretch.Fill};
 }
 bool Uncovered(Win.Box region){
  if(!Win.Area(Win.At(Mid(View))).Contains(region.Dip))return false;
  int visited=0;
  for(IntPtr h=Win.GetTopWindow(IntPtr.Zero);h!=IntPtr.Zero&&visited++<512;h=Win.GetWindow(h,2)){
   if(h==H)return true;
   if(!Win.IsWindowVisible(h)||Win.IsIconic(h))continue;
   if(h==Host.island.H){var footprint=Host.island.visual;footprint.Inflate(14,14);if(!footprint.IntersectsWith(region.Dip))continue;}
   int hidden;if(Win.DwmGetWindowAttribute(h,14,out hidden,4)==0&&hidden!=0)continue;
   Win.Box r;if(Win.GetWindowRect(h,out r)&&r.l<region.r&&r.r>region.l&&r.t<region.b&&r.b>region.t)return false;
  }
  return false;
 }
 bool StartFold(bool outwards=false,Rect? pickup=null){
  if(flightStart.Width<60||flightStart.Height<28||H==IntPtr.Zero)return false;
  try {
   var watch=Host.testing?Stopwatch.StartNew():null;
   var texture=FoldTexture(flightStart,outwards);long tex=watch==null?0:watch.ElapsedMilliseconds;
   var sheet=new FoldMesh(flightStart,Mid(flightEnd),Host.Str("edge","top"),texture,pickup);
   if(outwards)sheet.At(pickup.HasValue?1:.975);
   long created=watch==null?0:watch.ElapsedMilliseconds;
   foldLayer=FoldLayer.Borrow(sheet,Host.Yes("top"),Host.testing?0:Opacity);
   if(Host.testing&&(foldLayer.ActualWidth+1<sheet.area.Width||foldLayer.ActualHeight+1<sheet.area.Height))throw new InvalidOperationException("unexpected area "+foldLayer.RenderSize);
   if(Host.Yes("top"))Win.SetWindowPos(Host.island.H,(IntPtr)(-1),0,0,0,0,19);
   primed=masked=false;phase=phaseStart=outwards?(pickup.HasValue?1:.975):0;received=false;
   if(Host.testing)Resident.Log("mesh "+sheet.Direction+" "+sheet.area.Size+" texture "+tex+" geometry "+(created-tex)+" window "+(watch.ElapsedMilliseconds-created));return true;
  }catch(Exception e){if(Host.testing)Resident.Log("mesh fallback "+e.Message);ReleaseFold();return false;}
 }
 // The mesh always runs between the true destination and the island.
 // Only its clock changes direction, even if the old trip already ended.
 bool Unfold(Point origin,Rect? pickup){
  if(foldLayer!=null||home.IsEmpty||home.Width<60||home.Height<28)return false;
  var previous=View;
  if(H==IntPtr.Zero)new WindowInteropHelper(this).EnsureHandle();
  flightStart=home;flightEnd=pickup??Small(origin,26);
  view=home;
  if(!StartFold(true,pickup)){view=previous;return false;}
  primed=true;
  if(!ReadyToFold()){view=previous;return false;}
  pulling=false;flying=true;stash=false;
  CompositionTarget.Rendering-=FlightTick;
  SetHost(home);
  duration=pickup.HasValue?294:340+Math.Min(72,(Mid(flightEnd)-Mid(home)).Length*.084);
  view=flightEnd;
  Host.island.LookAtClip(Mid(home));
  clock.Restart();ArmFlightLimit();CompositionTarget.Rendering+=FlightTick;
  if(Host.testing)Resident.Log(pickup.HasValue?"drag unfold":"dock unfold");
  return true;
 }
 void ReleaseFold(){
  if(foldLayer!=null){var w=foldLayer;foldLayer=null;w.Recycle();}
  if(masked){masked=false;oldW=0;}
 }
 void ReverseFold(bool into){
  stash=into;phaseStart=phase;clock.Restart();ArmFlightLimit();received=false;
  if(into)HideOriginal();
  if(!into)Host.island.LookAtClip(Mid(home));Host.island.Draw();
 }
 // Allow the first composed mesh to cover the source before blanking the
 // original region. This avoids an empty frame on a cold compositor.
 bool ReadyToFold(){
  if(masked||!stash&&phase<.09&&primed)return true;
  if(!primed){primed=true;clock.Restart();return false;}
  HideOriginal();return true;
 }
 // A zero-size window region alone can leave a stale compositor thumbnail.
 // Hide the real HWND and its DWM visual as a single handoff, without
 // touching the captured application. The same thumbnail survives the trip.
 void HideOriginal(){
  if(masked)return;
  masked=true;
  if(thumb!=IntPtr.Zero){
   var hidden=new Win.Props{flags=8,visible=0};
   Win.DwmUpdateThumbnailProperties(thumb,ref hidden);
  }
  if(IsVisible)Hide();
 }
 void RevealOriginal(){
  if(stash||Host.exiting||Host.locked||Host.away||Host.advanced||Host.picker!=null)return;
  masked=false;oldW=0;SetHost(home);Shape();
  if(!IsVisible){Show();Raise();}
  if(src!=IntPtr.Zero&&thumb==IntPtr.Zero&&!mini)Sync();
  Draw();
 }
 void AdvanceFold(){
  double p=FoldMesh.Smooth(phase);
  var a=flightStart;var b=flightEnd;
  view=new Rect(a.X+(b.X-a.X)*p,a.Y+(b.Y-a.Y)*p,a.Width+(b.Width-a.Width)*p,a.Height+(b.Height-a.Height)*p);
  foldLayer.sheet.At(phase);
  if(Host.testing&&phase>.1&&phase<.96&&(IsVisible||Win.IsWindowVisible(H)||!masked))throw new Exception("original visible under mesh");
  if(Host.testing&&phase<.15){
   var screen=foldLayer.sheet.viewport.PointToScreen(new Point());
   var area=foldLayer.sheet.area;
   if(Math.Abs(screen.X-Win.Px(area.X))>2||Math.Abs(screen.Y-Win.Px(area.Y))>2)throw new Exception("mesh origin "+screen+" vs "+area);
  }
  if(!stash&&phase<.09&&foldLayer!=null){
   // Bring the real surface back under the last few pixels of animation.
   // Smoothly hand video back to DWM, keeping its original handle.
   if(masked){
    RevealOriginal();
   }
   view=home;foldLayer.sheet.viewport.Opacity=FoldMesh.Smooth(phase/.09);
  }
  if(stash&&!received&&phase>.78){Host.island.ReceiveClip();received=true;}
 }
 public void TestFoldMesh(){
  if(!Host.testing)return;
  var sample=new Rect(65,210,290,190);
  // Use a built-in test card so the preview never contains desktop pixels.
  Name="专注记录";clean=false;
  var chart=new DrawingVisual();
  using(var g=chart.RenderOpen()){
   var saved=dc;dc=g;
   try{
    R(0,0,290,151,0,B("#F4F6FC"));T("本周专注",19,23,108,12,B("#415571"),true);
    T("12 小时 36 分",132,23,137,14,B("#1B3050"),true,TextAlignment.Right);
    double[] amount={.45,.82,.51,.61,.93,.37,.26};
    for(int k=0;k<7;k++){
     double h=amount[k]*72,x=20+k*36.5;
     R(x,42,23,72,7,B("#E3E9F5"));R(x,114-h,23,h,7,k==4?B("#5E63E6"):B("#85A7F6"));
     T("一二三四五六日".Substring(k,1),x,131,23,11,B("#52617A"),false,TextAlignment.Center);
    }
   }finally{dc=saved;}
  }
  var pixels=new RenderTargetBitmap(580,302,192,192,PixelFormats.Pbgra32);pixels.Render(chart);pixels.Freeze();Image=pixels;
  var texture=FoldTexture(sample);

  var directions=new[]{"top","right","bottom","left","free"};
  var ends=new[]{new Point(505,19),new Point(640,80),new Point(372,432),new Point(15,110),new Point(367,308)};
  for(int j=0;j<ends.Length;j++){
   var surface=new FoldMesh(sample,ends[j],directions[j],texture);
   var area=surface.area;
   var board=new Canvas{Width=660,Height=450};
   Canvas.SetLeft(surface.viewport,area.Left);Canvas.SetTop(surface.viewport,area.Top);
   board.Children.Add(surface.viewport);
   var c=new DrawingVisual();
   var carrier=new Image{Width=660,Height=450};
   using(var dc=c.RenderOpen()){
    var bg=new LinearGradientBrush(Color.FromRgb(214,229,250),Color.FromRgb(251,241,238),35);
    dc.DrawRectangle(bg,null,new Rect(0,0,660,450));
   }
   var back=new RenderTargetBitmap(660,450,96,96,PixelFormats.Pbgra32);back.Render(c);carrier.Source=back;board.Children.Insert(0,carrier);
   var pill=new System.Windows.Shapes.Path{Data=Geometry.Parse("M-12 0 H162 Q150 0 150 12 V19 Q150 38 131 38 H19 Q0 38 0 19 V12 Q0 0 -12 0Z"),Fill=new SolidColorBrush(Color.FromRgb(30,34,53))};
   Canvas.SetLeft(pill,ends[j].X-75);Canvas.SetTop(pill,ends[j].Y-19);board.Children.Add(pill);
   var face=new PetFace(502);face.Prepare("smoke");
   var eyes=new Image{Width=66,Height=38,Stretch=Stretch.Uniform};Canvas.SetLeft(eyes,ends[j].X-33);Canvas.SetTop(eyes,ends[j].Y-19);board.Children.Add(eyes);
   int count=j==0&&File.Exists(Path.Combine(Resident.testDir,"frames"))?150:5;
   for(int i=0;i<count;i++){
    double t=count==5?1-i*.25:Math.Max(0,Math.Min(1,i<76?(i-22)/24.0:1-(i-76)/24.0));
    surface.At(t);
    if(i==37)face.React(PetFace.Mood.Happy,.62);
    if(i==76)face.Watch(-295,280);
    face.Advance(1.0/60,-47*(1-t),44*(1-t),1,false);face.Draw();
    var glyph=new DrawingVisual();using(var g=glyph.RenderOpen()){g.PushTransform(new MatrixTransform(.966,0,0,.966,33,19));g.DrawDrawing(face.Ink);g.Pop();}
    var bitmap=new RenderTargetBitmap(66,38,96,96,PixelFormats.Pbgra32);bitmap.Render(glyph);eyes.Source=bitmap;
    double f=i<37?0:(i-37)/60.0;double rebound=1+Math.Exp(-7.4*f)*Math.Sin(f*20)*.15;
    pill.RenderTransform=new ScaleTransform(1+(rebound-1)*.25,rebound,75,3);
    board.Measure(new Size(660,450));board.Arrange(new Rect(0,0,660,450));board.UpdateLayout();
    var img=new RenderTargetBitmap(660,450,96,96,PixelFormats.Pbgra32);img.Render(board);
    File.WriteAllBytes(Path.Combine(Resident.testDir,directions[j]+i.ToString("000")+".png"),Win.Png(img));
   }
   if((surface.Vertex(.5,0,0)-Mid(sample)).Length>.01||(surface.Vertex(.5,0,1)-ends[j]).Length>.01)throw new Exception("endpoints");
   for(int tick=0;tick<=100;tick++){
    double t=tick/100.0;var previous=surface.Vertex(0,0,t);
    for(int u=1;u<=64;u++){
     var next=surface.Vertex(u/64.0,0,t);var delta=next-previous;
     if((Math.Abs(surface.Direction)==2?delta.X:delta.Y)*surface.Direction<-.001)throw new Exception("fold turnover");
     previous=next;
    }
   }
   var grip=new Rect(sample.Left+88,sample.Top-6,112,72);
   var drop=new FoldMesh(sample,Mid(grip),directions[j],texture,grip);
   if((drop.Vertex(.5,0,1)-Mid(grip)).Length>.05||(drop.Vertex(.5,0,0)-Mid(sample)).Length>.05)throw new Exception("drop endpoints");
   for(int tick=0;tick<=100;tick++){
    double t=tick/100.0;double lastY=double.NegativeInfinity;
    for(int u=0;u<=64;u++){double y=drop.Vertex(u/64.0,0,t).Y;if(y<lastY-.01)throw new Exception("pickup foldover");lastY=y;}
   }
   Resident.Log(directions[j]+" texture, endpoints and direction "+surface.Direction+" OK");
  }
 }
}
