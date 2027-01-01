'use strict';
const $=s=>document.querySelector(s),items=new Map(),add=$('#add'),msg=$('#message'),statusLabel=$('#status');
const key=location.hash.slice(1);history.replaceState(null,'','/');
const socket=new WebSocket('ws://'+location.host+'/connect');
function signal(m){if(socket.readyState===1)socket.send(JSON.stringify(m))}
function drop(id,tell=true){const s=items.get(id);if(!s)return;items.delete(id);clearTimeout(s.timer);s.stream.getTracks().forEach(t=>t.stop());s.pc.close();s.row.remove();if(tell)signal({id,type:'stop'})}
function end(){for(const id of [...items.keys()])drop(id,false);add.disabled=true;statusLabel.className='';statusLabel.textContent='已断开';msg.textContent='请在 FloatSpace 中重新打开“标签页”。'}
socket.onopen=()=>signal({type:'hello',key});socket.onclose=end;
window.addEventListener('pagehide',()=>{end();socket.close()});
socket.onmessage=async e=>{
 const m=JSON.parse(e.data);if(m.type==='ready'){add.disabled=false;statusLabel.textContent='已连接桌面端';statusLabel.className='ready';return}
 if(m.type==='endAll'){end();return}
 const s=items.get(m.id);if(!s)return;
 if(m.type==='stop')drop(m.id,false);
 if(m.type==='active'){clearTimeout(s.timer);s.row.querySelector('b').textContent=m.name||'标签页';s.label.textContent=m.count>1?'已剪取 '+m.count+' 处':'正在悬浮';s.edit.disabled=s.extra.disabled=false;s.edit.hidden=m.count>1;s.row.querySelector('.end').textContent=m.count>1?'全部停止':'停止'}
 if(m.type==='answer'){try{await s.pc.setRemoteDescription({type:'answer',sdp:m.sdp})}catch{drop(m.id);msg.textContent='视频连接失败，请重新添加。'}}
};
function gathered(pc){if(pc.iceGatheringState==='complete')return;return new Promise(done=>{const timer=setTimeout(done,2400);pc.onicegatheringstatechange=()=>{if(pc.iceGatheringState==='complete'){clearTimeout(timer);done()}}})}
let counter=0;
add.onclick=async()=>{
 msg.textContent='';add.disabled=true;let stream,id;
 try{
   const controller=typeof CaptureController==='function'?new CaptureController():undefined;
   stream=await navigator.mediaDevices.getDisplayMedia({video:{displaySurface:'browser',width:{max:1920},height:{max:1080},frameRate:{ideal:60,max:60}},audio:false,selfBrowserSurface:'exclude',surfaceSwitching:'exclude',monitorTypeSurfaces:'exclude',controller});
   try{controller?.setFocusBehavior('no-focus-change')}catch{}
   const track=stream.getVideoTracks()[0];
   if(track.getSettings().displaySurface!=='browser'){stream.getTracks().forEach(t=>t.stop());msg.textContent='请在共享对话框里选“标签页”。本次没有连接窗口或屏幕。';return}
   if(socket.readyState!==1)throw Error();
   const name='标签页 '+(++counter),pc=new RTCPeerConnection({iceServers:[]});id=crypto.randomUUID();
   const row=document.createElement('li');row.innerHTML='<div><b></b><small class="dot">请在桌面预览中框选</small></div><button disabled>调整选区</button><button class="extra" disabled>再剪一块</button><button class="end">停止</button>';
   row.querySelector('b').textContent=name;
   const edit=row.querySelector('button'),extra=row.querySelector('.extra');extra.onclick=()=>signal({id,type:'extra'});edit.onclick=()=>signal({id,type:'edit'});row.querySelector('.end').onclick=()=>drop(id);$('ul').append(row);
   const timer=setTimeout(()=>{if(pc.connectionState!=='connected'){drop(id);msg.textContent='连接超时，请重新添加。'}},16000);
   items.set(id,{stream,pc,row,label:row.querySelector('small'),timer,edit,extra});
   track.onended=()=>drop(id);pc.onconnectionstatechange=()=>{if(pc.connectionState==='failed')drop(id)};
   track.contentHint='motion';const sender=pc.addTrack(track,stream);
   try{const params=sender.getParameters();params.degradationPreference='maintain-resolution';await sender.setParameters(params)}catch{}
   await pc.setLocalDescription(await pc.createOffer());await gathered(pc);if(!items.has(id))return;
   signal({id,type:'offer',name,sdp:pc.localDescription.sdp});
 }catch(e){if(id)drop(id);stream?.getTracks().forEach(t=>t.stop());msg.textContent=e.name==='NotAllowedError'?'未共享。可重新选择标签页。':'无法添加，请在 Chrome 或 Edge 中重试。'}
 finally{add.disabled=socket.readyState!==1}
};
