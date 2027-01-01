'use strict';
// Native host starts the workspace only when needed. All image data travels
// over a one-use local pipe with a per-user Windows ACL, never on disk.
const net=require('node:net'),readline=require('node:readline');
module.exports=function residentLink(name,app,ipcMain,screen){
 let socket,first=true,initial,apply,pending=[],standalone=false,ready=false,boot,win,finishTimer,validPanel;
 const post=s=>{if(socket?.writable)socket.write(s+'\n')};
 const connected=new Promise((resolve,reject)=>{
  socket=net.createConnection('\\\\.\\pipe\\'+name);
  socket.on('error',reject);socket.on('close',()=>app.quit());
  const lines=readline.createInterface({input:socket});
  lines.on('line',line=>{let p;try{p=JSON.parse(line)}catch{return}
   if(first){first=false;initial=p;standalone=['settings','import'].includes(p.cmd);resolve(p);return}
   if(p.cmd==='shutdown')return app.quit();
   if(apply)apply(p);else pending.push(p);
  });
 });
 function listen(fn){apply=fn;for(const msg of pending.splice(0))apply(msg)}
 function notify(prefs){post('prefs:'+JSON.stringify(prefs))}
 function panel(data){initial.prefs=data;notify(data)}
 function workspace(overlay,monitors,send,hide,hasPanel,hasTabs){
  win=overlay;const page=win.webContents;
  const matches=e=>e.sender===page&&e.senderFrame===page.mainFrame;
  let occupied=true,stopping=false;
  ipcMain.on('native-check',(e,active)=>{if(!matches(e))return;occupied=!!active;});
  ipcMain.on('native-ready',e=>{if(!matches(e)||ready)return;ready=true;post('imported');initial.clips=null;
   finishTimer=setInterval(()=>{if(!occupied&&!hasPanel()&&!hasTabs()&&!stopping){page.send('native-idle')}},1100);
  });
  ipcMain.on('native-done',e=>{if(matches(e)&&ready&&!occupied&&!hasPanel()&&!hasTabs()){stopping=true;clearInterval(finishTimer);app.quit()}});
  ipcMain.on('native-error',e=>{if(matches(e)&&!ready)app.quit()});
  app.once('before-quit',()=>clearInterval(finishTimer));
  listen(msg=>{
   if(msg.cmd==='focus'){page.send('focus-state',msg.focus);return}
   if(msg.cmd==='go'){initial.focus=msg.focus||initial.focus;
    const rect=monitors.physical([0,0,1,1]);const scale=monitors.scale;
    for(const c of initial.clips||[])c.pos=c.pos.map((v,i)=>(v-(i<2?rect[i]:0))/scale);
    const disp=screen.getDisplayNearestPoint(screen.screenToDipPoint({x:Math.round(initial.monitor*scale+4),y:Math.round(initial.screenY*scale+4)}));
    initial.prefs.islandScreen=String(disp.id);overlay.showInactive();page.send('native-init',initial);return;
   }
   if(msg.cmd==='hide')hide();else if(msg.cmd==='prefs')page.send('panel-edit',msg.prefs);else send(msg.cmd);
  });post('take');
 }
 return {connected,workspace,listen,notify,post,panel,get standalone(){return standalone},get ready(){return ready},get initial(){return initial}};
};
