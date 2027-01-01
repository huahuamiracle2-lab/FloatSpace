'use strict';
const {app,BrowserWindow,Tray,Menu,ipcMain,nativeImage,screen,globalShortcut}=require('electron');
const path=require('path');
const fs=require('fs');
const testing=process.argv.includes('--preview-check');
const nativeArg=process.argv.find(v=>/^--resident=FloatSpace-[a-f0-9]{32}$/.test(v));
const link=!testing&&nativeArg?require('./resident-link')(nativeArg.split('=')[1],app,ipcMain,screen):null;
if(link&&process.env.FLOATSPACE_SELFTEST)app.setPath('userData',fs.mkdtempSync(path.join(app.getPath('temp'),'FloatSpace-link-')));
const logFile=path.join(app.getPath('temp'),'FloatSpace-preview-check.json');
if(testing)app.setPath('userData',fs.mkdtempSync(path.join(app.getPath('temp'),'FloatSpace-check-')));
// Prefer Chromium's GPU compositor for video, canvas and scale transforms.
// Keep an explicit software fallback for driver-specific transparency issues.
if(process.argv.includes('--software-rendering')||process.env.FLOATSPACE_SOFTWARE==='1')app.disableHardwareAcceleration();
app.setAppUserModelId('FloatSpace.Island.Preview');

let monitors;
let away=false,awayMenu=null,trayMenu=null;
function setAway(value){
 if(!overlay||overlay.isDestroyed()||value===away)return;
 away=value;
 if(awayMenu){awayMenu.label=away?'恢复悬浮画面':'临时隐藏画面';tray.setContextMenu(trayMenu)}
 if(away){
   tellOverlay('ui','hideFloats');pass(false);glass(null);overlay.hide();
 }else{
   tellOverlay('ui','revealFloats');overlay.showInactive();
 }
}
let overlay,tray,interactive=false,backdrop=null,lastGlass=null,unsupported=false;
function glass(rect){
 if(!overlay||overlay.isDestroyed())return;
 if(away||!rect||!Array.isArray(rect)||rect.length!==5){lastGlass=null;backdrop?.hide();return}
 lastGlass=rect;
 if(testing||unsupported)return;
 try{if(!backdrop)backdrop=require('./glass')(overlay,monitors);backdrop.move(rect)}catch(err){unsupported=true;console.warn('Glass unavailable:',err.message);backdrop?.close();backdrop=null;overlay.webContents.send('ui','glassFallback')}
}
// The preferences window is independent of the always-on-top, click-through overlay.
let panel=null,panelReady=false,settingsState=null,icon,lastBounds=null;
function tellOverlay(channel,...args){if(overlay&&!overlay.isDestroyed())overlay.webContents.send(channel,...args)}
function showPanel(){
 if(!panel||!panelReady)return;
 if(panel.isMinimized())panel.restore();
 if(testing||link&&process.env.FLOATSPACE_SELFTEST){panel.setOpacity(0);panel.showInactive()}else{panel.show();panel.focus()}
}
function openPanel(){
 if(panel&&!panel.isDestroyed()){showPanel();return}
 const area=screen.getDisplayNearestPoint(screen.getCursorScreenPoint()).workArea;
 const target=lastBounds&&screen.getAllDisplays().some(({workArea:a})=>lastBounds.x+70<a.x+a.width&&lastBounds.x+lastBounds.width>a.x+70&&lastBounds.y>=a.y&&lastBounds.y<a.y+a.height-50)?lastBounds:null;
 const width=Math.min(908,area.width),height=Math.min(694,area.height);
 const rect=target||{width,height,x:area.x+Math.floor((area.width-width)/2),y:area.y+Math.floor((area.height-height)/2)};
 const win=panel=new BrowserWindow({...rect,minWidth:Math.min(660,area.width),minHeight:Math.min(460,area.height),
   title:'FloatSpace 设置',icon,show:false,skipTaskbar:false,movable:true,minimizable:true,maximizable:true,resizable:true,fullscreenable:false,
   backgroundColor:'#f6f6f8',titleBarStyle:'hidden',titleBarOverlay:{color:'#f6f6f8',symbolColor:'#323744',height:38},
   webPreferences:{preload:path.join(__dirname,'preload.js'),additionalArguments:['--float-preferences',...(link?['--native-resident']:[])],nodeIntegration:false,contextIsolation:true,sandbox:true,devTools:false}});
 panelReady=false;win.setMenu(null);
 const page=win.webContents;
 page.setWindowOpenHandler(()=>({action:'deny'}));page.on('will-navigate',e=>e.preventDefault());
 win.on('show',()=>tellOverlay('panel-visible',true));win.on('restore',()=>tellOverlay('panel-visible',true));
 win.on('minimize',()=>tellOverlay('panel-visible',false));
 win.on('close',()=>{lastBounds=win.getNormalBounds()});
 win.on('closed',()=>{if(panel===win){panel=null;panelReady=false;if(link?.standalone)app.quit();tellOverlay('panel-visible',false)}});
 win.loadFile(path.join(__dirname,'index.html'),{hash:'settings'});
}
function fromPanel(e){return panel&&!panel.isDestroyed()&&e.sender===panel.webContents}
function fromOverlay(e){return overlay&&!overlay.isDestroyed()&&e.sender===overlay.webContents}
// Shortcut state comes from Windows, never from a cached appearance setting.
const {shell}=require('electron');
function shortcut(kind,want){
 if(!['login','desk','programs'].includes(kind))return {error:'无效位置'};
 try{
  const isolated=testing||!!(link&&process.env.FLOATSPACE_SELFTEST);
  const home=isolated?path.join(app.getPath('userData'),'links',kind):kind==='desk'?app.getPath('desktop'):path.join(app.getPath('appData'),'Microsoft','Windows','Start Menu','Programs',kind==='login'?'Startup':'');
  const file=path.join(home,'FloatSpace.lnk'),target=path.join(path.dirname(process.execPath),'FloatSpace.exe');
  const args=kind==='login'?'--login':'';
  const check=()=>{
   if(!fs.existsSync(file))return 'missing';
   const current=shell.readShortcutLink(file);
   return path.resolve(current.target).toLowerCase()===path.resolve(target).toLowerCase()&&current.args===args?'active':'other';
  };
  const state=check();
  if(state==='other')return {error:'这里已有同名快捷方式，已保留原文件。'};
  if(!fs.existsSync(target))return {error:'找不到 FloatSpace.exe，请检查程序文件夹。'};
  if(want===true&&state==='missing'){
   if(isolated)fs.mkdirSync(home,{recursive:true});
   if(!fs.existsSync(home))return {error:'未找到 Windows 快捷方式目录。'};
   if(!shell.writeShortcutLink(file,'create',{target,args,cwd:path.dirname(target),icon:target,iconIndex:0,description:'FloatSpace · 随地，去看'}))throw Error();
  }else if(want===false&&state==='active')fs.unlinkSync(file);
  const enabled=check()==='active';
  if(typeof want==='boolean'&&enabled!==want)throw Error();
  return {enabled};
 }catch{return {error:'无法读写快捷方式，请检查 Windows 文件夹权限。'}}
}
ipcMain.handle('os-link',(event,kind,want)=>{
 if(!fromPanel(event)||event.senderFrame!==panel.webContents.mainFrame||typeof kind!=='string'||(want!=null&&typeof want!=='boolean'))return {error:'请求无效'};
 return shortcut(kind,want);
});
ipcMain.on('focus-command',(event,key)=>{
 if(!fromOverlay(event)||!link?.ready||!['focusWork','focusRest','focusToggle','focusStop'].includes(key))return;
 link.post('focus:'+key);
});
ipcMain.on('quick-command',(e,key)=>{if(!testing&&link&&fromOverlay(e)&&['files','notes','calc','sound','up','down','mute'].includes(key))link.post('quick:'+key)});
ipcMain.on('open-panel',(e,state)=>{if(fromOverlay(e)){settingsState=state;openPanel()}});
ipcMain.on('panel-ready',e=>{if(!fromPanel(e))return;panelReady=true;e.sender.send('panel-state',settingsState);showPanel()});
ipcMain.on('panel-state',(e,state)=>{if(!fromOverlay(e))return;settingsState=state;if(link?.ready){link.notify(state.prefs);if(link.initial.exitGuard&&Number.isSafeInteger(state.clips)&&state.clips>=0)link.post('clip-count:'+state.clips)}if(panelReady)panel.webContents.send('panel-state',state)});
ipcMain.on('panel-edit',(e,delta)=>{if(!fromPanel(e))return;if(link?.standalone){Object.assign(settingsState.prefs,delta);link.panel(settingsState.prefs)}else tellOverlay('panel-edit',delta)});
function requestExit(){
 if(link?.initial?.exitGuard){link.post('request-quit');return}
 if(!link&&!testing&&(settingsState?.clips||settingsState?.activeTimer)){
  const response=require('electron').dialog.showMessageBoxSync({type:'question',title:'FloatSpace',message:'退出 FloatSpace 吗？',detail:'当前的剪取画面和未结束的计时将被清除。需要保留的图片请先另存。',buttons:['取消','退出'],cancelId:0,defaultId:0});
  if(response!==1)return;
 }
 link?.post('action:quit');app.quit();
}
ipcMain.on('panel-action',(e,action)=>{
 if(!fromPanel(e))return;
 if(action==='quit'){requestExit();return}
 if(action==='dismiss'){panel.close();return}
 if(!['cut','windowCut','tabCut','pasteImage','sample','advance','switch','help','reset'].includes(action))return;
 if(link?.standalone){link.post('action:'+action);panel.close();return}panel.close();send(action);
});
const bounds=()=>screen.getPrimaryDisplay().workArea;
function pass(active){
 if(!overlay||overlay.isDestroyed())return;
 active=!!active&&!away;interactive=active;
 if(active)overlay.setIgnoreMouseEvents(false);
 else overlay.setIgnoreMouseEvents(true,{forward:true});
}
function send(key){
 if(!overlay||overlay.isDestroyed())return;
 setAway(false);overlay.showInactive();if(key==='board'||key==='stillCut'||key==='cut'||key==='windowCut'){pass(true);overlay.focus()}
 if(['cut','stillCut','windowCut','pasteImage'].includes(key))tellOverlay('display-target',monitors.active());
 overlay.webContents.send('ui',key);
}
if(!app.requestSingleInstanceLock()){app.quit()}else{
app.on('second-instance',()=>send('settings'));
app.whenReady().then(async()=>{
 if(link){try{await link.connected}catch{return app.quit()}}

 icon=nativeImage.createFromPath(path.join(__dirname,'FloatSpace.png'));
 if(link?.standalone){
   if(link.initial.cmd==='import'){
     const win=new BrowserWindow({show:false,webPreferences:{sandbox:true,contextIsolation:true,nodeIntegration:false}});
     await win.loadFile(path.join(__dirname,'island.png'));
     const stored=await win.webContents.executeJavaScript("localStorage.getItem('FloatSpace.appearance.v1')");
     let prefs={};try{prefs=JSON.parse(stored||'{}')}catch{};
     link.notify({...require('./defaults.json'),...prefs});setTimeout(()=>app.quit(),90);return;
   }
   settingsState={prefs:{...require('./defaults.json'),...link.initial.prefs},view:'float',done:false,noBlur:false};
   link.listen(({cmd,prefs})=>{if(cmd==='settings')showPanel();else if(cmd==='dismiss')panel?.close();else if(cmd==='prefs'){settingsState.prefs=prefs;panel?.webContents.send('panel-state',settingsState)}});
   openPanel();return;
 }
 overlay=new BrowserWindow({...bounds(),title:'FloatSpace',icon,frame:false,focusable:false,transparent:true,backgroundColor:'#00000000',hasShadow:false,show:false,alwaysOnTop:true,skipTaskbar:true,fullscreenable:false,movable:false,resizable:false,maximizable:false,minimizable:false,thickFrame:false,webPreferences:{preload:path.join(__dirname,'preload.js'),additionalArguments:link?['--native-resident']:[],nodeIntegration:false,contextIsolation:true,sandbox:true,backgroundThrottling:false,devTools:false}});
 overlay.setMenu(null);pass(false);
 // Keep the overlay out of activation, including the first click after closing a picker.
 const nativeUser=require('koffi').load('user32.dll');
 const readStyle=nativeUser.func('int GetWindowLongW(uintptr_t,int)');
 const writeStyle=nativeUser.func('int SetWindowLongW(uintptr_t,int,int)');
 const hwnd=overlay.getNativeWindowHandle().readBigUInt64LE();
 function passive(on){const mask=0x08000000,style=readStyle(hwnd,-20);if(!!(style&mask)!==on)writeStyle(hwnd,-20,on?style|mask:style&~mask)}
 passive(true);
 overlay.on('show',()=>{if(lastGlass)glass(lastGlass)});
 overlay.on('focus',()=>{if(lastGlass)glass(lastGlass)});
 overlay.on('blur',()=>{if(lastGlass)setTimeout(()=>{if(lastGlass)glass(lastGlass)},60)});
 app.on('before-quit',()=>backdrop?.close());
 ipcMain.on('glass-rect',(e,rect)=>{if(e.sender===overlay.webContents)glass(rect)});
 const wc=overlay.webContents;
 wc.setWindowOpenHandler(()=>({action:'deny'}));wc.on('will-navigate',e=>e.preventDefault());
 monitors=require('./displays').attach(overlay,screen);
 ipcMain.on('display-ratio',(e,dpr)=>{if(fromOverlay(e))monitors.ratio(dpr)});
 ipcMain.handle('display-cursor',e=>fromOverlay(e)?monitors.active():null);
 if(!testing)require('./activity').attach(overlay,ipcMain,require('electron').powerMonitor);
 let pinKeys=false;
 ipcMain.on('pin-keys',(e,on)=>{
   if(testing||link||!fromOverlay(e)||pinKeys===!!on)return;
   if(!on){globalShortcut.unregister('F1');globalShortcut.unregister('F3');pinKeys=false;return}
   const first=globalShortcut.register('F1',()=>send('stillCut'));
   const third=globalShortcut.register('F3',()=>send('pasteImage'));
   if(!first||!third){if(first)globalShortcut.unregister('F1');if(third)globalShortcut.unregister('F3');tellOverlay('ui','pinConflict');return}
   pinKeys=true;
 });
 const hot=require('./capture')(overlay,send,testing,monitors,!!link);
 const tabHost=require('./tab-host')(overlay,testing,()=>setAway(false),!!link);
 const pasteHot=!link&&!testing&&globalShortcut.register('Control+Shift+4',()=>send('pasteImage'));
 const hideHot=!link&&!testing&&globalShortcut.register('Control+Shift+3',()=>setAway(!away));
 wc.session.webRequest.onBeforeRequest({urls:['http://*/*','https://*/*']},(_,cb)=>cb({cancel:true}));
 if(!link){tray=new Tray(icon);tray.setToolTip('FloatSpace · 随地，去看');tray.on('click',()=>send('settings'));
 const menu=[{label:'新剪取'+(hot?'	Ctrl+Shift+1':''),click:()=>send('cut')},{label:'剪取浏览器标签页'+(tabHost.hot?'	Ctrl+Shift+2':''),click:()=>send('tabCut')},{label:'粘贴图片到桌面'+(pasteHot?'	Ctrl+Shift+4':''),click:()=>send('pasteImage')},{label:'从窗口列表剪取',click:()=>send('windowCut')},{id:'away',label:'临时隐藏画面',accelerator:hideHot?'Control+Shift+3':undefined,registerAccelerator:false,click:()=>setAway(!away)},{label:'找回后台窗口',click:()=>send('showAll')},{label:'停止全部实时剪取',click:()=>send('stopLive')},{type:'separator'},{label:'FloatSpace 设置',click:()=>send('settings')},{label:'展开灵动岛',click:()=>send('shelf')},{label:'打开画布',click:()=>send('board')},{type:'separator'},{label:'退出 FloatSpace',click:requestExit}];
 trayMenu=Menu.buildFromTemplate(menu);awayMenu=trayMenu.getMenuItemById('away');tray.setContextMenu(trayMenu);}
 wc.on('did-finish-load',()=>monitors.send());
 // Ordinary clicks on live crops must not deactivate the source player.
 ipcMain.on('keyboard',(e,on,focus)=>{
   if(!fromOverlay(e))return;
   if(overlay.isFocusable()!==!!on)overlay.setFocusable(!!on);passive(!on);
   if(on&&focus&&!testing&&!away&&overlay.isVisible())overlay.focus();
 });
 ipcMain.on('hit',(e,hit)=>{if(e.sender===wc&&!!hit!==interactive)pass(!!hit)});
 ipcMain.on('top',(e,top)=>{if(e.sender===wc){overlay.setAlwaysOnTop(!!top,'floating');if(lastGlass)glass(lastGlass)}});
 ipcMain.on('quit-float',e=>{if(e.sender===wc)requestExit()});
 ipcMain.once('ready',async e=>{
  if(!fromOverlay(e))return;
  monitors.fit();if(link){link.workspace(overlay,monitors,send,()=>setAway(!away),()=>!!panel,()=>tabHost.active());return}if(!testing)overlay.showInactive();else{overlay.setOpacity(0);overlay.showInactive()}
  if(testing){
   const wait=n=>new Promise(resolve=>setTimeout(resolve,n));
   const result={errors:[],gpu:app.getGPUFeatureStatus()};wc.on('console-message',(e)=>{result.errors.push(String(e.message||''))});try{
    await wait(630);const img=await wc.capturePage();const px=img.toBitmap(),{width,height}=img.getSize();result.cornerAlpha=px[3];result.size={width,height};result.initialIgnore=!interactive;result.islandOpacity=px[(Math.floor(height*28/bounds().height)*width+Math.floor(width/2))*4+3];
    await wc.executeJavaScript("window.dispatchEvent(new PointerEvent('pointermove',{clientX:innerWidth/2,clientY:26}))");await wait(190);result.hit=interactive;
    await wc.executeJavaScript("window.dispatchEvent(new PointerEvent('pointermove',{clientX:6,clientY:176}))");await wait(150);result.passThrough=!interactive;
    result.tray=!tray.isDestroyed();result.initial=await wc.executeJavaScript("[document.querySelectorAll('#floaters article').length,document.querySelector('#island').offsetWidth,!!window.floatDesktop]");
    const until=async(fn,ms=4300)=>{let end=Date.now()+ms;while(!fn()){if(Date.now()>end)throw Error('Window check timed out: '+String(fn));await wait(35)}};
    wc.send('ui','settings');await until(()=>panelReady&&panel?.isVisible());await wait(310);
    const win=panel,web=win.webContents;
    const run=code=>web.executeJavaScript(code);
    result.settings=await run("document.querySelector('dialog').open && !!window.floatDesktop.preferences");
    result.overlayFree=await wc.executeJavaScript("!document.querySelector('dialog').open");
    result.native=[win.isMovable(),win.isMinimizable(),win.isMaximizable(),win.isResizable()];
    result.captionButtons=await run("!!navigator.windowControlsOverlay?.visible");
    result.dragRegion=await run("getComputedStyle(document.querySelector('#dialog header')).getPropertyValue('-webkit-app-region')");
    const [wx,wy]=win.getPosition();win.setPosition(wx+22,wy+24);await wait(130);
    result.moved=win.getPosition()[0]!==wx;
    await run("prefsPage(0);document.querySelector('[data-material=ice]').click();document.querySelector('[data-tab=\"1\"]').click()");await wait(130);
    result.synced=await wc.executeJavaScript("document.querySelector('#island').dataset.theme==='ice'");
    win.minimize();await until(()=>win.isMinimized());result.minimized=win.isMinimized()&&!overlay.isMinimized();
    send('settings');await until(()=>!win.isMinimized());await wait(180);
    result.restored=panel===win&&await run("document.querySelector('#preferences').dataset.page==='1'");
    win.maximize();await until(()=>win.isMaximized());win.unmaximize();await until(()=>!win.isMaximized());result.maximize=true;
    await run("document.querySelector('[data-defaults]').click()");await wait(100);win.close();await until(()=>!panel);result.closed=overlay.isVisible();
    wc.send('ui','sample');await wait(750);result.sample=await wc.executeJavaScript("document.querySelectorAll('#floaters article').length");
    wc.send('ui','shelf');await wait(700);result.visibility=await wc.executeJavaScript("[document.visibilityState,document.querySelector('#island').style.cssText,document.querySelector('#floaters article').style.cssText]");result.shelf=await wc.executeJavaScript("[document.querySelector('#island').classList.contains('open'),document.querySelector('#island').offsetWidth, document.querySelector('#shelf').offsetHeight]");result.noOverlay=await wc.executeJavaScript("document.elementFromPoint(12,120)===document.body||document.elementFromPoint(12,120)===document.documentElement");
    if(result.shelf[0]&&result.shelf[1]>400){
     result.views=[];
     await wc.executeJavaScript("receiveActivity({agent:{count:1,waiting:0,start:Date.now()/1000-430},media:{title:'山间来信',artist:'FloatSpace',source:'系统媒体',id:'demo',duration:212000,buttons:'111',origin:Date.now()-71000,playing:true}});rows()");await wait(180);
     for (const j of [0,1,2,3,4,0]){
      await wc.executeJavaScript("document.querySelector('[data-act=lpage"+j+"]').click()");await wait(235);
      const info=await wc.executeJavaScript("(()=>{let a=document.querySelector('#island'),b=a.getBoundingClientRect(),p=a.querySelector('.lbody');return [p.dataset.tab,Math.round(b.x),Math.round(b.y),Math.round(b.width),Math.round(b.height),Array.from(a.querySelectorAll('button')).filter(v=>v.offsetWidth&&v.closest('#shelf')).filter(v=>{const r=v.getBoundingClientRect();return !v.contains(document.elementFromPoint(r.left+r.width/2,r.top+r.height/2))}).map(v=>v.dataset.act)]})()");
      result.views.push(info);const snap=await wc.capturePage({x:info[1],y:info[2],width:info[3],height:info[4]});fs.writeFileSync(path.join(app.getPath('userData'),'shelf'+j+'.png'),snap.toPNG());
     }
     result.testPath=app.getPath('userData');
     result.layoutToggle=await wc.executeJavaScript("(()=>{prefs.liquid=false;syncPrefs();let classic=!document.querySelector('.lnav')&&!!document.querySelector('#shelf .foot');prefs.liquid=true;syncPrefs();return classic&&!!document.querySelector('.lnav')})()");
    }
   }catch(err){result.error=String(err)}fs.writeFileSync(logFile,JSON.stringify(result));app.quit();
  }
 });
 let quitting=false;app.on('before-quit',()=>{quitting=true});
 overlay.on('close',event=>{if(!quitting&&!testing){event.preventDefault();tellOverlay('ui','dismissSurface')}});
 overlay.on('closed',()=>app.quit());
 if(testing)setTimeout(()=>{fs.writeFileSync(logFile,JSON.stringify({error:'timeout'}));app.quit()},26000);
 overlay.loadFile(path.join(__dirname,'index.html'));
});
}
