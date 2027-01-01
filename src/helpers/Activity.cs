using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading;
using Windows.Foundation;
using Windows.Media.Control;
using Player = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Hub = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

// Local-only status bridge. Exits when the parent's pipe closes.
class Activity {
 static T Finish<T>(IAsyncOperation<T> op) {
   var clock=Stopwatch.StartNew();
   while(op.Status==AsyncStatus.Started){if(clock.ElapsedMilliseconds>1700){op.Cancel();throw new TimeoutException();}Thread.Sleep(12);}
   return op.GetResults();
 }
 static Hub hub;static Player player;static int serial;static string previous="",lastKey="";
 static string Pack(string s){s=(s??"").Trim();return Convert.ToBase64String(Encoding.UTF8.GetBytes(s.Substring(0,Math.Min(160,s.Length))));}
 static bool wantArt=true,wantTime=true;
 static string localKey="";static int localId;
 static bool IsCloud(Player p){return p!=null&&String.Equals(p.SourceAppUserModelId,"cloudmusic.exe",StringComparison.OrdinalIgnoreCase);}
 static bool Running(Player p){return p!=null&&p.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;}
 static Player Choose(){
   if(hub==null)hub=Finish(Hub.RequestAsync());
   Player current=hub.GetCurrentSession(),first=null,cloud=null;
   foreach(var p in hub.GetSessions()){
     if(IsCloud(p)){
       if(Running(p))return p;
       if(p.GetPlaybackInfo().PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)cloud=p;
     }
     if(first==null&&Running(p))first=p;
   }
   // A paused music card must stay controllable even if a web video is running.
   if(cloud!=null)return cloud;
   return Running(current)?current:first??cloud??current;
 }

 static string Media(string command){
   string native="none";
   if(command.StartsWith("open:")){
     if(localKey.Length==0||command!="open:"+localId||!LocalPlayer.Open())Console.WriteLine("reject");
     command="";
   }
   try{native=SystemMedia(command);}catch{hub=null;player=null;if(command!="")Console.WriteLine("reject");}
   string title,artist,source;
   if(native.IndexOf("|1|",StringComparison.Ordinal)<0&&!IsCloud(player)&&LocalPlayer.Playing(out title,out artist,out source)){
     string key=source+"\n"+title+"\n"+artist;
     if(key!=localKey||player!=null){localId=++serial;localKey=key;player=null;}
     return localId+"|1|000|"+Pack(title)+"|"+Pack(artist)+"|"+Pack(source)+"|local";
   }
   localKey="";return native;
 }
 static long Now(){return (DateTime.UtcNow.Ticks-621355968000000000L)/10000;}
 static long startMs,pausedAt,duration,checkAt,artAt,lastHistory,observedAt,firstSeen;
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_bind_text16(IntPtr st,int i,[MarshalAs(UnmanagedType.LPWStr)]string text,int len,IntPtr life);
 static int artChecks;static string art="",lastTitle="";
 static string Cover(Windows.Storage.Streams.IRandomAccessStreamReference thumb){
   if(thumb==null)return "";
   using(var s=Finish(thumb.OpenReadAsync())){
     if(s.Size<16||s.Size>2097152)return "";
     using(var rd=new Windows.Storage.Streams.DataReader(s.GetInputStreamAt(0))){
       uint count=Finish(rd.LoadAsync((uint)s.Size));if(count!=s.Size)return "";
       var b=new byte[count];rd.ReadBytes(b);
       if(!((b[0]==255&&b[1]==216)||(b[0]==137&&b[1]==80)))return "";
       return Convert.ToBase64String(b);
     }
   }
 }
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text16(IntPtr st,int i);
 static string Col(IntPtr st,int i){return Marshal.PtrToStringUni(sqlite3_column_text16(st,i))??"";}
 // Read the latest play timestamp if it matches. Otherwise only look up
 // duration by the current track metadata. No audio files or network calls.
 static void ReadClock(string title,string artist,long now){
   string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NetEase","CloudMusic","Library","webdb.dat");
   if(!File.Exists(path))return;
   IntPtr db=IntPtr.Zero,st=IntPtr.Zero;
   try{
     if(sqlite3_open_v2(Utf(path),out db,1,IntPtr.Zero)!=0)return;
     const string query="SELECT playtime,json_extract(jsonStr,'$.duration'),json_extract(jsonStr,'$.name'),json_extract(jsonStr,'$.artists[0].name') FROM historyTracks WHERE playtime=(SELECT max(playtime) FROM historyTracks) LIMIT 1";
     if(sqlite3_prepare_v2(db,Utf(query),-1,out st,IntPtr.Zero)!=0||sqlite3_step(st)!=100)return;
     long at=sqlite3_column_int64(st,0),len=sqlite3_column_int64(st,1);string name=Col(st,2),who=Col(st,3);
     if(!String.Equals(title.Trim(),name.Trim(),StringComparison.OrdinalIgnoreCase)||who.Length==0||artist.IndexOf(who,StringComparison.OrdinalIgnoreCase)<0||len<1000||len>86400000||at>now+2000){
       if(duration>0&&startMs!=0)return;
       sqlite3_finalize(st);st=IntPtr.Zero;
       if(startMs==0&&observedAt==0){
         if(sqlite3_prepare_v2(db,Utf("SELECT MAX(updateTime) FROM playingCount"),-1,out st,IntPtr.Zero)==0&&sqlite3_step(st)==100){
           long recent=sqlite3_column_int64(st,0);if(recent>0&&recent<=firstSeen&&firstSeen-recent<360000)startMs=recent;
         }
         if(st!=IntPtr.Zero){sqlite3_finalize(st);st=IntPtr.Zero;}
       }
       const string lookup="SELECT json_extract(jsonStr,'$.duration') FROM dbTrack WHERE json_valid(jsonStr) AND json_extract(jsonStr,'$.name')=?1 AND instr(?2,json_extract(jsonStr,'$.artists[0].name'))>0 LIMIT 1";
       if(title.Length==0||artist.Length==0||sqlite3_prepare_v2(db,Utf(lookup),-1,out st,IntPtr.Zero)!=0)return;
       if(sqlite3_bind_text16(st,1,title,-1,new IntPtr(-1))!=0||sqlite3_bind_text16(st,2,artist,-1,new IntPtr(-1))!=0||sqlite3_step(st)!=100)return;
       long meta=sqlite3_column_int64(st,0);
       if(meta>1000&&meta<86400000){
         duration=meta;if(startMs==0)startMs=observedAt;
         if(startMs>0&&firstSeen-startMs>=meta)startMs=0;
       }
       return;
     }
     if(at!=lastHistory){
       if(now-at<len&&observedAt==0&&at>=firstSeen-len)startMs=Math.Min(now,at);
       else if(lastHistory!=0&&at>lastHistory&&now-at<15000)startMs=at;
       else if(startMs==0)startMs=observedAt;
       lastHistory=at;
     }
     duration=len;
   }finally{if(st!=IntPtr.Zero)sqlite3_finalize(st);if(db!=IntPtr.Zero)sqlite3_close(db);}
 }
 static string Clock(Player p,bool play,string title,string artist,long now){
   try{
     var t=p.GetTimelineProperties();long length=(long)(t.EndTime-t.StartTime).TotalMilliseconds;
     if(length>0&&length<86400000){
       long pos=(long)(t.Position-t.StartTime).TotalMilliseconds;
       double rate=p.GetPlaybackInfo().PlaybackRate??1.0;
       long stamp=(t.LastUpdatedTime.UtcTicks-621355968000000000L)/10000;
       if(play&&now>stamp&&now-stamp<86400000)pos+=(long)((now-stamp)*rate);
       if(rate<.01||rate>16)rate=1;
       long origin=play?now-(long)(Math.Max(0,Math.Min(length,pos))/rate):Math.Max(0,pos);
       return length+"|"+origin+"|0|"+Math.Round(rate*1000);
     }
   }catch{}
   if(!IsCloud(p))return "0|-1|0|1000";
   if(startMs==0&&observedAt!=0)startMs=observedAt;
   if(now>=checkAt){try{ReadClock(title,artist,now);}catch{}checkAt=now+(duration==0?(now-firstSeen>40000?12000:3200):15000);}
   if(!play&&pausedAt==0)pausedAt=now;
   if(play&&pausedAt!=0){if(startMs>0)startMs+=now-pausedAt;pausedAt=0;}
   if(startMs==0)return duration+"|-1|1|1000";
   return duration+"|"+(play?startMs:Math.Max(0,pausedAt-startMs))+"|1|1000";
 }
 static string SystemMedia(string command){
   Player p=Choose();
   if(p==null){player=null;lastKey="";art="";if(command!="")Console.WriteLine("reject");return "none";}
   var info=p.GetPlaybackInfo();bool play=info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
   if(!play&&info.PlaybackStatus!=GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused){player=null;return "none";}
   var data=Finish(p.TryGetMediaPropertiesAsync());var ctl=info.Controls;
   string title=data.Title??"",artist=data.Artist??"",key=p.SourceAppUserModelId+"\n"+title+"\n"+artist;
   long now=Now();bool changed=key!=lastKey||player==null;
   if(changed){
     observedAt=IsCloud(p)&&IsCloud(player)&&lastTitle!=title?now:0;
     firstSeen=now;serial++;lastKey=key;player=p;lastTitle=title;
     checkAt=lastHistory=startMs=pausedAt=duration=0;artAt=now;artChecks=0;art="";
   }
   bool toggle=ctl.IsPlayPauseToggleEnabled||(play?ctl.IsPauseEnabled:ctl.IsPlayEnabled);
   if(command.Length!=0){
     bool ok=false;
     if(command=="prev:"+serial&&ctl.IsPreviousEnabled){ok=Finish(p.TrySkipPreviousAsync());if(ok&&IsCloud(p)){startMs=now;if(!play)pausedAt=now;}}
     if(command=="next:"+serial&&ctl.IsNextEnabled)ok=Finish(p.TrySkipNextAsync());
     if(command=="toggle:"+serial&&toggle)ok=ctl.IsPlayPauseToggleEnabled?Finish(p.TryTogglePlayPauseAsync()):play?Finish(p.TryPauseAsync()):Finish(p.TryPlayAsync());
     if(!ok)Console.WriteLine("reject");else {Thread.Sleep(130);return SystemMedia("");}
   }
   if(wantArt&&artChecks<4&&now>=artAt){
     try{string b=Cover(data.Thumbnail);if(b.Length!=0)art=b;}catch{}
     artChecks++;artAt=now+(artChecks==1?1450:4500);if(art.Length>0&&artChecks>=2)artChecks=4;
     if(art.Length!=0)Console.WriteLine("art|"+serial+"|"+art);
     art="";
   }
   return serial+"|"+(play?"1":"0")+"|"+(ctl.IsPreviousEnabled?"1":"0")+(toggle?"1":"0")+(ctl.IsNextEnabled?"1":"0")+"|"+Pack(title)+"|"+Pack(artist)+"|"+Pack(IsCloud(p)?"网易云音乐":"")+"|system|"+(wantTime?Clock(p,play,title,artist,now):"0|-1|0|1000");
 }
 const string Lib="winsqlite3.dll";
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open_v2(byte[] name,out IntPtr db,int flags,IntPtr vfs);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int n,out IntPtr stmt,IntPtr rest);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr stmt);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr stmt);
 [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)]static extern long sqlite3_column_int64(IntPtr stmt,int col);
 static byte[] Utf(string s){return Encoding.UTF8.GetBytes(s+"\0");}
 static string Agents(){
   string root=Environment.GetEnvironmentVariable("CODEX_HOME");
   if(String.IsNullOrEmpty(root))root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
   string dbFile=Path.Combine(root,"thread_history_1.sqlite");if(!File.Exists(dbFile))return "missing";
   long start=long.MaxValue;
   foreach(var p in Process.GetProcessesByName("codex"))using(p){try{start=Math.Min(start,(p.StartTime.ToUniversalTime().Ticks-621355968000000000L)/10000000L);}catch{}}
   if(start==long.MaxValue)return "none";
   // Query only lifecycle fields. No prompt, response, title or path is returned.
   string sql=@"SELECT started_at,coalesce(completed_at,0),case status when 'inProgress' then 1 when 'completed' then 2 when 'failed' then 3 else 4 end,
    case when status='inProgress' then coalesce((select i.created_at_ms/1000 from thread_items i where i.thread_id=t.thread_id and i.turn_id=t.turn_id order by i.rollout_ordinal desc limit 1),started_at) else 0 end
    from thread_turns t where started_at >= max(strftime('%s','now')-86400,"+(start-3)+@") and (status='inProgress' or completed_at>strftime('%s','now')-30) order by started_at desc limit 32";
   IntPtr db=IntPtr.Zero,st=IntPtr.Zero;
   try{
     if(sqlite3_open_v2(Utf(dbFile),out db,1,IntPtr.Zero)!=0||sqlite3_prepare_v2(db,Utf(sql),-1,out st,IntPtr.Zero)!=0)return "unavailable";
     var rows=new List<string>();int rc;
     while((rc=sqlite3_step(st))==100)rows.Add(sqlite3_column_int64(st,0)+","+sqlite3_column_int64(st,1)+","+sqlite3_column_int64(st,2)+","+sqlite3_column_int64(st,3));
     if(rc!=101)return "busy";
     return rows.Count==0?"none":String.Join(";",rows);
   }finally{if(st!=IntPtr.Zero)sqlite3_finalize(st);if(db!=IntPtr.Zero)sqlite3_close(db);}
 }
 static void Main(){
   Console.OutputEncoding=new UTF8Encoding(false);
   string line;
   while((line=Console.ReadLine())!=null){
     if(line=="quit")return;
     if(line=="flush"){Console.WriteLine("done");continue;}
     try{
       if(line.StartsWith("prefs:")&&line.Length==8){wantArt=line[6]=='1';wantTime=line[7]=='1';artAt=checkAt=0;artChecks=0;previous="";continue;}
       if(line=="agents"){Console.WriteLine("agents|"+Agents());continue;}
       if(line=="off"){hub=null;player=null;lastKey="";previous="";continue;}
       var s=Media(line=="media"?"":line);if(s!=previous||line!="media"){previous=s;Console.WriteLine("media|"+s);}
     }catch{if(line=="agents")Console.WriteLine("agents|unavailable");else{hub=null;player=null;previous="";Console.WriteLine("media|unavailable");}}
   }
 }
}
