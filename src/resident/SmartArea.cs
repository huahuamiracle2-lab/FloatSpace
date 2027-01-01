using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Runtime.InteropServices;
using Box=Win.Box;
// Only rectangle geometry, plus a temporary pixel buffer taken at the user's
// explicit crop gesture. No window text, accessibility trees or disk cache.
static class SmartArea {
 [DllImport("user32.dll")]static extern IntPtr ChildWindowFromPointEx(IntPtr h,System.Drawing.Point p,uint skip);
 [DllImport("user32.dll")]static extern bool ScreenToClient(IntPtr h,ref System.Drawing.Point p);
 [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref System.Drawing.Point p);
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Box b);
 public static List<Box> At(int x,int y,IntPtr ignore,int skipPid=0){
  int n=0;var result=new List<Box>();int own=System.Diagnostics.Process.GetCurrentProcess().Id;
  for(var h=Win.GetTopWindow(IntPtr.Zero);h!=IntPtr.Zero&&n++<1200;h=Win.GetWindow(h,2)){
   int pid,cloak;Win.GetWindowThreadProcessId(h,out pid);if(h==ignore||pid==own||pid==skipPid||!Win.IsWindowVisible(h)||Win.IsIconic(h)||(Win.GetWindowLongW(h,-20)&0x80020)==0x80020)continue;
   if(Win.DwmGetWindowAttribute(h,14,out cloak,4)==0&&cloak!=0)continue;var b=Win.Frame(h);if(x<b.l||y<b.t||x>=b.r||y>=b.b)continue;
   var s=FScreen(x,y);Rect bounds=Rect.Intersect(b.Dip,s);if(bounds.IsEmpty)break;
   for(int i=0;i<14;i++){
    Add(result,bounds);Box client;var o=new System.Drawing.Point();
    if(GetClientRect(h,out client)&&ClientToScreen(h,ref o)){
     var inner=Rect.Intersect(bounds,new Box(o.X,o.Y,client.W,client.H).Dip);if(!inner.Contains(new Point(x/Win.S,y/Win.S)))break;Add(result,inner);bounds=inner;}
    var p=new System.Drawing.Point(x,y);if(!ScreenToClient(h,ref p))break;var child=ChildWindowFromPointEx(h,p,7);if(child==IntPtr.Zero||child==h)break;
    var box=Win.Frame(child);if(box.W<=0||box.H<=0)break;h=child;bounds.Intersect(box.Dip);if(bounds.IsEmpty)break;
   }break;
  }result.Reverse();return result;
 }
 static Rect FScreen(int x,int y){return Win.Area(System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(x,y)));}
 static void Add(List<Box> a,Rect r){if(r.IsEmpty||r.Width<20||r.Height<14)return;var b=new Box(Win.Px(r.Left),Win.Px(r.Top),Win.Px(r.Width),Win.Px(r.Height));if(a.Count==0||!Near(a.Last(),b))a.Add(b);}
 public static bool Near(Box a,Box b){return Math.Abs(a.l-b.l)+Math.Abs(a.t-b.t)+Math.Abs(a.r-b.r)+Math.Abs(a.b-b.b)<13;}
}
class Edges {
 public Win.Box extent;int[] colors;
 public Edges(Box b,int[] pixels){extent=b;colors=pixels;}
 public static Edges Grab(Rect r){var b=new Box(Win.Px(r.Left),Win.Px(r.Top),Win.Px(r.Width),Win.Px(r.Height));if(b.W*1L*b.H>18000000)return null;
  using(var im=new System.Drawing.Bitmap(b.W,b.H,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
   using(var g=System.Drawing.Graphics.FromImage(im))g.CopyFromScreen(b.l,b.t,0,0,im.Size);
   var bits=im.LockBits(new System.Drawing.Rectangle(0,0,b.W,b.H),System.Drawing.Imaging.ImageLockMode.ReadOnly,im.PixelFormat);
   try{int[] pixels=new int[b.W*b.H];Marshal.Copy(bits.Scan0,pixels,0,pixels.Length);return new Edges(b,pixels);}finally{im.UnlockBits(bits);}
  }}
 static int Delta(int a,int b){return Math.Max(Math.Abs((a&255)-(b&255)),Math.Max(Math.Abs(((a>>8)&255)-((b>>8)&255)),Math.Abs(((a>>16)&255)-((b>>16)&255))));}
 // A boundary has to persist across many samples and be more prominent than
 // its immediate neighbours. This rejects glyphs and single video pixels.
 int Find(int start,int end,int step,int cross,int lo,int hi,bool vertical){
  int stride=vertical?1:extent.W,other=vertical?extent.W:1;
  int span=Math.Min(110,(hi-lo)/3);int a=Math.Max(lo,cross-span),b=Math.Min(hi-1,cross+span);int inc=Math.Max(1,(b-a)/36);
  for(int v=start+step*5;step*(end-v)>2;v+=step){int hit=0,total=0,solid=0;
   for(int p=a;p<=b;p+=inc){int i=v*stride+p*other,j=i-step*stride;int u=colors[i],z=colors[j];int diff=Delta(u,z);total++;
    if(diff<9)continue;int spread=Math.Min(Delta(u,colors[i+step*stride]),Delta(z,colors[j-step*stride]));if(diff>spread+6){hit++;if(spread<=3)solid++;}}
   if(hit*100>total*62&&solid*100>=total*43)return v+(step<0?1:0);
  }return end;
 }
 public Box Detect(Box box,int x,int y){Box b=new Box(Math.Max(extent.l,box.l),Math.Max(extent.t,box.t),0,0);b.r=Math.Min(extent.r,box.r);b.b=Math.Min(extent.b,box.b);
  if(b.W<100||b.H<72||x<b.l||y<b.t||x>=b.r||y>=b.b)return box;
  x-=extent.l;y-=extent.t;int l=b.l-extent.l,r=b.r-extent.l,t=b.t-extent.t,d=b.b-extent.t;
  int left=Find(x,l,-1,y,t,d,true),right=Find(x,r,1,y,t,d,true),top=Find(y,t,-1,x,l,r,false),bottom=Find(y,d,1,x,l,r,false);
  if(right-left<76||bottom-top<48||(left==l&&right==r&&top==t&&bottom==d))return box;
  return new Box(left+extent.l,top+extent.t,right-left,bottom-top);
 }
}
