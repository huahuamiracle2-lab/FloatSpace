using System;

using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;

// Own the temporary window changes in a separate process. EOF on stdin,
// including a host crash, and a missing heartbeat both restore the window.
class LiveWindow {
    const int EX=-20, Layer=0x80000, Pass=0x20, Top=8, NoActivate=0x08000000;
    const uint Stay=0x1|0x2|0x10|0x200;
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h,int index,int style);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int how);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
    static IntPtr hwnd;
    static int processId,threadId,original;
    static volatile bool stop=false,bringBack=false;
    static long pulse;
    static bool Ours(){int id;return GetWindowThreadProcessId(hwnd,out id)==threadId && id==processId;}
    static void Listen(){
        try {for(;;){string s=Console.ReadLine();if(s==null||s=="end")return;if(s=="show"){bringBack=true;return;}Interlocked.Exchange(ref pulse,Stopwatch.GetTimestamp());}}
        finally {stop=true;}
    }
    static bool SwapOrder(int after){return SetWindowPos(hwnd,new IntPtr(after),0,0,0,0,Stay);}
    static int Main(string[] args){
        if(args.Length!=4)return 2;
        bool direct=args[3]=="direct";
        hwnd=new IntPtr(long.Parse(args[0]));processId=int.Parse(args[1]);threadId=int.Parse(args[2]);
        if(!Ours()||!IsWindowVisible(hwnd)||(!direct&&!IsIconic(hwnd)))return 3;
        var normal=GetWindowLongW(hwnd,-16);
        if((normal&0x20000)==0||(normal&0x40000000)!=0||GetWindow(hwnd,4)!=IntPtr.Zero)return 4;
        original=GetWindowLongW(hwnd,EX);
        if((original&(Top|Pass|Layer|NoActivate|0x80))!=0)return 4;
        pulse=Stopwatch.GetTimestamp();var reader=new Thread(Listen);reader.IsBackground=true;reader.Start();
        IntPtr previous=GetForegroundWindow();var clock=Stopwatch.StartNew();bool changed=false;
        try {
            if(stop||!Ours()||(!direct&&!IsIconic(hwnd)))return 3;
            if(SetWindowLongW(hwnd,EX,original|Layer|Pass)==0 && GetWindowLongW(hwnd,EX)!=(original|Layer|Pass))return 5;
            changed=true;
            if(!SetLayeredWindowAttributes(hwnd,0,0,2))return 6;
            if(direct && GetForegroundWindow()==hwnd){
                // When a keyboard or automation action left focus in the browser,
                // transfer focus using normal Windows minimization before parking.
                ShowWindowAsync(hwnd,6);
                while(!IsIconic(hwnd)&&clock.ElapsedMilliseconds<300&&!stop)Thread.Sleep(10);
            }
            if(stop||!Ours())return 7;
            SwapOrder(-1);if(IsIconic(hwnd))ShowWindowAsync(hwnd,4);Thread.Sleep(22);
            while(IsIconic(hwnd)&&clock.ElapsedMilliseconds<750&&!stop)Thread.Sleep(12);
            if(!Ours()||stop||IsIconic(hwnd)||!SwapOrder(-1))return 7;
            Console.WriteLine("ready");Console.Out.Flush();
            bool wasBackground=false;
            while(!stop&&Ours()&&IsWindowVisible(hwnd)){
                if(Stopwatch.GetTimestamp()-Interlocked.Read(ref pulse)>Stopwatch.Frequency*5)break;
                if(IsIconic(hwnd)){bringBack=true;break;}
                if(GetForegroundWindow()!=hwnd)wasBackground=true;
                else if((wasBackground&&clock.ElapsedMilliseconds>250)||clock.ElapsedMilliseconds>550){bringBack=true;break;}
                else if(previous!=hwnd && previous!=IntPtr.Zero && IsWindowVisible(previous)&&!IsIconic(previous))SetForegroundWindow(previous);
                if((GetWindowLongW(hwnd,EX)&(Layer|Pass))!=(Layer|Pass))break;
                Thread.Sleep(35);
            }
        }finally{
            if(changed&&Ours()){
                SwapOrder(-2);Thread.Sleep(25);
            }
            if(changed&&Ours()){
                SetLayeredWindowAttributes(hwnd,0,255,2);
                SetWindowLongW(hwnd,EX,GetWindowLongW(hwnd,EX)&~(Layer|Pass|Top));
                if(bringBack){if(IsIconic(hwnd))ShowWindowAsync(hwnd,9);SwapOrder(0);SetForegroundWindow(hwnd);}
                else if(GetForegroundWindow()!=hwnd)SwapOrder(1);
            }
        }
        return 0;
    }
}
