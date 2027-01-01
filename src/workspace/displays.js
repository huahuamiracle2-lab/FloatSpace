'use strict';
// One transparent client spans physical work areas. Windows reports one DPI for
// this HWND, even if a second monitor has a different DPI. Map from its real
// client origin, never multiply each monitor's virtual desktop origin by DPI.
const k=require('koffi'),u=k.load('user32.dll');
const info=u.func('int GetMonitorInfoW(uintptr_t,void*)');
const from=u.func('uintptr_t MonitorFromRect(void*,uint32_t)');
const rect=u.func('int GetClientRect(uintptr_t,void*)');
const origin=u.func('int ClientToScreen(uintptr_t,void*)');
const cursor=u.func('int GetCursorPos(void*)');
const position=u.func('int SetWindowPos(uintptr_t,uintptr_t,int,int,int,int,uint32_t)');
function union(list){
 const x=Math.min(...list.map(m=>m.x)),y=Math.min(...list.map(m=>m.y));
 return {x,y,width:Math.max(...list.map(m=>m.x+m.width))-x,height:Math.max(...list.map(m=>m.y+m.height))-y};
}
function read(screen){
 const primary=screen.getPrimaryDisplay().id,seen=new Set(),areas=[];
 for(const d of screen.getAllDisplays()){
   const b=d.bounds,p=screen.dipToScreenPoint({x:Math.round(b.x+b.width/2),y:Math.round(b.y+b.height/2)});
   const h=from(new Int32Array([p.x,p.y,p.x+1,p.y+1]),2),a=new Int32Array(10);a[0]=40;
   if(!h||seen.has(h)||!info(h,a)||a[7]<=a[5]||a[8]<=a[6])continue;
   seen.add(h);areas.push({id:String(d.id),primary:d.id===primary,x:a[5],y:a[6],width:a[7]-a[5],height:a[8]-a[6],dpi:d.scaleFactor});
 }
 if(!areas.length){const d=screen.getPrimaryDisplay(),r=screen.dipToScreenRect(null,d.workArea);areas.push({...r,id:String(d.id),primary:true,dpi:d.scaleFactor})}
 return areas.sort((a,b)=>Number(b.primary)-Number(a.primary)||a.x-b.x||a.y-b.y);
}
function local(areas,base,s){return areas.map(a=>({id:a.id,primary:a.primary,x:(a.x-base.x)/s,y:(a.y-base.y)/s,w:a.width/s,h:a.height/s,ratio:a.dpi/s}))}
function attach(win,screen){
 const hwnd=win.getNativeWindowHandle().readBigUInt64LE();let areas=[],base,scale=1,timer,settle;
 function metrics(){const r=new Int32Array(4),p=new Int32Array(2);if(!origin(hwnd,p)||!rect(hwnd,r))return union(areas);return {x:p[0],y:p[1],width:r[2],height:r[3]}}
 function active(){const p=new Int32Array(2);cursor(p);return (areas.find(a=>p[0]>=a.x&&p[0]<a.x+a.width&&p[1]>=a.y&&p[1]<a.y+a.height)||areas[0]).id}
 function send(){if(win.isDestroyed())return;base=metrics();win.webContents.send('displays',{regions:local(areas,base,scale),cursor:active(),scale})}
 function fit(){
   if(win.isDestroyed())return;
   areas=read(screen);const b=union(areas),m=metrics();
   if(Object.keys(b).some(key=>m[key]!==b[key]))position(hwnd,0,b.x,b.y,b.width,b.height,0x214);
   base=metrics();scale=screen.getDisplayMatching(win.getBounds()).scaleFactor||1;send();
   clearTimeout(settle);settle=setTimeout(()=>{if(win.isDestroyed())return;const now=metrics();if(Object.keys(b).some(key=>now[key]!==b[key]))position(hwnd,0,b.x,b.y,b.width,b.height,0x214);send()},180);
 }
 function physical(values){if(!Array.isArray(values)||values.length!==4||!values.every(Number.isFinite))return null;return values.map((v,i)=>(i%2?base.y:base.x)+Math.round(v*scale))}
 function ratio(dpr){if(Number.isFinite(dpr)&&dpr>=.5&&dpr<=6&&dpr!==scale){scale=dpr;send()}}
 function later(){clearTimeout(timer);timer=setTimeout(fit,90)}
 const events=['display-added','display-removed','display-metrics-changed'];events.forEach(e=>screen.on(e,later));
 win.on('closed',()=>{clearTimeout(timer);clearTimeout(settle);events.forEach(e=>screen.removeListener(e,later))});
 fit();return {active,send,fit,ratio,physical,get scale(){return scale}};
}
module.exports={attach,union,local,read};
