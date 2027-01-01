using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;

// FloatSpace. Anatomy, expressions and spring targets adapted from Wisland's
// PetFace (wisland/ui/compact.py). See Windows预览/Wisland-LICENSE.txt.
// A retained vector layer lets the eyes move without rebuilding the shelf.
sealed class PetFace {
 public enum Mood { Quiet, Happy, Wink, Love, Star, Shy, Pout, Squint, Laugh, Surprise, LeftWink }
 sealed class Spring {
  public double x,v;
  readonly double k,c;
  public Spring(double strength,double damping){k=strength;c=2*Math.Sqrt(k)*damping;}
  public bool Go(double target,double dt){
   if(Math.Abs(x-target)<.0008&&Math.Abs(v)<.007){
    if(x==target&&v==0)return false;x=target;v=0;return true;
   }
   int count=Math.Max(1,(int)Math.Ceiling(dt*180));double h=dt/count;
   for(int i=0;i<count;i++){v+=((target-x)*k-v*c)*h;x+=v*h;}return true;
  }
 }
 readonly Spring horizontal=new Spring(185,.77),vertical=new Spring(176,.81),left=new Spring(185,.73),right=new Spring(185,.73),
  wide=new Spring(224,.49),tired=new Spring(60,1),blush=new Spring(125,.84),press=new Spring(375,.56),hop=new Spring(300,.48),
  heart=new Spring(240,.68),squint=new Spring(232,.71),pout=new Spring(200,.72),star=new Spring(214,.70),smile=new Spring(182,.76),
  laugh=new Spring(200,.74),surprise=new Spring(200,.67),lean=new Spring(185,.68),nuzzle=new Spring(195,.66);
 readonly Random random;
 readonly Mood[] bag={Mood.Happy,Mood.Wink,Mood.Star,Mood.Shy,Mood.Love,Mood.Squint,Mood.Pout};
 int bagAt;Mood lastMood,nearMood,reaction;
 double now,nextBlink=2.15,blink,lastAttention,nearSince=-1,nextGlance=1.35,glanceX,glanceY,holdUntil;
 bool near,held,doubleBlink;
 double heldAt,lastPoke=-10,turnAt=-10,turnX,lastStroke=-10,followUntil,followX,followY,joyAt=-10;
 int turns,direction;
 // Strokes need two deliberate reversals over the face. One pass on the
 // way to the buttons, or a little pointer jitter, never triggers them.
 void StrokeFace(double u,double v){
  if(Math.Abs(v)>20||Math.Abs(u)>36||now-turnAt>.48){turns=direction=0;turnX=u;turnAt=now;return;}
  double dx=u-turnX;
  if(direction*dx>0){turnX=u;turnAt=now;return;}
  if(Math.Abs(dx)<10)return;
  if(direction!=0)turns++;
  direction=Math.Sign(dx);turnX=u;turnAt=now;
  if(turns>=2&&now-lastStroke>1.35){
   turns=0;lastStroke=now;React(Mood.Love,1.28);joyAt=now;
  }
 }
 public void Watch(double dx,double dy){
  double norm=Math.Max(60,Math.Max(Math.Abs(dx),Math.Abs(dy)));
  followX=dx/norm;followY=dy/norm;followUntil=now+.81;
  React(Mood.Surprise,.34);nextBlink=now+1.21;
 }
 public PetFace(int? seed=null){random=seed.HasValue?new Random(seed.Value):new Random();bagAt=bag.Length;}
 Mood Pick(){
  if(bagAt>=bag.Length){
   for(int i=bag.Length-1;i>0;i--){int j=random.Next(i+1);var temp=bag[i];bag[i]=bag[j];bag[j]=temp;}
   if(bag[0]==lastMood){var temp=bag[0];bag[0]=bag[1];bag[1]=temp;}
   bagAt=0;
  }
  return lastMood=bag[bagAt++];
 }
 public void React(Mood m,double duration){
  reaction=m;holdUntil=now+duration;lastAttention=now;
  hop.v=Math.Min(21,hop.v+14);if(m==Mood.Surprise||m==Mood.Star)wide.v=7;
  if(m==Mood.Laugh){press.v=-8;nextBlink=now+1.7;}
 }
 public void Poke(double offset=0,double duration=0){
  bool cuddle=duration>.52||now-lastPoke<.39;
  lastPoke=now;followUntil=0;
  Mood m=cuddle?Mood.Love:offset< -13?Mood.LeftWink:offset>13?Mood.Wink:Mood.Laugh;
  React(m,cuddle?1.24:m==Mood.Laugh?1.04:.78);
  if(cuddle)joyAt=now;
  lean.v=Bound(offset/7,-7,7);press.v=-7;
 }
 public void Pause(){near=false;held=false;nearSince=-1;holdUntil=followUntil=0;joyAt=-10;turns=direction=0;turnAt=lastPoke=-10;press.x=press.v=hop.x=hop.v=0;}
 public double LookX{get{return horizontal.x;}}
 public double Blink{get{return blink;}}
 public double Compression{get{return press.x;}}
 public Mood Expression{get;private set;}
 public bool Advance(double elapsed,double dx,double dy,double scale,bool down){
  double dt=Math.Max(0,Math.Min(.065,elapsed));now+=Math.Min(elapsed,.25);
  double u=dx/scale,v=dy/scale;
  if(!down&&now>=followUntil)StrokeFace(u,v);
  double distance=u*u/(near?37*37:29*29)+v*v/(near?28*28:21*21);
  if(distance<1&&now>=followUntil){
   if(nearSince<0)nearSince=now;
   if(!near&&now-nearSince>.085){nearMood=Pick();near=true;hop.v=6;}
   lastAttention=now;
  }else{nearSince=-1;near=false;}
  if(down!=held){if(down){press.v=9;heldAt=now;followUntil=0;}held=down;lastAttention=now;}
  bool cuddle=down&&now-heldAt>.49;
  var m=cuddle?Mood.Shy:down?Mood.Squint:now<holdUntil?reaction:now<followUntil?Mood.Quiet:near?nearMood:Mood.Quiet;
  Expression=m;
  bool far=Math.Abs(u)>420||Math.Abs(v)>265;
  double tx=Bound(u/90,-1,1),ty=Bound(v/60,-1,1);
  if(far){
   if(now>=nextGlance){
    nextGlance=now+1.4+random.NextDouble()*2;
    glanceX=random.NextDouble()*1.55-.775;glanceY=random.NextDouble()*.60-.30;
   }
   tx=glanceX;ty=glanceY;
  }else if(Math.Abs(u)<85&&Math.Abs(v)<65)lastAttention=now;
  if(now<followUntil){tx=followX;ty=followY;}
  if(m==Mood.Shy){tx=tx*.3+.5;ty=.75;}
  if(down){tx=Bound(u/27,-1,1);ty=Bound(v/21,-1,1);}
  double lid=m==Mood.Happy||m==Mood.Laugh?1:m==Mood.Shy?.55:0;
  bool changed=false;
  changed|=horizontal.Go(tx,dt);changed|=vertical.Go(ty,dt);
  changed|=lean.Go(down?tx:near?Bound(u/34,-1,1)*.48:now<followUntil?tx*.58:0,dt);changed|=nuzzle.Go(cuddle?1:0,dt);
  changed|=left.Go(m==Mood.LeftWink?1:lid,dt);changed|=right.Go(m==Mood.Wink?1:lid,dt);
  changed|=wide.Go(m==Mood.Star?.31:m==Mood.Surprise?.41:0,dt);
  changed|=tired.Go(now-lastAttention>60&&m==Mood.Quiet?.55:0,dt);
  changed|=blush.Go(m==Mood.Shy?1:m==Mood.Love?.84:m==Mood.Happy||m==Mood.LeftWink||m==Mood.Wink||m==Mood.Laugh?.56:0,dt);
  changed|=press.Go(cuddle?.48:down?1:0,dt);changed|=hop.Go(0,dt);
  changed|=heart.Go(m==Mood.Love?1:0,dt);changed|=squint.Go(m==Mood.Squint?1:0,dt);
  changed|=pout.Go(m==Mood.Pout?1:0,dt);changed|=star.Go(m==Mood.Star?1:0,dt);
  changed|=smile.Go(m==Mood.Happy||m==Mood.LeftWink||m==Mood.Wink||m==Mood.Shy||m==Mood.Love||m==Mood.Squint?1:0,dt);
  changed|=laugh.Go(m==Mood.Laugh?1:0,dt);changed|=surprise.Go(m==Mood.Surprise||m==Mood.Star?1:0,dt);
  double duration=.16+.18*tired.x;
  if(now>=nextBlink+duration){
   doubleBlink=!doubleBlink&&m==Mood.Quiet&&tired.x<.1&&random.NextDouble()<.22;
   nextBlink=now+(doubleBlink?.083:(2.4+random.NextDouble()*3.2)*(tired.x>.3?1.6:1));
  }
  double b=now>=nextBlink&&(m==Mood.Quiet||m==Mood.Pout||m==Mood.Shy||m==Mood.Star)?Math.Sin(Math.PI*(now-nextBlink)/duration):0;
  changed|=blink!=b;blink=b;
  return changed||now>=nextBlink-.08&&now<nextBlink||heart.x>.015||laugh.x>.015||now-joyAt<.74||nuzzle.x>.01;
 }
 static double Bound(double v,double lo=0,double hi=1){return Math.Max(lo,Math.Min(hi,v));}
 static Brush ColorBrush(string s){var brush=(SolidColorBrush)new BrushConverter().ConvertFromString(s);brush.Freeze();return brush;}
 static Brush Halo(Color color){
  var clear=color;clear.A=0;var g=new RadialGradientBrush(color,clear);g.Freeze();return g;
 }
 static Pen Stroke(Brush b,double width){var p=new Pen(b,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};p.Freeze();return p;}
 static Geometry PathOf(string s){var path=Geometry.Parse(s);path.Freeze();return path;}
 static readonly Brush ColorStar=ColorBrush("#EA7B44"),navy=ColorBrush("#162C44"),ivory=ColorBrush("#F6F5FA"),pink=ColorBrush("#FF5988"),sparkle=ColorBrush("#122033"),
  blueHalo=Halo(Color.FromArgb(84,126,157,255)),pinkHalo=Halo(Color.FromArgb(97,255,104,160));
 static readonly Pen[] thin={Stroke(navy,1.75),Stroke(ivory,1.75)},thick={Stroke(navy,2.55),Stroke(ivory,2.55)};
 static readonly Geometry lovePath=PathOf("M0,6.1 C-13,-.7 -6.5,-10.9 0,-4 C6.5,-10.9 13,-.7 0,6.1 Z"),
  sparklePath=PathOf("M0,-3 Q0,0 3,0 Q0,0 0,3 Q0,0 -3,0 Q0,0 0,-3 Z"),
  grinPath=PathOf("M-3.55,0 Q0,4.2 3.55,0"),mouthPath=PathOf("M-4.5,0 Q0,9.1 4.5,0 Z"),
  tightPath=PathOf("M-5.6,-5.35 L5.6,0 -5.6,5.35");
 public readonly DrawingGroup Ink=new DrawingGroup();
 string palette;
 public void Prepare(string theme){
  if(palette==theme)return;
  palette=theme;Draw();
 }
 // Interpolate each eyelid independently. Their edges are curves, not
 // opaque masks that could reveal a rectangle over the translucent background.
 static Geometry Lid(double w,double h,double joy,double sleep,double frown,int sign){
  double x=w*.5,top=-h*.5+h*sleep,bt=h*.5-joy*h*.49;
  double a=top+h*frown*(sign<0?.14:.46),b=top+h*frown*(sign<0?.46:.14);
  double rt=Math.Min(w*.42,(bt-Math.Max(a,b))*.5)*(1-Math.Max(frown,Math.Min(1,sleep*3)));
  double rb=Math.Min(w*.42,(bt-Math.Max(a,b))*.5)*(1-joy);
  var g=new StreamGeometry();using(var p=g.Open()){
   p.BeginFigure(new Point(-x,a+rt),true,true);
   p.BezierTo(new Point(-x,a+rt*.43),new Point(-x+rt*.43,a),new Point(-x+rt,a),true,true);
   p.LineTo(new Point(x-rt,b),true,false);
   p.BezierTo(new Point(x-rt*.43,b),new Point(x,b+rt*.43),new Point(x,b+rt),true,true);
   p.LineTo(new Point(x,bt-rb),true,false);
   p.BezierTo(new Point(x,bt-rb*.43),new Point(x-rb*.43,bt),new Point(x-rb,bt),true,true);
   p.QuadraticBezierTo(new Point(0,bt-joy*h*.195),new Point(-x+rb,bt),true,false);
   p.BezierTo(new Point(-x+rb*.43,bt),new Point(-x,bt-rb*.43),new Point(-x,bt-rb),true,true);
  }g.Freeze();return g;
 }
 public void Draw(){
  bool dark=palette!="ice"&&palette!="mist";int idx=dark?1:0;
  Brush fg=dark?ivory:navy;
  double push=Bound(press.x,-.29,1.15),love=Bound(heart.x),tight=Bound(squint.x),mad=Bound(pout.x),soft=Bound(smile.x),laughing=Bound(laugh.x);
  double dx=horizontal.x*5,dy=vertical.x*3+push*2-hop.x*4+laughing*Math.Sin(now*17)*1.55;
  double nest=Bound(nuzzle.x);dx+=nest*Math.Sin(now*10)*1.4;dy+=nest*Math.Cos(now*10)*.55;
  double pop=Bound(wide.x,-.28,1);
  using(var d=Ink.Open()){
   d.PushTransform(new TranslateTransform(dx,dy));
   d.PushTransform(new RotateTransform(lean.x*7+nest*4*Math.Sin(now*10)));
   for(int sign=-1;sign<=1;sign+=2){
    double cx=sign*(13+push*3.25);
    double joy=Bound(sign<0?left.x:right.x),sleep=Bound(tired.x,0,.55)*(1-joy)*(1-mad);
    double w=11*(1+.12*pop)*(1+.25*blink)*(1+.12*push);
    double h=Math.Max(1.6,15*(1+.22*Math.Max(0,horizontal.x*sign))*(1+.18*pop)*(1-.88*blink)*(1-.21*push+.075*hop.x));
    d.PushTransform(new TranslateTransform(cx,0));
    if(dark)d.DrawEllipse(love>.35||palette=="rouge"?pinkHalo:blueHalo,null,new Point(),11.8,14);
    d.PushTransform(new RotateTransform(sign*push*13));
    double normal=Bound(1-Math.Max(love,tight));
    if(normal>.003){
     d.PushOpacity(normal);
     if(joy+sleep+mad<.002)d.DrawRoundedRectangle(fg,null,new Rect(-w*.5,-h*.5,w,h),Math.Min(w,h)*.42,Math.Min(w,h)*.42);
     else d.DrawGeometry(fg,null,Lid(w,h,joy,sleep,mad,sign));
     if(star.x>.005&&h>7){
      d.PushOpacity(Bound(star.x)*Bound((h-7)/6));
      d.PushTransform(new TranslateTransform(1.1,-1.95));d.DrawGeometry(dark?sparkle:Brushes.White,null,sparklePath);d.Pop();
      d.PushTransform(new MatrixTransform(.5,0,0,.5,-1.8,3.1));d.DrawGeometry(dark?sparkle:Brushes.White,null,sparklePath);d.Pop();d.Pop();
     }
     d.Pop();
    }
    if(love>.002){
     double size=(.72+love*.28)*(1+.078*Math.Sin(now*8.9));
     d.PushOpacity(love);d.PushTransform(new ScaleTransform(size,size));d.DrawGeometry(pink,null,lovePath);d.Pop();d.Pop();
    }
    if(tight>.002){
     d.PushOpacity(tight);d.PushTransform(new ScaleTransform(-sign,1-.18*push));d.DrawGeometry(null,thick[idx],tightPath);d.Pop();d.Pop();
    }
    d.Pop();
    if(blush.x>.002){
     d.PushOpacity(.45*Bound(blush.x));d.DrawEllipse(pink,null,new Point(7.5*sign,8.3),4.4,2.3);d.Pop();
    }
    d.Pop();
   }
   // A double tap, long press or stroke gives a short pair of glints.
   if(now>=joyAt&&now-joyAt<.74){
    for(int j=0;j<3;j++){
     double t=(now-joyAt-.075*j)/.58;if(t<=0||t>=1)continue;
     double s=Math.Sin(t*Math.PI)*(j==1?.58:.78),side=j==1?-1:1;
     d.PushTransform(new MatrixTransform(s,0,0,s,side*(j==2?25:20)+side*t*2.6,(j==2?3:-4)-11*t));
     d.DrawGeometry(j==2?pink:dark?ivory:ColorStar,null,sparklePath);d.Pop();
    }
   }
   d.PushTransform(new TranslateTransform(0,10.15));
   if(soft>.003){d.PushOpacity(soft);d.DrawGeometry(null,thin[idx],grinPath);d.Pop();}
   if(laughing>.003){d.PushOpacity(laughing);d.DrawGeometry(fg,null,mouthPath);d.Pop();}
   if(mad>.003){d.PushOpacity(mad);d.DrawLine(thin[idx],new Point(-3,1),new Point(3,1));d.Pop();}
   if(surprise.x>.003){d.PushOpacity(Bound(surprise.x));d.DrawEllipse(null,thin[idx],new Point(0,1.2),2.45,2.85);d.Pop();}
   d.Pop();d.Pop();d.Pop();
  }
 }
}

partial class Island {
 PetFace pet=new PetFace();
 readonly Stopwatch petClock=Stopwatch.StartNew();
 readonly DispatcherTimer petWatch=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(55)};
 bool tracking,eyeFrame;
 double petAt,pressBegan,peekUntil;
 double Peek{get{return liquid&&!ShowTimer&&face==0&&!music&&!task&&total>0&&!target&&Host.hint==""&&!sleeping&&motion?Ease((peekUntil-petClock.Elapsed.TotalSeconds)/.22):0;}}
 public void LookAtClip(Point center){
  if(!liquid||!motion||!IsVisible)return;
  var dock=goal.IsEmpty?visual:goal;
  if(!music&&!task&&face==0)peekUntil=petClock.Elapsed.TotalSeconds+.93;
  if(HasPet){
   pet.Watch(center.X-(dock.X+dock.Width/2),center.Y-(dock.Y+dock.Height/2));
   foldInk=null;Draw();EyeWake();
  }
 }
 void InitPet(){
  petWatch.Tick+=delegate{if(!eyeFrame)StepPet();};
  Closed+=delegate{StopPet();};
 }
 bool HasPet{get{return liquid&&!sleeping&&!target&&(open?page==0:!ShowTimer&&Host.hint==""&&(face==2||face==0&&total==0||Peek>0));}}
 void Eyes(double x,double y,double scale){
  pet.Prepare(Host.Str("theme","smoke"));
  double s=2.3*scale;dc.PushTransform(new MatrixTransform(s,0,0,s,x,y));dc.DrawDrawing(pet.Ink);dc.Pop();
 }
 void TrackPet(){
  bool enabled=HasPet&&IsVisible&&motion&&!drag&&!Host.testing;
  if(enabled==tracking)return;
  if(!enabled){StopPet();if(!motion){pet=new PetFace();foldInk=null;}return;}
  tracking=true;petAt=petClock.Elapsed.TotalSeconds;petWatch.Start();EyeWake();
 }
 void StopPet(){
  if(eyeFrame){CompositionTarget.Rendering-=OnPetFrame;eyeFrame=false;}
  petWatch.Stop();tracking=false;pet.Pause();
 }
 void EyeWake(){if(!tracking||eyeFrame)return;eyeFrame=true;CompositionTarget.Rendering+=OnPetFrame;}
 void OnPetFrame(object o,EventArgs e){StepPet();}
 void StepPet(){
  if(!tracking)return;
  if(!open&&peekUntil>0&&Peek<1){foldInk=null;Draw();if(Peek<=0)peekUntil=0;}
  double now=petClock.Elapsed.TotalSeconds,dt=now-petAt;
  if(dt<.002)return;
  petAt=now;
  var box=anim?goal:visual;var mouse=Win.Mouse;
  double x=box.X+(open?((side&&edge=="left")?rail:0)+(box.Width-(side?rail:0))*.505:box.Width*.5);
  double y=box.Y+(open?(edge=="bottom"?94:137):box.Height*.5);
  bool active=pet.Advance(dt,mouse.X-x,mouse.Y-y,open?2.3:side?.874:.966,press&&down=="pet");
  if(active){pet.Draw();EyeWake();}
  else if(eyeFrame){CompositionTarget.Rendering-=OnPetFrame;eyeFrame=false;}
 }
 void PetClick(){
  if(!motion){
   pet=new PetFace();pet.React(PetFace.Mood.Happy,1);
   for(int j=0;j<32;j++)pet.Advance(.016,0,0,2.3,false);
   var thisPose=pet;foldInk=null;Draw();
   Resident.Later(720,delegate{if(pet==thisPose){pet=new PetFace();foldInk=null;Draw();}});return;
  }
  double x=start.X-visual.X-((side&&edge=="left")?rail:0)-panelWidth*.505;
  pet.Poke(x,Math.Max(0,petClock.Elapsed.TotalSeconds-pressBegan));EyeWake();
 }
 public void TestPet(){
  if(!Host.testing)return;
  Host.Pref["theme"]="mist";Host.Pref["edge"]="top";Host.Pref["motion"]=false;Host.Pref["liquid"]=true;
  Open(true);Finish();ChangePage(0);UpdateLayout();CheckKey("pet");
  string dir=Resident.testDir;
  SavePreview(Path.Combine(dir,"before.png"));
  for(int j=0;j<25;j++)pet.Advance(.016,255,0,2.3,false);
  pet.Draw();SavePreview(Path.Combine(dir,"after.png"));
  var before=File.ReadAllBytes(Path.Combine(dir,"before.png"));var after=File.ReadAllBytes(Path.Combine(dir,"after.png"));
  if(System.Linq.Enumerable.SequenceEqual(before,after))throw new Exception("retained eye layer");
  CheckKey("pet");CheckKey("cut");CheckKey("tabCut");Resident.Log("isolated redraw without shelf layout OK");
  var sample=new PetFace(37);sample.Prepare("mist");
  for(int k=0;k<60;k++)sample.Advance(1.0/120,-300,0,2.3,false);
  if(sample.LookX>-.96)throw new Exception("left gaze");
  double blinkMax=0;
  for(int k=0;k<230;k++){sample.Advance(1.0/120,300,0,2.3,false);blinkMax=Math.Max(blinkMax,sample.Blink);}
  if(sample.LookX<.96||blinkMax<.96)throw new Exception("right gaze or blink");
  var picked=new System.Collections.Generic.HashSet<PetFace.Mood>();
  for(int k=0;k<7;k++){
   for(int j=0;j<25;j++)sample.Advance(.016,0,0,2.3,false);
   picked.Add(sample.Expression);
   for(int j=0;j<12;j++)sample.Advance(.016,200,0,2.3,false);
  }
  if(picked.Count!=7||picked.Contains(PetFace.Mood.Quiet))throw new Exception("expression shuffle");
  for(int k=0;k<20;k++)sample.Advance(.016,0,0,2.3,true);
  if(sample.Compression<.92||sample.Expression!=PetFace.Mood.Squint)throw new Exception("press");
  sample.Poke();double low=1;
  for(int k=0;k<24;k++){sample.Advance(.016,0,0,2.3,false);low=Math.Min(low,sample.Compression);}
  if(low>=0||sample.Expression!=PetFace.Mood.Laugh)throw new Exception("rebound");
  if(Response(.58,.706,7.65)<1.035||Response(1,.706,7.65)!=1)throw new Exception("motion");
  Resident.Log("gaze L/R, blink "+blinkMax.ToString("F3")+", shuffle 7/7, poke rebound "+low.ToString("F2")+" OK");
  var direct=new PetFace(704);
  direct.Poke(-29);for(int j=0;j<32;j++)direct.Advance(.016,-30,0,2.3,false);
  if(direct.Expression!=PetFace.Mood.LeftWink)throw new Exception("left wink");
  direct.Poke(29);for(int j=0;j<32;j++)direct.Advance(.016,30,0,2.3,false);
  if(direct.Expression!=PetFace.Mood.Wink)throw new Exception("right wink");
  for(int j=0;j<45;j++)direct.Advance(.016,0,0,2.3,true);
  if(direct.Expression!=PetFace.Mood.Shy)throw new Exception("long hold");
  direct.Poke(0,.7);direct.Advance(.016,0,0,2.3,false);
  if(direct.Expression!=PetFace.Mood.Love)throw new Exception("release love");
  var touch=new PetFace(704);
  for(int i=0;i<4;i++)for(int j=0;j<9;j++)touch.Advance(.012,(i%2==0?-41:41),0,2.3,false);
  if(touch.Expression!=PetFace.Mood.Love)throw new Exception("stroke");
  touch.Watch(-144,212);for(int j=0;j<30;j++)touch.Advance(.016,332,0,2.3,false);
  if(touch.LookX>-.44)throw new Exception("watch departure");
  Resident.Log("left and right wink, hold, petting and flight gaze OK");
  foreach(var m in (PetFace.Mood[])Enum.GetValues(typeof(PetFace.Mood))){
   pet=new PetFace(4);pet.React(m,1);
   for(int j=0;j<40;j++)pet.Advance(.016,0,0,2.3,false);
   pet.Draw();Draw();SavePreview(Path.Combine(dir,m.ToString()+".png"));
  }
  Host.Pref["theme"]="smoke";Draw();SavePreview(Path.Combine(dir,"Night.png"));
  Open(false);SetFace(2);Finish();Draw();SavePreview(Path.Combine(dir,"Fold.png"));
  Host.Pref["edge"]="left";Refresh();Finish();Draw();SavePreview(Path.Combine(dir,"Side.png"));
  if(File.Exists(Path.Combine(dir,"frames"))){
   var act=new PetFace(77);act.Prepare("smoke");
   for(int j=0;j<420;j++){
    double t=j/50.0;
    double x=t<.58?-155:t<1.62?-31:t<2.66?31:t<4.4?0:t<4.96?174:t<5.85?44*Math.Sin((t-4.96)*17):t<7.15?11:150;
    if(j==45||j==98)act.Poke(x,.09);
    if(j==186)act.Poke(0,.89);
    if(j==352)act.Watch(-149,208);
    for(int k=0;k<3;k++)act.Advance(1.0/150,x,0,2.3,j>=142&&j<186);
    act.Draw();
    var v=new DrawingVisual();
    using(var g=v.RenderOpen()){
     g.DrawRoundedRectangle(dusk,null,new Rect(0,0,336,170),34,34);
     g.PushTransform(new MatrixTransform(4,0,0,4,168,80));g.DrawDrawing(act.Ink);g.Pop();
    }
    var img=new RenderTargetBitmap(336,170,96,96,PixelFormats.Pbgra32);img.Render(v);
    File.WriteAllBytes(Path.Combine(dir,"face"+j.ToString("000")+".png"),Win.Png(img));
   }
  }
  Resident.Log("full, night, compact, side OK");
 }
}
