'use strict';
// A non-activating, mouse-transparent Win32 backdrop behind the island only.
// DWM composites the desktop directly. No screen capture or image storage.
module.exports = function makeBackdrop(owner, monitors) {
 const k=require('koffi'),user=k.load('user32.dll'),gdi=k.load('gdi32.dll');
 const create=user.func('uintptr_t CreateWindowExW(uint32_t,str16,str16,uint32_t,int,int,int,int,uintptr_t,uintptr_t,uintptr_t,uintptr_t)');
 const position=user.func('int SetWindowPos(uintptr_t,uintptr_t,int,int,int,int,uint32_t)');
 const region=user.func('int SetWindowRgn(uintptr_t,uintptr_t,int)');
 const round=gdi.func('uintptr_t CreateRoundRectRgn(int,int,int,int,int,int)');
 const free=gdi.func('int DeleteObject(uintptr_t)');
 const show=user.func('int ShowWindow(uintptr_t,int)');
 const dispose=user.func('int DestroyWindow(uintptr_t)');
 const parent=owner.getNativeWindowHandle().readBigUInt64LE();
 const hwnd=create(0x082000a0,'STATIC','FloatSpace Glass',0x80000000,0,0,1,1,0,0,0,0);
 if(!hwnd)throw Error('No compositor window');
 const dwm=k.load('dwmapi.dll');
 const extend=dwm.func('int DwmExtendFrameIntoClientArea(uintptr_t,void *)');
 const attribute=dwm.func('int DwmSetWindowAttribute(uintptr_t,int,void *,int)');
 // DWMWA_SYSTEMBACKDROP_TYPE: DWMSBT_TRANSIENTWINDOW (Windows 11 22H2+).
 if(extend(hwnd,Buffer.alloc(16,255))!==0||attribute(hwnd,38,Buffer.from([3,0,0,0]),4)!==0){dispose(hwnd);throw Error('System backdrop is unavailable')}
 let last='',visible=false,dead=false;
 function hide(){if(!dead&&visible)show(hwnd,0);visible=false;last=''}
 function move(rect){
  if(dead)return;
  if(!rect||!owner.isVisible()||owner.isMinimized())return hide();
  const [x,y,w,h,r]=rect;
  if(!rect.every(Number.isFinite)||w<10||h<7||w>440||h>490)return hide();
  const d=monitors.scale,[left,top]=monitors.physical([x,y,x+w,y+h]);
  const pt={x:left,y:top};
  const width=Math.max(1,Math.round(w*d)-2),height=Math.max(1,Math.round(h*d)-2);
  const diameter=Math.min(width,height,Math.max(5,Math.round(2*r*d)-2));
  const key=[width,height,diameter].join('/');
  if(key!==last){const clip=round(0,0,width+1,height+1,diameter,diameter);if(!clip)return hide();if(!region(hwnd,clip,1)){free(clip);return hide()}last=key}
  visible=!!position(hwnd,parent,pt.x+1,pt.y+1,width,height,0x10|0x40|0x0200);
  return visible;
 }
 function close(){if(!dead){hide();dispose(hwnd);dead=true}}
 owner.on('hide',hide);owner.on('closed',close);
 return {move,hide,close};
};
