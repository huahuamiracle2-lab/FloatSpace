using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
// Only per-session level meters. No recording, audio buffers or unrelated titles.
internal static class AudioLevels {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class DeviceEnumerator {}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Devices {
   void EnumAudioEndpoints(int flow,uint mask,out Collection devices);
 }
 [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Collection {
   void GetCount(out uint count);void Item(uint index,out Device device);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Device {
   void Activate(ref Guid iid,int context,IntPtr param,[MarshalAs(UnmanagedType.IUnknown)] out object obj);
 }
 [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Manager {
   void Slot0();void Slot1();void GetSessionEnumerator(out Sessions list);
 }
 [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Sessions {
   void GetCount(out int count);void GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)]out object session);
 }
 [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Session {
   void GetState(out int state);void Slot0();void Slot1();void Slot2();void Slot3();void Slot4();void Slot5();void Slot6();void Slot7();void Slot8();void Slot9();void GetProcessId(out int pid);
 }
 [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]interface Meter {
   void GetPeakValue(out float value);
 }
 static void Free(object o){if(o!=null)Marshal.ReleaseComObject(o);}
 internal static Dictionary<int,float> Read(){
   var levels=new Dictionary<int,float>();Devices enumerator=null;Collection endpoints=null;
   try{
     enumerator=(Devices)new DeviceEnumerator();enumerator.EnumAudioEndpoints(0,1,out endpoints);uint count;endpoints.GetCount(out count);
     for(uint i=0;i<count;i++){
       Device device=null;object manager=null;Sessions list=null;
       try{
         endpoints.Item(i,out device);Guid iid=typeof(Manager).GUID;device.Activate(ref iid,23,IntPtr.Zero,out manager);
         ((Manager)manager).GetSessionEnumerator(out list);int n;list.GetCount(out n);
         for(int j=0;j<n;j++){
           object obj=null;
           try{
             list.GetSession(j,out obj);var session=(Session)obj;int pid,state;session.GetState(out state);if(state!=1)continue;
             session.GetProcessId(out pid);if(pid<=0)continue;
             float peak;((Meter)obj).GetPeakValue(out peak);
             float old;levels.TryGetValue(pid,out old);levels[pid]=Math.Max(old,peak);
           }catch{}finally{Free(obj);}
         }
       }catch{}finally{Free(list);Free(manager);Free(device);}
     }
   }catch{}finally{Free(endpoints);Free(enumerator);}
   return levels;
 }
}

// Work only with known music players. An open window on its own does not
// imply playback. Keep a short grace period between tracks and on quiet notes.
static class LocalPlayer {
 static readonly Dictionary<string,string> supported=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
   {"cloudmusic","网易云音乐"},{"QQMusic","QQ音乐"},{"KuGou","酷狗音乐"},{"KwMusic","酷我音乐"},{"foobar2000","foobar2000"},{"Spotify","Spotify"},{"LX-Music","洛雪音乐"},{"YesPlayMusic","YesPlayMusic"}
 };
 static readonly Stopwatch clock=Stopwatch.StartNew();
 static long lastSound=-6000;static int pid;static IntPtr handle;static string app="",caption="";
 [DllImport("user32.dll")]static extern int GetWindowThreadProcessId(IntPtr h,out int owner);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder text,int count);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int action);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 static bool Valid(){int owner;return handle!=IntPtr.Zero&&GetWindowThreadProcessId(handle,out owner)!=0&&owner==pid;}
 static IntPtr Window(Process source){
   IntPtr h=source.MainWindowHandle;if(h!=IntPtr.Zero)return h;
   foreach(var p in Process.GetProcessesByName(source.ProcessName))using(p){try{if(p.MainWindowHandle!=IntPtr.Zero)return p.MainWindowHandle;}catch{}}
   return IntPtr.Zero;
 }
 internal static bool Open(){
   if(!Valid())return false;
   if(IsIconic(handle))ShowWindowAsync(handle,9);else ShowWindowAsync(handle,5);
   return SetForegroundWindow(handle)||Valid();
 }
 internal static bool Playing(out string title,out string artist,out string source){
   title=artist=source="";float best=.000001f;
   foreach(var pair in AudioLevels.Read()){
     if(pair.Value<=best)continue;
     try{using(var proc=Process.GetProcessById(pair.Key)){
       string name;if(!supported.TryGetValue(proc.ProcessName,out name))continue;
       IntPtr w=Window(proc);int owner;if(w==IntPtr.Zero||GetWindowThreadProcessId(w,out owner)==0)continue;
       best=pair.Value;app=name;handle=w;pid=owner;lastSound=clock.ElapsedMilliseconds;
     }}catch{}
   }
   if(clock.ElapsedMilliseconds-lastSound>3400||!Valid())return false;
   var buf=new StringBuilder(420);GetWindowText(handle,buf,buf.Capacity);caption=buf.ToString().Trim();
   source=app;
   if(caption.EndsWith(" - "+app,StringComparison.OrdinalIgnoreCase))caption=caption.Substring(0,caption.Length-app.Length-3).Trim();
   int split=caption.LastIndexOf(" - ",StringComparison.Ordinal);
   if(split>0&&split+3<caption.Length){title=caption.Substring(0,split).Trim();artist=caption.Substring(split+3).Trim();}
   else if(caption.Length>0&&!String.Equals(caption,app,StringComparison.OrdinalIgnoreCase))title=caption;
   if(String.IsNullOrWhiteSpace(title))title=app;
   return true;
 }
}
