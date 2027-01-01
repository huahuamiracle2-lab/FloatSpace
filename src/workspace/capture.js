'use strict';
const {desktopCapturer,ipcMain,globalShortcut,powerMonitor,screen,nativeImage,clipboard,dialog,app}=require('electron');
const path=require('path'),fs=require('fs'),{spawn}=require('child_process');
const user=require('koffi').load('user32.dll');
const getThread=user.func('uint32_t GetWindowThreadProcessId(uintptr_t,void *)');
const minimized=user.func('int IsIconic(uintptr_t)');
const visible=user.func('int IsWindowVisible(uintptr_t)');
const winClass=user.func('int GetClassNameW(uintptr_t,void *,int)');
function systemCover(hwnd){const buf=Buffer.alloc(256);const n=winClass(hwnd,buf,128);return !n||buf.toString('utf16le',0,2*n)==='LockScreenBackstopFrame'}
const foreground=user.func('int SetForegroundWindow(uintptr_t)');
const show=user.func('int ShowWindowAsync(uintptr_t,int)');
function identity(hwnd){const pid=Buffer.alloc(4);const tid=getThread(hwnd,pid);return tid?pid.readUInt32LE()+':'+tid:''}
function state(s){return !s||!s.owner||s.owner!==identity(s.hwnd)||!visible(s.hwnd)?'lost':minimized(s.hwnd)?'mini':'ok'}
function png(bytes){
 if(!(bytes instanceof Uint8Array)||bytes.length<24||bytes.length>64*1024*1024)return null;
 const b=Buffer.from(bytes);if(b.readUInt32BE(0)!==0x89504e47||b.readUInt32BE(16)>8192||b.readUInt32BE(20)>8192)return null;
 return b;
}
function readCrop(bytes){
 return new Promise(resolve=>{
   const proc=spawn(path.join(__dirname,'ReadCrop.exe'),[],{windowsHide:true,timeout:6000,stdio:['pipe','pipe','ignore']});
   let data='';proc.stdout.setEncoding('utf8');proc.stdout.on('data',s=>data+=s);
   proc.on('error',()=>resolve(null));proc.stdin.on('error',()=>{});
   proc.on('close',code=>resolve(code===0?data.replace(/([\u3400-\u9fff]) +(?=[\u3400-\u9fff])/g,'$1'):null));proc.stdin.end(bytes);
 });
}
module.exports=function setup(overlay,send,testing,monitors,resident){
 const wc=overlay.webContents,choices=new Map(),sessions=new Map();let pick=null,revision=0,screenLocked=false,suspended=false,importInterrupted=false;
 const compositor=require('./compositor')(overlay,monitors,identity,s=>state(s)!=='lost');
 app.on('before-quit',compositor.stop);
 // One reversible background lease per HWND, shared by all its active crops.
 const leases=new Map();
 const style=user.func('int GetWindowLongW(uintptr_t,int)');
 const ancestor=user.func('uintptr_t GetAncestor(uintptr_t,uint32_t)');
 const getOwner=user.func('uintptr_t GetWindow(uintptr_t,uint32_t)');
 function canPark(s){
   // No process name or browser class list. Only ordinary, independent top-level windows.
   const h=s.hwnd,ex=style(h,-20),normal=style(h,-16);
   return !!(normal&0x20000)&&!(normal&0x40000000)&&!(ex&0x080800a8)&&ancestor(h,2)===h&&!getOwner(h,4);
 }
 function restore(h,show=false){
   const entry=leases.get(h);if(!entry)return Promise.resolve();
   if(!entry.ending){entry.ending=true;clearInterval(entry.ping);entry.child.stdin.end(show?'show\n':'end\n')}
   return entry.done;
 }
 function restoreAll(){for(const h of leases.keys())restore(h)}
 function keepWindow(s,direct=false){
   const h=s.hwnd;if(leases.has(h))return;
   const child=spawn(path.join(__dirname,'LiveWindow.exe'),[String(h),...s.owner.split(':'),direct?'direct':'minimized'],{windowsHide:true,stdio:['pipe','pipe','ignore']});
   let finish;const entry={child,owner:s.owner,ready:false,ending:false,done:new Promise(r=>finish=r)};
   leases.set(h,entry);child.stdin.on('error',()=>{});
   entry.ping=setInterval(()=>{if(!entry.ending&&child.stdin.writable)child.stdin.write('.\n')},900);
   child.stdout.on('data',()=>{entry.ready=true});
   const exited=()=>{
     clearInterval(entry.ping);finish();if(leases.get(h)!==entry)return;leases.delete(h);
     if(!entry.ending&&!entry.ready&&state(s)==='mini'&&[...sessions.values()].includes(s))compositor.background(s);
   };
   child.once('error',exited);child.once('close',exited);
 }
 app.on('before-quit',restoreAll);overlay.on('closed',restoreAll);wc.on('render-process-gone',restoreAll);
 wc.on('did-start-loading',restoreAll);
 handle('park',async key=>{
   const s=sessions.get(key);if(state(s)!=='ok'||!s.parkable||leases.has(s.hwnd))return false;
   if(!overlay.isFocused()){overlay.focus();await new Promise(r=>setTimeout(r,80))}
   if(sessions.get(key)!==s||state(s)!=='ok')return false;
   keepWindow(s,true);return true;
 });
 handle('showAll',()=>Promise.all([...leases.keys()].map(h=>restore(h,true))));

 if(resident)handle('nativeSource',async(hwnd,pid,tid,dim,rect)=>{
   const before=revision;
   if(importInterrupted||!Number.isSafeInteger(hwnd)||identity(hwnd)!==pid+':'+tid||systemCover(hwnd)||!visible(hwnd)||minimized(hwnd))return null;
   const [w,h]=dim,[x,y,c,d]=rect;if(![w,h,x,y,c,d].every(Number.isInteger)||x<0||y<0||c<10||d<8||x+c>w||y+d>h)return null;
   const sources=await desktopCapturer.getSources({types:['window'],thumbnailSize:{width:0,height:0},fetchWindowIcons:false});
   const source=sources.find(v=>v.id.startsWith('window:')&&Number(v.id.split(':')[1])===hwnd);
   if(importInterrupted||before!==revision||!source||identity(hwnd)!==pid+':'+tid)return null;
   const s={source,hwnd,owner:identity(hwnd)};choices.set(source.id,s);
   return {id:source.id,name:source.name,parkable:canPark(s),box:[0,0,w,h],area:[x/w,y/h,c/w,d/h]};
 });
 handle('suggest',(x,y)=>compositor.suggest(x,y));
 handle('select',async css=>{
   const ticket=++revision;pick=null;choices.clear();
   const hit=compositor.resolve(css);if(!hit)return null;
   const {hwnd,box,area}=hit,owner=identity(hwnd);if(systemCover(hwnd))return null;
   const sources=await desktopCapturer.getSources({types:['window'],thumbnailSize:{width:0,height:0},fetchWindowIcons:false});
   const source=sources.find(v=>v.id.startsWith('window:')&&Number(v.id.split(':')[1])===hwnd);
   const s={source,owner,hwnd,box};
   if(!source||ticket!==revision||state(s)!=='ok'||!compositor.stillAt(s)||compositor.resolve(css)?.hwnd!==hwnd)return null;
   choices.set(source.id,s);
   const [x,y,X,Y]=box,[l,t,r,b]=area;
   return {id:source.id,name:source.name||'实时剪取',parkable:canPark(s),box,area:[Math.max(0,l-x)/(X-x),Math.max(0,t-y)/(Y-y),(Math.min(r,X)-Math.max(l,x))/(X-x),(Math.min(b,Y)-Math.max(t,y))/(Y-y)]};
 });
 // Checking an individual crop must not modify background state on other windows.
 handle('valid',key=>state(sessions.get(key))==='ok');
 handle('fork',(key,next)=>{
   const s=sessions.get(key);
   if(state(s)!=='ok'||typeof next!=='string'||sessions.has(next)||!/^[-0-9a-f]{36}$/.test(next))return false;
   sessions.set(next,{hwnd:s.hwnd,owner:s.owner,parkable:s.parkable});return true;
 });
 handle('surface',(key,css,area,size,clean)=>{
   if(!css){compositor.release(key);return false}
   const s=sessions.get(key);if(!s)return false;
   const success=compositor.attach(key,s,css,area,size,!!clean);if(!success)compositor.release(key);return success;
 });
 handle('prepare',()=>{if(!testing){overlay.show();overlay.focus()}});
 function handle(key,fn){ipcMain.handle('cut:'+key,(e,...args)=>{if(e.sender!==wc||e.senderFrame!==wc.mainFrame)return;
  if((screenLocked||suspended)&&key!=='release'&&key!=='cancel')return key==='list'||key==='status'?[]:null;
  return fn(...args)})}
 handle('list',async()=>{
   const ticket=++revision;pick=null;choices.clear();if(!testing){overlay.show();overlay.focus()}
   const sources=await desktopCapturer.getSources({types:['window'],thumbnailSize:{width:0,height:0},fetchWindowIcons:true});
   if(ticket!==revision)return [];
   const list=[];
   for(const source of sources){
     const hwnd=Number(source.id.split(':')[1]);if(!hwnd||!source.id.startsWith('window:')||!source.name.trim()||systemCover(hwnd))continue;
     const owner=identity(hwnd);if(leases.has(hwnd)||!owner||owner.startsWith(process.pid+':'))continue;
     const s={hwnd,owner,source},status=state(s);if(status==='lost')continue;
     choices.set(source.id,s);const icon=source.appIcon;
     list.push({id:source.id,name:source.name,parkable:canPark(s),mini:status==='mini',icon:icon&&!icon.isEmpty()?icon.resize({width:48}).toDataURL():''});
   }
   return list.sort((a,b)=>Number(a.mini)-Number(b.mini));
 });
 handle('pick',(id,key)=>{
   const s=choices.get(id);if(state(s)!=='ok'||!compositor.stillAt(s)||typeof key!=='string'||sessions.has(key))return false;
   pick={s,key,until:Date.now()+6000};return true;
 });
 const eligible=()=>pick&&Date.now()<pick.until&&state(pick.s)==='ok'&&compositor.stillAt(pick.s);
 wc.session.setPermissionRequestHandler((page,permission,cb,details)=>cb(Boolean(page===wc&&permission==='media'&&eligible()&&!details.mediaTypes?.includes('audio'))));
 wc.session.setDisplayMediaRequestHandler((request,cb)=>{
   if(request.frame!==wc.mainFrame||request.audioRequested||!request.videoRequested||!eligible())return cb({});
   const {s,key}=pick;pick=null;sessions.set(key,{hwnd:s.hwnd,owner:s.owner,parkable:canPark(s)});cb({video:s.source});
 });
 handle('cancel',()=>{revision++;choices.clear();pick=null});
 handle('release',key=>{if(pick?.key===key)pick=null;compositor.release(key);const s=sessions.get(key);sessions.delete(key);if(s&&![...sessions.values()].some(v=>v.hwnd===s.hwnd))restore(s.hwnd)});
 handle('status',(keys,keep=[],video=true)=>{
   if(!Array.isArray(keys)||!Array.isArray(keep))return [];
   const enabled=new Set(keep.map(k=>sessions.get(k)?.hwnd));
   for(const [h,entry] of leases)if(!video||!enabled.has(h)||entry.owner!==identity(h))restore(h);
   return keys.map(key=>{
   const s=sessions.get(key),current=state(s);
   if(current==='mini'&&Array.isArray(keep)&&keep.includes(key)){
     if(!s.attempt){s.attempt=Date.now();if(video&&s.parkable)keepWindow(s);else compositor.background(s)}
     if(Date.now()-s.attempt<950)return 'pending';
   }
   if(current==='ok'&&s.attempt)s.attempt=0;
   const lease=leases.get(s?.hwnd);
   if(current==='ok'&&lease&&!lease.ending)return lease.ready?'video':'pending';
   return current;
   });
 });
 handle('return',async key=>{
   const s=sessions.get(key);if(state(s)==='lost')return false;
   await restore(s.hwnd,true);if(state(s)==='lost')return false;
   if(minimized(s.hwnd)){show(s.hwnd,9);await new Promise(r=>setTimeout(r,120))}
   return state(s)==='ok'&&!!foreground(s.hwnd);
 });
 // Clipboard access is explicit, scoped to the overlay, and never polls.
 handle('pasteImage',()=>{
   try{
     const image=clipboard.readImage();if(image.isEmpty())return {error:'empty'};
     const {width,height}=image.getSize();if(!width||!height||width>8192||height>8192||width*height>17000000)return {error:'large'};
     const bytes=image.toPNG();return png(bytes)?{bytes}:{error:'large'};
   }catch{return {error:'read'}}
 });
 handle('image',async(op,bytes)=>{
   const b=png(bytes);if(!b)return false;
   if(op==='read')return readCrop(b);
   if(op==='copy'){const image=nativeImage.createFromBuffer(b);if(image.isEmpty())return false;clipboard.writeImage(image);return true}
   if(op==='save'){
     const result=await dialog.showSaveDialog(overlay,{title:'保存剪取画面',defaultPath:'FloatSpace-'+Date.now()+'.png',filters:[{name:'PNG 图片',extensions:['png']}]});
     if(result.canceled)return 'cancel';await fs.promises.writeFile(result.filePath,b);return true;
   }
   return false;
 });
 function interrupt(){importInterrupted=true;restoreAll();compositor.stop();pick=null;choices.clear();sessions.clear();revision++;wc.send('ui','stopLive')}
 powerMonitor.on('lock-screen',()=>{screenLocked=true;interrupt()});powerMonitor.on('unlock-screen',()=>{screenLocked=false});
 powerMonitor.on('suspend',()=>{suspended=true;interrupt()});powerMonitor.on('resume',()=>{suspended=false});
 const hot=!resident&&!testing&&globalShortcut.register('Control+Shift+1',()=>send('cut'));
 app.on('will-quit',()=>globalShortcut.unregisterAll());return hot;
};
