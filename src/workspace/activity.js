'use strict';
const {spawn}=require('child_process'),path=require('path'),{createInterface}=require('readline');
// A single local worker owns WinRT objects. Suppress idle polls while locked,
// keep status in memory only, and never turn a missing heartbeat into success.
function summarize(raw,now,seen){
 const live=[],stale=[],ended=[];
 for(const line of raw.split(';')){
   const [start,finish,state,last]=line.split(',').map(Number);
   if(!start||start>now+3)continue;
   if(state===1){
     if(now-last>1800)continue;
     (now-last>300?stale:live).push(start);seen.add(start);
   }else if(seen.has(start)&&now-finish<22&&finish>0)ended.push({state,start,finish});
 }
 for(const t of seen)if(now-t>86400)seen.delete(t);
 const finish=ended.sort((a,b)=>b.finish-a.finish)[0];
 return {count:live.length,waiting:stale.length,start:Math.min(...(live.length?live:stale),now),finish:finish||null};
}
function attach(win,ipc,power){
 let child,reader,tick,restart,artId='',art='',locked=false,disposed=false,revision=0,seen=new Set(),media=null,agent=null,flags={},last='',due=0,busy=false,deadline=0,command='';
 function publish(){const obj={media,agent};const key=JSON.stringify(obj);if(last===key||win.isDestroyed())return;last=key;win.webContents.send('activity',obj)}
 function send(line){if(child?.stdin.writable)child.stdin.write(line+'\n')}
 function stop(){clearTimeout(restart);clearInterval(tick);revision++;busy=false;command='';reader?.close();reader=null;if(child){const old=child;child=null;old.stdin.end('quit\n');const timeout=setTimeout(()=>{if(old.exitCode===null&&!old.killed)old.kill()},3500);timeout.unref();old.once('exit',()=>clearTimeout(timeout))}}
 function reset(){stop();media=agent=null;artId=art='';seen.clear();publish();if(!locked&&!disposed&&(flags.music||flags.agent))start()}
 function start(){
   const tag=++revision;const proc=child=spawn(path.join(__dirname,'Activity.exe'),[],{windowsHide:true,stdio:['pipe','pipe','ignore']});
   proc.stdin.on('error',()=>{});const failed=()=>{if(tag!==revision)return;stop();agent=media=null;publish();if(!disposed&&!locked)restart=setTimeout(start,18000)};
   proc.once('error',failed);proc.once('exit',failed);
   reader=createInterface({input:proc.stdout});
   reader.on('line',line=>{
     if(tag!==revision)return;
     const [kind,code,playing,buttons,title,artist,source,mode,duration,origin,approx,speed]=line.split('|');
     if(kind==='art'&&flags.music){
       if(!flags.cover)return;
       if(playing?.length>2800000)return;
       try{
         const {nativeImage}=require('electron');let image=nativeImage.createFromBuffer(Buffer.from(playing,'base64'));
         if(image.isEmpty())return;
         const dim=image.getSize();if(dim.width>144||dim.height>144)image=image.resize(dim.width>=dim.height?{width:144}:{height:144});
         artId=code;art='data:image/jpeg;base64,'+image.toJPEG(88).toString('base64');
         if(media?.id===code&&media.art!==art){media.art=art;publish()}
       }catch{}return;
     }
     if(kind==='reject'){win.webContents.send('activity-reject');return}
     if(kind==='done'){busy=false;if(command)poll();return}
     if(kind==='agents'&&flags.agent&&code!=='busy'){
       const snap=summarize(code,Math.floor(Date.now()/1000),seen);agent=snap.count||snap.waiting||snap.finish?snap:null;
     }
     if(kind==='media'&&flags.music){
       const decode=s=>Buffer.from(s||'','base64').toString('utf8').replace(/[\u0000-\u001f]/g,' ').trim().slice(0,120);
       if(artId!==code)artId=art='';
       const old=media;
       media=/^\d+$/.test(code)&&/^[01]{3}$/.test(buttons)?{id:code,playing:playing==='1',buttons,title:decode(title),artist:decode(artist),source:decode(source),local:mode==='local',duration:Number(duration)||0,origin:Number(origin)||0,approx:approx==='1',speed:(Number(speed)||1000)/1000,art:artId===code?art:''}:null;
       if(media&&old?.id===code&&old.playing===media.playing&&media.speed===old.speed&&media.duration===old.duration&&Math.abs(media.origin-old.origin)<650)media.origin=old.origin;
     }
     publish();
   });
   function poll(){
     if(busy){if(Date.now()>deadline)failed();return}
     busy=true;deadline=Date.now()+9500;
     if(flags.agent&&Date.now()>=due){send('agents');due=Date.now()+2100}
     if(flags.music)send(command||'media');command='';send('flush');
   }
   proc.poll=poll;send('prefs:'+Number(flags.cover)+Number(flags.progress));due=0;tick=setInterval(poll,1150);poll();
 }
 ipc.on('activity-config',(e,c)=>{if(e.sender!==win.webContents)return;const next={music:!!c?.music,agent:!!c?.agent,cover:c?.cover!==false,progress:c?.progress!==false};if(next.music===flags.music&&next.agent===flags.agent){if(next.cover!==flags.cover||next.progress!==flags.progress){send('prefs:'+Number(next.cover)+Number(next.progress));if(!next.cover){art=artId='';if(media)media.art=''}flags=next}last='';publish();return}flags=next;reset()});
 ipc.on('activity-control',(e,cmd,id)=>{if(e.sender!==win.webContents||!media||media.id!==id||!(media.local?cmd==='open':['prev','toggle','next'].includes(cmd))||!child)return;command=cmd+':'+id;child.poll();const current=child;setTimeout(()=>{if(current===child&&!busy)child.poll()},390)});
 // Resume the media worker only once both blockers have cleared.
 let screenLocked=false,suspended=false;
 const check=()=>{const next=screenLocked||suspended;if(next===locked)return;locked=next;reset()};
 const events={'lock-screen':()=>{screenLocked=true;check()},'unlock-screen':()=>{screenLocked=false;check()},
  suspend:()=>{suspended=true;check()},resume:()=>{suspended=false;check()}};
 for(const [key,fn] of Object.entries(events))power.on(key,fn);
 win.on('closed',()=>{disposed=true;stop();for(const [key,fn] of Object.entries(events))power.off(key,fn)});
}
module.exports={summarize,attach};
