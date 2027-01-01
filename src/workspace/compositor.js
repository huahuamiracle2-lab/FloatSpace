'use strict';
// Only window geometry is inspected during a drag. No desktop stream is opened.
const k=require('koffi'), u=k.load('user32.dll'),d=k.load('dwmapi.dll'),g=k.load('gdi32.dll');
const attr=d.func('int DwmGetWindowAttribute(uintptr_t,uint32_t,void*,uint32_t)');
const rect=u.func('int GetWindowRect(uintptr_t,void *)');
const first=u.func('uintptr_t GetTopWindow(uintptr_t)'),next=u.func('uintptr_t GetWindow(uintptr_t,uint32_t)');
const iconic=u.func('int IsIconic(uintptr_t)'),visible=u.func('int IsWindowVisible(uintptr_t)');
const exStyle=u.func('int GetWindowLongW(uintptr_t,int)');
const create=u.func('uintptr_t CreateWindowExW(uint32_t,str16,str16,uint32_t,int,int,int,int,uintptr_t,uintptr_t,uintptr_t,uintptr_t)');
const destroy=u.func('int DestroyWindow(uintptr_t)');
const move=u.func('int SetWindowPos(uintptr_t,uintptr_t,int,int,int,int,uint32_t)');
const setRegion=u.func('int SetWindowRgn(uintptr_t,uintptr_t,int)');
const round=g.func('uintptr_t CreateRoundRectRgn(int,int,int,int,int,int)'),free=g.func('int DeleteObject(uintptr_t)');
const reg=d.func('int DwmRegisterThumbnail(uintptr_t,uintptr_t,void*)');
const query=d.func('int DwmQueryThumbnailSourceSize(uintptr_t,void*)');
const update=d.func('int DwmUpdateThumbnailProperties(uintptr_t,void*)');
const unregister=d.func('int DwmUnregisterThumbnail(uintptr_t)');
const show=u.func('int ShowWindowAsync(uintptr_t,int)');
const front=u.func('uintptr_t GetForegroundWindow()');
const focus=u.func('int SetForegroundWindow(uintptr_t)');
function bounds(hwnd){
 const r=new Int32Array(4);
 if(attr(hwnd,9,r,16)!==0&&!rect(hwnd,r))return null;
 return r[2]>r[0]&&r[3]>r[1]?[...r]:null;
}
const same=(r,t)=>r&&t&&r.every((v,i)=>Math.abs(v-t[i])<=1);
module.exports=function windows(overlay,monitors,identity,valid){
 const owner=overlay.getNativeWindowHandle().readBigUInt64LE(),windows=new Map(),parking=new Map();
 const physical=monitors.physical;
 function resolve(css){
   const area=physical(css);if(!area)return null;
   const [l,t,r,b]=area;if(r-l<10||b-t<8)return null;
   const ids=new Set(),cloak=new Int32Array(1);
   for(let h=first(0);h&&!ids.has(h)&&ids.size<2000;h=next(h,2)){
     ids.add(h);if(!visible(h)||iconic(h)||identity(h).startsWith(process.pid+':'))continue;
     if(attr(h,14,cloak,4)===0&&cloak[0])continue;
     const box=bounds(h);if(!box)continue;
     const [x,y,X,Y]=box;
     if(Math.min(r,X)-Math.max(l,x)<2||Math.min(b,Y)-Math.max(t,y)<2)continue;
     if((exStyle(h,-20)&0x80020)===0x80020)continue;
     if(l<x-1||r>X+1||t<y-1||b>Y+1)return null;
     return {hwnd:h,box,area};
   }
   return null;
 }
 const childAt=u.func('uintptr_t ChildWindowFromPointEx(uintptr_t,int64_t,uint32_t)');
 const toClient=u.func('int ScreenToClient(uintptr_t,void*)');
 function suggest(x,y){
   if(!Number.isFinite(x)||!Number.isFinite(y))return [];
   const pt=physical([x,y,x,y]),base=physical([0,0,0,0]),z=monitors.scale;
   const hit=resolve([x-5,y-4,x+6,y+5]);if(!hit)return [];
   let hwnd=hit.hwnd,b=hit.box;const result=[];
   for(let i=0;i<14;i++){
     if(b[2]-b[0]<26||b[3]-b[1]<20)break;
     const crop=b.map((v,i)=>(v-base[i%2])/z);
     if(!result.length||result[0].some((v,j)=>Math.abs(v-crop[j])>3))result.unshift(crop);
     const a=new Int32Array(pt.slice(0,2));if(!toClient(hwnd,a))break;
     const next=childAt(hwnd,Buffer.from(a.buffer).readBigInt64LE(),7);if(!next||next===hwnd)break;
     const r=new Int32Array(4);if(!rect(next,r))break;hwnd=next;
     b=[Math.max(b[0],r[0]),Math.max(b[1],r[1]),Math.min(b[2],r[2]),Math.min(b[3],r[3])];
   }return result;
 }
 function release(key){
   const slot=windows.get(key);if(!slot)return;
   unregister(slot.id);destroy(slot.h);windows.delete(key);
 }
 function clear(){for(const key of windows.keys())release(key)}
 function attach(key,s,css,area,size,clean){
   if(!valid(s)||iconic(s.hwnd)||!overlay.isVisible()||!overlay.isAlwaysOnTop())return false;
   if(!Array.isArray(area)||area.length!==4||!area.every(v=>Number.isFinite(v)&&v>=0&&v<=1)||area[0]+area[2]>1.00001||area[1]+area[3]>1.00001)return false;
   const dest=physical(css);if(!dest)return false;
   const [x,y,X,Y]=dest,w=X-x,h=Y-y;if(w<5||h<3||w>10000||h>10000)return false;
   let slot=windows.get(key);
   if(!slot){
     // A no-activate DWM surface behind the transparent HTML controls. The
     // source crop stays in compositor memory, independent of JS frame delivery.
     const host=create(0x080000a0,'STATIC','FloatSpace Live',0x80000000,x,y,w,h,0,0,0,0);
     if(!host)return false;
     const out=Buffer.alloc(8);if(reg(host,s.hwnd,out)!==0){destroy(host);return false}
     slot={h:host,id:Number(out.readBigUInt64LE())};windows.set(key,slot);
   }
   // Moving a live crop must not invalidate its region or re-register its thumbnail.
   const geometry=[w,h,+clean,monitors.scale,...area,...(size||[])].join('/');
   if(slot.geometry===geometry){
     if(slot.x===x&&slot.y===y)return true;
     if(!move(slot.h,0,x,y,0,0,0x1|0x4|0x10|0x200))return false;
     slot.x=x;slot.y=y;return true;
   }
   const sz=new Int32Array(2);
   if(query(slot.id,sz)!==0||!size||Math.abs(sz[0]-size[0])>2||Math.abs(sz[1]-size[1])>2){release(key);return false}
   const [a,b,c,e]=area,clip=[Math.round(a*sz[0]),Math.round(b*sz[1]),Math.round((a+c)*sz[0]),Math.round((b+e)*sz[1])];
   const props=new Int32Array([31,0,0,w,h,...clip,255,1,0]);
   const radius=Math.min(Math.round((clean?13:20)*monitors.scale),h,Math.floor(w/2));
   const region=round(0,clean?0:-radius,w+1,h+1,2*radius,2*radius);
   if(!region||!setRegion(slot.h,region,0)){if(region)free(region);release(key);return false}
   if(update(slot.id,props)!==0||!move(slot.h,owner,x,y,w,h,0x10|0x40|0x200)){release(key);return false}
   Object.assign(slot,{geometry,x,y});return true;
 }
 function background(s){
   if(!valid(s)||!iconic(s.hwnd)||parking.has(s.hwnd)||exStyle(s.hwnd,-20)&8)return;
   const h=s.hwnd,prior=front();parking.set(h,s);
   // SW_SHOWNOACTIVATE preserves maximized state. No offscreen coordinates,
   // permanent style changes or hidden taskbar entries on a crash.
   show(h,4);
   let tries=0;
   function lower(){
     if(parking.get(h)!==s)return;
     if(!valid(s)){parking.delete(h);return}
     if(iconic(h)&&++tries<12){setTimeout(lower,25);return}
     if(!iconic(h)){
       move(h,1,0,0,0,0,0x1|0x2|0x10|0x200|0x4000);
       const restoreFocus=()=>{if(valid(s)&&front()===h&&prior&&prior!==h&&visible(prior)&&!iconic(prior))focus(prior)};
       restoreFocus();setTimeout(restoreFocus,85);
     }
     parking.delete(h);
   }
   setTimeout(lower,20);
 }
 function stillAt(s){return !s.box||same(bounds(s.hwnd),s.box)}
 function stop(){parking.clear();clear()}
 overlay.on('hide',clear);overlay.on('closed',stop);overlay.webContents.on('render-process-gone',stop);
 return {suggest,resolve,attach,release,clear,stop,background,stillAt};
};
