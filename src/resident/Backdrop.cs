using System;
using System.Runtime.InteropServices;
using System.Windows;
// DWM transient backdrop. Only allocated while blur is enabled, never on a frame loop.
class Backdrop {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowExW(int ex,string cls,string name,uint style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr data);
 [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
 [DllImport("dwmapi.dll")]static extern int DwmExtendFrameIntoClientArea(IntPtr h,ref Win.Box margins);
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
 IntPtr handle;bool unavailable;Rect previous;int corner;
 public void Close(){if(handle!=IntPtr.Zero)DestroyWindow(handle);handle=IntPtr.Zero;previous=Rect.Empty;}
 public void Apply(Island i,double radius){
  if(unavailable||i.Host.testing||!i.IsVisible||i.sleeping||!i.Host.Yes("blur",false)||i.Host.Str("theme")=="black"){Close();return;}
  if(handle==IntPtr.Zero){handle=CreateWindowExW(0x082000a0,"STATIC","FloatSpace Glass",0x80000000,0,0,1,1,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);var f=new Win.Box(-1,-1,0,0);int attr=3;
   if(handle==IntPtr.Zero||DwmExtendFrameIntoClientArea(handle,ref f)!=0||DwmSetWindowAttribute(handle,38,ref attr,4)!=0){Close();unavailable=true;return;}}
  var b=i.visual;int d=Math.Max(2,Win.Px(2*radius)-2);if(b==previous&&d==corner)return;previous=b;corner=d;
  int w=Win.Px(b.Width)-2,h=Win.Px(b.Height)-2;var rg=Win.CreateRoundRectRgn(0,0,w+1,h+1,d,d);if(Win.SetWindowRgn(handle,rg,true)==0)Win.DeleteObject(rg);
  Win.SetWindowPos(handle,i.H,Win.Px(b.X)+1,Win.Px(b.Y)+1,w,h,0x250);
 }
}
