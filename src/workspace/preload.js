'use strict';
const {contextBridge,ipcRenderer}=require('electron');
const on=(channel,fn)=>{ipcRenderer.on(channel,(_,arg)=>fn(arg))};
const resident=process.argv.includes('--native-resident');
const preferences=process.argv.includes('--float-preferences');
contextBridge.exposeInMainWorld('floatDesktop',preferences?{
 resident,preferences:true,shortcut:(kind,on)=>ipcRenderer.invoke('os-link',kind,on),ready:()=>ipcRenderer.send('panel-ready'),state:fn=>on('panel-state',fn),
 edit:delta=>ipcRenderer.send('panel-edit',delta),action:key=>ipcRenderer.send('panel-action',key)
}:{
 resident,preferences:false,focusCommand:key=>ipcRenderer.send('focus-command',key),focusState:fn=>on('focus-state',fn),nativeInit:fn=>on('native-init',fn),nativeReady:()=>ipcRenderer.send('native-ready'),nativeError:()=>ipcRenderer.send('native-error'),nativeCheck:on=>ipcRenderer.send('native-check',!!on),nativeIdle:fn=>on('native-idle',fn),nativeDone:()=>ipcRenderer.send('native-done'),
 activity:fn=>on('activity',fn),watchActivity:c=>ipcRenderer.send('activity-config',c),control:(key,id)=>ipcRenderer.send('activity-control',key,id),rejected:fn=>on('activity-reject',fn),pinKeys:on=>ipcRenderer.send('pin-keys',on),keyboard:(on,focus)=>ipcRenderer.send('keyboard',!!on,!!focus),displays:fn=>on('displays',fn),target:fn=>on('display-target',fn),ratio:value=>ipcRenderer.send('display-ratio',value),cursor:()=>ipcRenderer.invoke('display-cursor'),openTabs:()=>ipcRenderer.invoke('tab-open'),tabEvent:fn=>on('tab-event',fn),tabReply:m=>ipcRenderer.send('tab-reply',m),
 capture:Object.fromEntries(['suggest','nativeSource','pasteImage','fork','valid','park','showAll','select','surface','prepare','list','pick','cancel','release','status','return','image'].map(k=>[k,(...args)=>ipcRenderer.invoke('cut:'+k,...args)])),settings:state=>ipcRenderer.send('open-panel',state),state:value=>ipcRenderer.send('panel-state',value),
 onEdit:fn=>on('panel-edit',fn),visible:fn=>on('panel-visible',fn),
 glass:rect=>ipcRenderer.send('glass-rect',rect),hit:value=>ipcRenderer.send('hit',!!value),top:value=>ipcRenderer.send('top',!!value),
 quick:key=>ipcRenderer.send('quick-command',key),quit:()=>ipcRenderer.send('quit-float'),ready:()=>ipcRenderer.send('ready'),command:fn=>on('ui',fn)
});
