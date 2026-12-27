let lastMinutes=30;
function library(){
 popup(screenEl,'library','libraryCard','');
 renderLibrary();
}
function renderLibrary(){
 const el=$('.libraryCard');
 if(!el)return;
 const ids=pool(),sy=el.scrollTop;
 const nextAt=config.minutes?(config.byTime!==false?'按时段 · ':'')+'下次切换 '+timeStr(new Date(config.next)):'已固定当前壁纸';
 const head=`<div class="libTitle"><div><h3>双屏壁纸</h3><p>${esc(titleFor(config.current))}　·　${nextAt}</p></div><div class="libTurns"><button class="dir" data-action="wallprev" title="上一组">${g('prev',20)}</button><button class="dir" data-action="wallpause" title="${config.minutes?'暂停':'继续'}轮换">${g(config.minutes?'pause':'play',17)}</button><button class="dir" data-action="wallnext" title="下一组">${g('next',20)}</button></div></div>`;
 const tabs=Object.entries(groups).map(([k,t])=>`<button data-group="${k}" aria-pressed="${config.group===k}">${t}${k==='fav'?' '+config.favorites.length:''}</button>`).join('');
 const options=intervals.map(i=>`<option value="${i}" ${i===config.minutes?'selected':''}>${i?'每 '+labelTime(i):'暂停轮换'}</option>`).join('');
 const cards=ids.map(id=>{
  const selected=config.current===id,liked=config.favorites.includes(id),title=esc(titleFor(id));
  return `<div class="wallCard"><button data-wall="${id}" aria-pressed="${selected}" title="切换到${title}"><span class="wallPair"><img src="${wallPath(id,'main',true)}" alt=""><img src="${wallPath(id,'side',true)}" alt=""></span><span class="wallName">${selected?g('check',17):''}${title}</span></button><button class="libHeart ${liked?'liked':''}" data-favorite="${id}" aria-pressed="${liked}" aria-label="${liked?'取消收藏':'收藏'}${title}">${g(liked?'liked':'heart',20)}</button></div>`
 }).join('');
 el.innerHTML=closeButton()+head+`<div class="libBar"><nav>${tabs}</nav><label>轮换间隔<select aria-label="轮换间隔" data-interval>${options}</select></label></div><div class="wallGrid">${cards}</div><div class="libFooter"><span>${ids.length} 组　·　横竖屏同步　·　4K</span><button data-folder="walls">${g('folder',18)} 壁纸文件夹</button></div>`;
 el.scrollTop=sy;
}
const switchValues=()=>[
 ['air','留白布局','grid',config.air!==false],['ambient','壁纸环境光','sun',config.ambient!==false],['byTime','按时段轮换','clock',config.byTime!==false],['saver','全屏与锁屏节能','moon',config.saver!==false],
 ['focus','主屏专注模式','moon',zen],['clock','主屏时钟','clock',!main.classList.contains('noclock')],['shelf','应用分组','grid',!main.classList.contains('noshelf')],['dock','自动隐藏主屏 Dock','monitor',main.classList.contains('hidedock')],
 ['weather',weatherLabel(),'cloud',config.weather],['motion','壁纸淡入淡出','photo',config.transitions],['bar','自动隐藏 Windows 任务栏','pair',config.taskbar],['autorun','登录时启动','sun',config.autorun]
];
function refreshSettings(){
 const active=$('.settingsWall');
 if(active){
  active.innerHTML=cover(config.current)+'<span>'+esc(titleFor(config.current))+'<small>'+toneCaption()+'</small></span>'+g('next',22);
 }
 for(const [k,name,icon,value] of switchValues()){
  const el=$('[data-toggle="'+k+'"]');
  if(el)el.setAttribute('aria-checked',String(value))
 }
}
function settingsPanel(){
 const val=Math.round(Number(getComputedStyle(document.documentElement).getPropertyValue('--panel'))*100);
 const switches=switchValues().map(([key,label,icon,checked])=>`<button class="checkline" role="switch" title="${esc(settingTip(key,label))}" data-toggle="${key}" aria-checked="${checked}">${g(icon,20)}${label}<i></i></button>`).join('');
 popup(screenEl,'settings','settings',`<h3>控制中心</h3><button data-action="library" class="settingsWall">${cover(config.current)}<span>${esc(titleFor(config.current))}<small>${toneCaption()}</small></span>${g('next',22)}</button>${switches}<label>玻璃底色浓度<span>${val}%</span><input type="range" data-range="glass" aria-label="玻璃底色浓度" min="10" max="80" value="${val}"></label><div class="settingsRow"><button class="secondary" data-action="resetlayout">还原组件位置</button><button class="secondary" data-folder="home">安装目录</button></div><button data-action="native" class="nativeBtn">切回原桌面 <small>${shortcut?'Ctrl + Alt + F11':'双击托盘图标返回'}</small> ${g('next',18)}</button>`,false);
}
function fileStack(){
 const items=localFiles.map((x,i)=>{
  const kind=x.kind==='folder'?'文件夹':x.kind==='.docx'?'文档.docx':x.kind==='.html'?'网页.html':'';
  return `<div class="localRow"><button data-file="${i}" title="${esc(x.name)}">${kind?imageIcon(kind):g('folder',33)}<span>${esc(x.name)}</span></button><button data-locate="${i}" title="在资源管理器中显示">${g('folder',20)}</button></div>`
 }).join('');
 const box=popup(screenEl,'files','filepop',`<h3>桌面文件　<small>${localFiles.length} 项</small></h3><div class="filesIn">${items||'<p>这里还没有文件</p>'}</div><button data-folder="desk" class="openDesk">${g('folder',19)} 打开桌面文件夹</button>`,false);
 const anchor=$('#dock [data-action="stack"]').getBoundingClientRect();
 const x=(anchor.left+anchor.width*.5-main.getBoundingClientRect().left)/scale;
 box.style.right=view==='side'?'50px':Math.max(28,main.offsetWidth-x-box.offsetWidth*.5)+'px';
}
function chooseMusic(){
 const list=['网易云音乐','汽水音乐','QQ音乐','酷狗音乐','Spotify'].filter(k=>realApps.includes(k));
 popup(screenEl,'music','musicApps',`<h3>打开音乐应用</h3><div>${list.map(k=>appbutton(k)).join('')}<button data-action="launch" class="appbtn">${imageIcon('启动台')}<span>其他应用</span></button></div><p>网易云音乐播放时，点「词」开关同步歌词。其他播放器可通过 Windows 媒体控制接入。</p>`);
}
function openItem(k,fresh=false){closePanels();send('open',k,fresh?'new':'')}
function flipPin(k){
 if(!realApps.includes(k))return;
 if(pinned.includes(k)){pinned=pinned.filter(v=>v!==k);notice('已从主屏 Dock 移除 '+nice(k))}
 else if(pinned.length<14){pinned.push(k);notice('已固定到主屏 Dock')}
 else{notice('主屏 Dock 最多固定 14 个应用');return}
 renderDocks();storeDock();
}
function context(e){
 if(!config||e.target.closest('input,select,textarea'))return;
 e.preventDefault();
 const item=e.target.closest('[data-app]');
 if(panel&&!item){closePanels();return}
 const app=item?.dataset.app;
 const s=screenEl.getBoundingClientRect();
 let html;
 if(app){
  html=`<div class="ctxName">${imageIcon(app)}<b>${esc(nice(app))}</b></div><button data-app="${esc(app)}">${g('next',18)}打开</button>`;
  if(realApps.includes(app))html+=`<button data-fresh="${esc(app)}">${g('plus',18)}再次启动</button><button data-fix="${esc(app)}">${g('pin',18)}${pinned.includes(app)?'从主屏 Dock 移除':'固定到主屏 Dock'}</button>`;
 }else{
  html=`<button data-action="launch">${g('grid',18)}启动台 <small>/</small></button><button data-action="stack">${g('folder',18)}桌面文件</button><hr><button data-action="library">${g('photo',18)}壁纸与轮换</button><button data-action="wallnext">${g('skip',18)}下一组壁纸</button><button data-action="settings">${g('switch',18)}控制中心</button><hr><button data-action="native">${g('monitor',18)}原桌面 <small>${shortcut?'Ctrl+Alt+F11':''}</small></button>`;
 }
 const box=popup(screenEl,'context','ctx',html,false,true);
 box.style.left=clamp((e.clientX-s.left)/scale,12,screenEl.offsetWidth-box.offsetWidth-14)+'px';
 box.style.top=clamp((e.clientY-s.top)/scale,12,screenEl.offsetHeight-box.offsetHeight-60)+'px';
}
function switchZen(){toggleZen();remember('zen',zen)}
function runAction(name){
 switch(name){
 case 'close':closePanels();break;
 case 'island':
   if(zen){timerPanel(main);break}
   if(expanded)closePanels();else{closePanels();expanded=true;drawAudio()}
   break;
 case 'choosemusic':chooseMusic();break;
 case 'opencloud':if(realApps.includes('网易云音乐'))openItem('网易云音乐');else chooseMusic();break;
 case 'launch':case 'launcher':launch(screenEl);break;
 case 'library':library();break;
 case 'stack':fileStack();break;
 case 'datepanel':datePanel();break;
 case 'weather':weatherPanel();break;
 case 'weatherreload':if(!config.weather)send('setting','weather',true);else send('weather');if(config.city)notice('正在更新天气');break;
 case 'focus':closePanels();switchZen();if(zen)notice('专注模式 · 再点月亮或按 Z 恢复');break;
 case 'settings':settingsPanel();break;
 case 'weekshow':showAgenda();break;
 case 'weekfold':foldAgenda();break;
 case 'quicktask':selectDay(new Date());addTask();break;
 case 'today':selectDay(new Date());break;
 case 'prevmonth':case 'nextmonth':
   shownMonth=new Date(shownMonth.getFullYear(),shownMonth.getMonth()+(name==='nextmonth'?1:-1),1);drawCalendar();break;
 case 'addtask':addTask();break;
 case 'newtask':saveTask();break;
 case 'clearall':launcherFilter='全部';
 case 'clear':
   searchValue='';$('.launchSearch input').value='';launchResults();$('.launchSearch input').focus();break;
 case 'resetlayout':resetWidgets();remember('pos-main',{});remember('pos-side',{});positionShelf();closePanels();notice('主屏与竖屏组件已归位');break;
 case 'focusPanel':timerPanel(screenEl);break;
 case 'timerreset':focusEnd=0;remaining=60*focusLength;drawTimer();timerPanel(screenEl);drawAudio();saveTimer();break;
 case 'timerplay':
   if(focusEnd){updateFocus();focusEnd=0}
   else{if(!remaining)remaining=60*focusLength;focusEnd=Date.now()+remaining*1000}
   drawTimer();drawAudio();closePanels();saveTimer();break;
 case 'wallprev':case 'wallnext':if(panel==='context')closePanels();send('wall','step',name==='wallprev'?-1:1);break;
 case 'wallpause':send('wall','minutes',config.minutes?0:lastMinutes);break;
 case 'native':closePanels();send('native');break;
 }
}
display.addEventListener('contextmenu',context);
display.addEventListener('click',e=>{
 if(!config||ignoreClick)return;
 const btn=e.target.closest('button');
 if(panel&&(!e.target.closest('.scrim')||e.target===activeOverlay)){closePanels();return}
 if(expanded&&!e.target.closest('#isle'))closePanels();
 if(!btn||btn.disabled)return;
 const d=btn.dataset;
 if(d.action){runAction(d.action);return}
 if(d.weekday){showAgenda(d.weekday);return}
 if(d.shelf){tab=d.shelf;makeShelf();shelfOpen(true);remember('tab',tab);const sg=$('#shelfgrid');sg.classList.add('overlayIn');setTimeout(()=>sg.classList.remove('overlayIn'),300);return}
 if(d.windowSlot!==undefined){activateChoice(d.windowSlot);return}
 if(d.app&&btn.classList.contains('dockitem')&&!e.shiftKey&&d.app!=='回收站'){askWindows(d.app,btn);return}
 if(d.app||d.fresh){openItem(d.app||d.fresh,!!d.fresh||e.shiftKey);return}
 if(d.fix){closePanels();flipPin(d.fix);return}
 if(d.media){
  if(d.media!=='lyrics'){btn.classList.remove('accepted');void btn.offsetWidth;btn.classList.add('accepted');setTimeout(()=>btn.classList.remove('accepted'),400)}
  send('media',d.media);return
 }
 if(d.wall){send('wall','go',+d.wall);closePanels();return}
 if(d.favorite){send('wall','fav',+d.favorite);return}
 if(d.group){send('wall','group',d.group);return}
 if(d.file!==undefined||d.locate!==undefined){
  const file=localFiles[+(d.file??d.locate)];if(file){closePanels();send('file',file.name,d.locate===undefined?'':'locate')}return
 }
 if(d.folder){closePanels();send('folder',d.folder);return}
 if(d.category){launcherFilter=d.category;searchValue='';$('.launchSearch input').value='';launchResults();$('.launchSearch input').focus();return}
 if(d.day){selectDay(new Date(d.day+'T12:00:00'));if(panel==='calendar'&&view==='main')notice((chosen.getMonth()+1)+'月'+chosen.getDate()+'日 · '+(toDos[d.day]?.length||0)+' 项待办');return}
 if(d.task!==undefined||d.remove!==undefined){
  const list=$('.todoList'),last=list.scrollTop,tasks=toDos[dayKey(chosen)];
  if(!tasks)return;
  if(d.task!==undefined)tasks[+d.task].done=!tasks[+d.task].done;
  else tasks.splice(+d.remove,1);
  drawTasks();drawCalendar();saveTasks();$('.todoList').scrollTop=last;return;
 }
 if(d.length){
  focusEnd=0;focusLength=Number(d.length);remaining=focusLength*60;timerPanel(screenEl);drawTimer();drawAudio();saveTimer();return
 }
 if(d.toggle){
  const k=d.toggle;
  if(k==='focus')switchZen();
  else if(['shelf','clock','dock'].includes(k)){
   if(zen&&k!=='dock')switchZen();
   main.classList.toggle(({shelf:'noshelf',clock:'noclock',dock:'hidedock'})[k]);saveVisual();
  }else send('setting',k,btn.getAttribute('aria-checked')!=='true');
  refreshSettings();
 }
});
display.addEventListener('input',e=>{
 const el=e.target;
 if(el.closest('.launchSearch')){searchValue=el.value;launchResults()}
 if(el.dataset.range==='seek')paintProgress(el,+el.value);
 if(el.dataset.range==='glass'){document.documentElement.style.setProperty('--panel',String(el.value/100));$('.settings label span').textContent=el.value+'%'}
});
display.addEventListener('change',e=>{
 const el=e.target;
 if(el.dataset.range==='glass')saveVisual();
 if(el.dataset.range==='seek')send('media','seek',+el.value);
 if(el.hasAttribute('data-interval'))send('wall','minutes',+el.value);
});
document.addEventListener('keydown',e=>{
 if(!config||e.ctrlKey||e.altKey||e.metaKey||e.isComposing)return;
 const key=e.key.toLowerCase();
 if(choiceKey(e,key))return;
 if(key==='escape'){
  if(panel||expanded){e.preventDefault();closePanels();return}
  if(airEnabled()&&view==='main'&&groupShelf.classList.contains('unfolded')){e.preventDefault();shelfOpen(false);return}
  if(airEnabled()&&view==='side'&&!side.classList.contains('weekOnly')){e.preventDefault();foldAgenda();return}
  if(zen)switchZen();
  return
 }
 if(key==='tab'&&activeOverlay){
  const items=$$('button:not(:disabled),input,select',activeOverlay).filter(x=>x.getClientRects().length);
  if(!items.length)return;
  if(!items.includes(document.activeElement)||(!e.shiftKey&&document.activeElement===items.at(-1))||(e.shiftKey&&document.activeElement===items[0])){
   e.preventDefault();items[e.shiftKey?items.length-1:0].focus()
  }
  return
 }
 if(e.target.matches('input,select,textarea')){
  if(key==='enter'&&panel==='task'){e.preventDefault();saveTask()}
  if(key==='enter'&&panel==='launch'&&matches().length){e.preventDefault();openItem(matches()[0],e.shiftKey)}
  return
 }
 if(e.repeat)return;
 if(key==='/'||key==='l'){e.preventDefault();launch(screenEl)}
 if(key==='z'&&!panel)runAction('focus');
 if(key==='w'&&!panel)library();
 if(panel==='library'&&(key==='arrowleft'||key==='arrowright'))runAction(key==='arrowleft'?'wallprev':'wallnext');
});
function handleNative(message){
 const {type,data}=message;
 switch(type){
 case 'boot':startup(data);break;
 case 'taskbar':renderTaskbar(data);break;
 case 'config':refreshConfig(data);break;
 case 'pref':given(data.key,data.value);if(panel==='settings')refreshSettings();break;
 case 'catalog':setCatalog(data);if(panel==='files')fileStack();break;
 case 'running':updateRunning(data);break;
 case 'weather':currentWeather=data.value;offlineWeather=data.offline;renderWeather();break;
 case 'media':refreshMedia(data);break;
 case 'line':renderLine(data);break;
 case 'notice':notice(String(data));break;
 case 'windows':receiveWindows(data);break;
 case 'rest':if(data&&windowChoice)closePanels();setRest(data);break;
 case 'visible':screenOn=data;if(screenOn){fit();drawTime();updateFocus();updateTrack()}else{closePanels();clearMag()}requestLine();break;
 case 'action':if(panel===data||(panel==='launch'&&data==='launcher'))closePanels();else runAction(data);break;
 }
}
new ResizeObserver(()=>{if(root.clientWidth&&root.clientHeight)fit()}).observe(root);
setInterval(()=>{if(config&&screenOn){drawTime();if(!resting)updateTrack();if(!resting||focusEnd)updateFocus()}},1000);
setInterval(()=>{if(config&&screenOn&&!resting){renderWeather();send('pulse')}},60000);
if(api){api.addEventListener('message',e=>handleNative(e.data));send('init')}
