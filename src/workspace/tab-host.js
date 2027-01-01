'use strict';
// Local-only signaling. Images travel on separate browser-managed WebRTC tracks.
const http=require('node:http'),fs=require('node:fs'),path=require('node:path');
const {randomBytes}=require('node:crypto');
const {app,ipcMain,shell,powerMonitor,globalShortcut}=require('electron');
const {WebSocketServer}=require('ws');
module.exports=function tabHost(win,testing,reveal,resident){
 const wc=win.webContents,peers=new Map(),pages=new Set(),nonce=()=>randomBytes(24).toString('hex');
 const html=fs.readFileSync(path.join(__dirname,'tabs.html'));
 const script=fs.readFileSync(path.join(__dirname,'tabs.js'));
 const icon=fs.readFileSync(path.join(__dirname,'FloatSpace.png'));
 const tickets=new Map();let origin,starting=false;
 const valid=e=>e.sender===wc&&e.senderFrame===wc.mainFrame;
 const send=(...args)=>{if(!wc.isDestroyed())wc.send('tab-event',...args)};
 const write=(ws,m)=>{if(ws.readyState===1)ws.send(JSON.stringify(m))};
 const server=http.createServer((req,res)=>{
   const ok='http://'+req.headers.host===origin&&req.method==='GET';
   const body=ok&&(req.url==='/'?html:req.url==='/tabs.js'?script:req.url==='/FloatSpace.png'?icon:null);
   res.writeHead(body?200:404,{'Content-Type':body===icon?'image/png':req.url==='/'?'text/html; charset=utf-8':'text/javascript; charset=utf-8','Cache-Control':'no-store','Cross-Origin-Resource-Policy':'same-origin','Referrer-Policy':'no-referrer','X-Content-Type-Options':'nosniff','Permissions-Policy':'camera=(), microphone=(), display-capture=(self)','Content-Security-Policy':"default-src 'none'; img-src 'self'; script-src 'self'; style-src 'unsafe-inline'; connect-src 'self' "+origin.replace('http:','ws:')+"; base-uri 'none'; frame-ancestors 'none'; form-action 'none'"});res.end(body||'');
 });
 const wsServer=new WebSocketServer({noServer:true,maxPayload:65536,perMessageDeflate:false});
 server.on('upgrade',(req,socket,head)=>{
   if(req.headers.origin!==origin||'http://'+req.headers.host!==origin||req.url!=='/connect'){socket.destroy();return}
   wsServer.handleUpgrade(req,socket,head,ws=>{
     const timer=setTimeout(()=>ws.close(),5000);let authed=false;
     ws.on('error',()=>ws.terminate());
     ws.on('message',buf=>{
       let m;try{m=JSON.parse(buf.toString())}catch{return ws.close()}
       if(!m||typeof m!=='object')return ws.close();
       if(!authed){
         if(m.type!=='hello'||!(tickets.get(m.key)>Date.now()))return ws.close();
         clearTimeout(timer);tickets.delete(m.key);authed=true;pages.add(ws);write(ws,{type:'ready'});return;
       }
       if(typeof m.id!=='string'||!/^[\da-f-]{36}$/.test(m.id))return;
       if(m.type==='offer'){
         if(peers.has(m.id)||typeof m.sdp!=='string'||typeof m.name!=='string'||!m.sdp.includes('m=video')||m.sdp.includes('m=audio'))return;
         peers.set(m.id,ws);
         if(!testing){reveal();win.show();win.focus()}
         send({type:'offer',id:m.id,name:m.name.slice(0,72),sdp:m.sdp});
       }else if(peers.get(m.id)===ws&&['edit','extra'].includes(m.type)){
         if(!testing){reveal();win.show();win.focus()}send({type:m.type,id:m.id});
       }else if(peers.get(m.id)===ws&&m.type==='stop'){
         peers.delete(m.id);send({type:'stop',id:m.id});
       }
     });
     ws.on('close',()=>{clearTimeout(timer);pages.delete(ws);for(const [id,p] of peers)if(p===ws){peers.delete(id);send({id,type:'stop'})}});
   });
 });
 ipcMain.on('tab-reply',(e,m)=>{
   if(!valid(e)||!m)return;const ws=peers.get(m.id);if(!ws)return;
   if(m.type==='stop')peers.delete(m.id);
   if(['stop','answer','active','edit'].includes(m.type))write(ws,m);
 });
 function endAll(){tickets.clear();for(const ws of pages){write(ws,{type:'endAll'});ws.close()}pages.clear();peers.clear()}
 async function open(){
   if(starting||win.isDestroyed())return;starting=true;
   try{
     if(!origin){await new Promise((resolve,reject)=>{server.once('error',reject);server.listen(0,'127.0.0.1',()=>{origin='http://127.0.0.1:'+server.address().port;resolve()})})}
     for(const [k,t] of tickets)if(t<=Date.now())tickets.delete(k);
     const ticket=nonce();tickets.set(ticket,Date.now()+120000);
     const link=origin+'/#'+ticket;
     if(testing)return link;
     await shell.openExternal(link);
   }catch{send({type:'error'})}finally{starting=false}
 }
 ipcMain.handle('tab-open',e=>valid(e)?open():undefined);
 const hot=!resident&&!testing&&globalShortcut.register('Control+Shift+2',()=>{reveal();wc.send('ui','tabCut')});
 powerMonitor.on('lock-screen',endAll);powerMonitor.on('suspend',endAll);
 wc.on('render-process-gone',endAll);wc.on('did-start-loading',endAll);
 app.once('before-quit',()=>{endAll();server.close();wsServer.close()});
 return {open,endAll,hot,active:()=>peers.size>0||pages.size>0||starting||[...tickets.values()].some(t=>t>Date.now())};
};
