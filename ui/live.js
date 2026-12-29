const api=window.chrome?.webview;
function send(op,key='',value=''){if(api)api.postMessage({op,key,value})}
window.addEventListener('error',ev=>send('error','',String(ev.message||'')+' line '+ev.lineno));
window.addEventListener('unhandledrejection',ev=>send('error','',String(ev.reason)));

let config=null,screenReady=false,appliedWall=0,loadingId=0,wallToken=0,store={},realApps=[],localFiles=[],isPrimary=false,artwork=null,activeApps=new Set(),shortcut=false,currentWeather=null,offlineWeather=false,screenOn=true,hasNative=false;
let page=new URLSearchParams(location.search);view=page.get("screen")==="side"?"side":"main";
const screenEl=view==='side'?side:main;
root.dataset.view=view;
const dockHost=$('.dockwrap',screenEl);
let barPixels=null,heldPixels=0,lowerTimer=0,peekTimer=0;
function placeDock(){
 // Win32 reports physical pixels. The WebView and artwork have separate scales.
 const pixels=barPixels===null?(!config?.taskbar?48*devicePixelRatio:0):heldPixels;
 const inset=Math.ceil(pixels/(scale*devicePixelRatio));
 screenEl.style.setProperty('--bar-height',inset+'px');
 document.body.classList.toggle('withbar',inset>0);
}
function lowerDock(){
 if(barPixels!==0||dockHost.matches(':hover')||drag?.started)return;
 heldPixels=0;placeDock();
}
function peekDock(){
 if(view!=='main'||(!zen&&!main.classList.contains('hidedock')))return;
 clearTimeout(peekTimer);main.classList.add('edgePeek');
 peekTimer=setTimeout(()=>main.classList.remove('edgePeek'),1600);
}
function renderTaskbar(value){
 const px=typeof value==='boolean'?(value?48*devicePixelRatio:0):Number(value?.height);
 if(!Number.isFinite(px)||px<0)return;
 const prev=barPixels;
 barPixels=px;clearTimeout(lowerTimer);
 if(px){
  heldPixels=px;placeDock();
  if(!prev&&config?.taskbar)peekDock();
 }else if(heldPixels)lowerTimer=setTimeout(lowerDock,210);
 else placeDock();
}
dockHost.addEventListener('pointerleave',()=>{
 if(barPixels===0&&heldPixels){clearTimeout(lowerTimer);lowerTimer=setTimeout(lowerDock,120)}
});
screenEl.addEventListener('pointermove',e=>{
 if(e.clientY>=innerHeight-9&&!panel)peekDock();
});
function fit(){
 const w=view==='main'?1920:1080,h=view==='main'?1080:1920;
 const sw=root.clientWidth,sh=root.clientHeight;
 if(!sw||!sh)return;
 scale=Math.min(sw/w,sh/h);
 placeDock();
 Object.assign(display.style,{left:'0px',top:'0px',width:sw/scale+'px',height:sh/scale+'px',transform:'scale('+scale+')'});
 screenEl.style.width=(sw/scale)+'px';screenEl.style.height=(sh/scale)+'px';
 if(config)fitDock();
}
function remember(key,value){store[key]=value;send('save',key,value)}
function saveTasks(){remember('tasks',toDos)}
function storeDock(){remember('dock',pinned.slice())}
function saveTimer(){remember('timer',{focusLength,focusEnd,remaining,focusTask})}
function savePosition(){
 const coords={};
 $$('.movable',screenEl).forEach(el=>{if(el.style.left)coords[el.id]=[el.offsetLeft,el.offsetTop]});
 remember(positionKey(),coords)
}
function saveVisual(){remember('visual',{hideDock:main.classList.contains('hidedock'),hideClock:main.classList.contains('noclock'),hideShelf:main.classList.contains('noshelf'),opacity:Math.round(100*parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--panel')))})}
function given(key,val){
 store[key]=val;
 if(key===deskKey()){optionsHere=val||{};restorePins();applyDock();renderDocks()}
 if(key==='toolPins'&&panel==='hub')paintHub();
 if(key==='commute')renderWeather();
 if(key==="countdown")taskHead();
 if(key==="lyricSize")applySongSize();
 if(key==='tasks'){toDos=val||{};drawCalendar();drawTasks()}
 if(key==='timer'&&val){focusTask=val.focusTask||'';focusLength=val.focusLength||25;remaining=Number.isFinite(val.remaining)?val.remaining:1500;focusEnd=val.focusEnd||0;updateFocus();drawTimer();drawAudio()}
 if(key==='tab'&&shelves[val]){tab=val;makeShelf()}
 if(key==='dock'&&Array.isArray(val)&&!Array.isArray(optionsHere.main)){pinned=val.filter(a=>realApps.includes(a)).slice(0,14);renderDocks()}
 if(key==='visual'&&val){
  main.classList.toggle('hidedock',!!val.hideDock);main.classList.toggle('noclock',!!val.hideClock);main.classList.toggle('noshelf',!!val.hideShelf);
  document.documentElement.style.setProperty('--panel',String(clamp(+val.opacity||32,10,80)/100));
 }
 if((key===positionKey()||key==='pos-'+view&&!store[positionKey()])&&val){
  $$('.movable',screenEl).forEach(el=>{
   el.removeAttribute('style');const p=val[el.id];if(!p)return;
   Object.assign(el.style,{left:clamp(+p[0],14,screenEl.offsetWidth-el.offsetWidth-14)+'px',top:clamp(+p[1],15,screenEl.offsetHeight-el.offsetHeight-146)+'px',bottom:'auto',right:'auto'});
  });
 }
 if(view==='main'&&(key==='pos-main'||key===positionKey()))positionShelf();
 if(key==='zen'&&zen!==!!val)toggleZen();
}
function setCatalog(v){
 phonetic=v.phonetic||{};makeCatalog(v);restorePins();
 if(!drag?.started){makeShelf();renderDocks()}
 else{const delayed=()=>{if(!drag?.started){makeShelf();renderDocks()}else setTimeout(delayed,500)};setTimeout(delayed,500)}
 if(panel==='launch')launchResults();
}
function updateRunning(names){
 activeApps=new Set(names);
 $$('.dockitem[data-app]').forEach(e=>e.classList.toggle('running',activeApps.has(e.dataset.app)));
}
function wallPath(id,v,mini=false){return (mini?'thumb/':'hd/')+pad(id)+'-'+v+(mini?'.jpg':'.png')+'?v=110'}
const titleFor=id=>config?.titles?.[id]||'雾湖晨光';
const labelTime=n=>n===0?'已暂停':n>=60?n/60+' 小时':n+' 分钟';
const intervals=[0,1,5,10,15,30,60,120,240,720];
const groups={all:'全部',mist:'雾湖',light:'晨光',fav:'收藏'};
function pool(){return config.ids.filter(id=>config.group==='all'||(config.group==='mist'&&id<10)||(config.group==='light'&&id>10)||(config.group==='fav'&&config.favorites.includes(id)))}
function timerLabel(){return config.minutes?'每 '+labelTime(config.minutes)+'轮换':'已暂停轮换'}
async function changeWall(id){
 if(screenReady&&(!screenOn||resting))return;
 if(appliedWall===id&&loadingId===0)return;
 if(loadingId===id)return;
 const token=++wallToken;loadingId=id;
 const surface=$('.scenery',screenEl),had=appliedWall>0;
 const item=new Image();item.className='wall';
 item.alt='';item.draggable=false;
 item.src=wallPath(id,view);
 try{await item.decode()}catch{
  item.src=wallPath(id,view,true);
  try{await item.decode()}catch{loadingId=0;send('error','','wall failed '+id);return}
 }
 if(token!==wallToken)return;
 if(had&&config.transitions&&screenOn&&!resting&&!matchMedia('(prefers-reduced-motion: reduce)').matches){
  const old=[...surface.children];
  surface.append(item);
  const a=item.animate([{opacity:0},{opacity:1}],{duration:1720,easing:'cubic-bezier(.34,.12,.19,1)',fill:'both'});
  a.finished.then(()=>{item.style.opacity='1';a.cancel();old.forEach(el=>el.remove())}).catch(()=>{});
 }else surface.replaceChildren(item);
 appliedWall=id;loadingId=0;screenEl.dataset.wall=id;
 paintScene(id);
 screenEl.classList.toggle('morning',id>=11);
 if(!screenReady){screenReady=true;send('ready','',item.naturalWidth+'x'+item.naturalHeight+' '+id)}
}
function cover(id,orient='main'){
 return `<span class="cover"><img src="${wallPath(id,orient,true)}" alt=""></span>`
}
function mediaArt(){
 if(artwork?.cover&&/^data:image\/(jpeg|png|webp);base64,[a-z0-9+/=]+$/i.test(artwork.cover))return `<span class="cover"><img src="${artwork.cover}" alt=""></span>`;
 return `<span class="cover vinyl" aria-hidden="true"><span class="recordLabel"><img src="${wallPath(config.current,'main',true)}" alt=""></span></span>`
}
function mediaPos(){if(!artwork)return 0;return Math.max(0,Math.min(artwork.total,artwork.pos+(artwork.playing?(Date.now()-artwork.at)/1000:0)))}
function paintProgress(e,t){
 const total=artwork?.total;
 if(!(total>0))return;
 t=clamp(t,0,total);
 const el=$('.pgtime',e.parentElement),time=duration(t),full=duration(total);
 if(el.textContent!==time)el.textContent=time;
 e.setAttribute('aria-valuetext',time+' / '+full);
 e.style.setProperty('--pct',Math.min(100,t/total*100)+'%');
}
function updateTrack(){
 if(!artwork||!artwork.total)return;
 const t=mediaPos();
 $$('.progress input',screenEl).forEach(e=>{
  if(e.matches(':active'))return;
  e.value=Math.floor(t);
  paintProgress(e,t);
 });
}
let lyricSource='';
function renderLine(data){
 const valid=typeof data==='string'&&data.length<1500000&&data.startsWith('data:image/png;base64,');
 lyricSource=valid?data:'';
 $$('.liveLine',screenEl).forEach(line=>{
  const img=$('img',line);
  line.classList.toggle('hasLine',!!lyricSource);
  if(lyricSource)img.src=lyricSource;else img.removeAttribute('src');
  line.title=lyricSource?'关闭网易云桌面歌词':'开启或关闭网易云桌面歌词';
 });
}
function lyricSlot(){
 return `<button class="liveLine" data-media="lyrics" aria-label="切换网易云歌词" title="切换网易云歌词"><img alt=""><span class="noLine">${g('music',17)} 网易云音乐<span class="tagDot"></span>${artwork.known===false?'已连接':artwork.playing?'正在播放':'已暂停'}</span><span class="lyricFlag">词</span></button>`
}
function mediaControls(){
 const a=artwork;
 const label=a.engine==='netease'?'网易云音乐':'系统媒体';
 const line=a.engine==='netease'?lyricSlot():'';
 const progress=a.total>0?`<div class="progress"><span class="pgtime">${duration(mediaPos())}</span><input aria-label="播放进度" type="range" data-range="seek" ${a.canSeek?'':'disabled'} min="0" max="${Math.max(1,Math.ceil(a.total))}" value="${Math.floor(mediaPos())}"><span>${duration(a.total)}</span></div>`:line?'':`<div class="mediaSource"><span>${g('music',17)}${label}</span><i></i><span>${a.known===false?'已连接':a.playing?'正在播放':'已暂停'}</span></div>`;
 return line+progress+`<div class="playcontrols"><button data-action="library" title="壁纸库">${g('photo')}</button><button data-media="back" aria-label="上一首" ${a.canPrev?'':'disabled'}>${g('back')}</button><button data-media="play" class="playbtn" aria-label="${a.playing?'暂停':'继续'}" ${a.canPlay?'':'disabled'}>${g(a.playing?'pause':'play')}</button><button data-media="next" aria-label="下一首" ${a.canNext?'':'disabled'}>${g('forward')}</button><button data-action="choosemusic" title="选择音乐应用">${g('music')}</button></div>`
}
function idleControls(){
 const fav=config.favorites.includes(config.current);
 return `<div class="playcontrols idlecontrols"><button title="收藏当前壁纸" data-favorite="${config.current}" class="favorite ${fav?'liked':''}">${g(fav?'liked':'heart')}</button><button data-action="wallnext">换一组</button><button data-action="wallpause">${config.minutes?'暂停轮换':'继续轮换'}</button><button data-action="choosemusic">打开音乐</button></div>`;
}
function refreshMedia(v){
 const changed=!artwork!==!v||(artwork&&v&&['engine','title','artist','cover','playing','total','known','canPlay','canNext','canPrev','canSeek'].some(k=>artwork[k]!==v[k]));
 if(v?.engine!=='netease'||v?.title!==artwork?.title||v?.artist!==artwork?.artist)lyricSource='';
 artwork=v;
 if(changed)drawAudio();else updateTrack();
}
function drawAudio(){
 if(!config)return;
 const a=artwork,c=config.current;
 const name=esc(a?a.title:titleFor(c));
 const sub=esc(a?(a.artist||'系统媒体'):(tools.cloud?'网易云未连接 · 当前为壁纸':'双屏壁纸 · '+timerLabel()));
 const art=a?mediaArt():cover(c);
 const controls=a?mediaControls():idleControls();
 const badge=a?wave():g('photo',23);
 const artAction=!a?'library':a.engine==='netease'?'opencloud':'choosemusic';
 const artLabel=!a?'打开壁纸库':a.engine==='netease'?'打开网易云音乐':'打开音乐应用';
 const desc=`<div class="songmeta"><strong title="${name}">${name}</strong><small>${sub}${a?.engine==='netease'&&icons['网易云音乐']?'<img class="sourceIcon" src="'+icons['网易云音乐']+'" alt="网易云音乐" title="网易云音乐">':''}</small></div>`;
 document.body.classList.toggle('paused',!a?.playing);
 $('#player').innerHTML=`<button class="artBtn" data-action="${artAction}" aria-label="${artLabel}" title="${artLabel}">${art}</button><div class="sideplay"><div class="trackbar">${desc}<button data-action="library" title="壁纸库">${badge}</button></div>${controls}</div>`;
 $('#isle').classList.toggle('expanded',expanded);
 const mini=$('#islemini'),body=$('#islebody');
 mini.hidden=expanded;body.hidden=!expanded;mini.setAttribute('aria-expanded',String(expanded));mini.setAttribute('aria-label',zen?'专注计时器':'展开灵动岛');
 mini.innerHTML=zen?`${g('moon',19)}<small>专注</small><strong class="timerDigits">${duration(remaining)}</strong>`:art+`<strong>${name}</strong>${badge}`;
 body.innerHTML=expanded?`<div class="miniplayer ${a?'':'idle'}"><div class="minihead"><button class="artBtn" data-action="${artAction}" aria-label="${artLabel}" title="${artLabel}">${art}</button>${desc}<button class="collapse" data-action="island" aria-label="收起灵动岛">${g('up')}</button>${a?wave():''}</div>${controls}</div>`:'';
 if(a?.engine==='netease')renderLine(lyricSource);
 requestLine();
 updateTrack();
}
function wName(code){return code===0?'晴':code===1?'少云':code===2?'多云':code===3?'阴':code<=48?'雾':code<=57?'毛毛雨':code<=67?'雨':code<=77?'雪':code<=82?'阵雨':code<=86?'阵雪':'雷雨'}
function wIcon(code,day,size=26){
 let mark=code<2?(day?'sun':'moon'):code<4?'cloud':code<=48?'mist':code<=67?'rain':code<=77?'snow':code<=82?'rain':code<=86?'snow':'rain';
 return `<i class="wxmark ${mark}">${g(mark,size)}</i>`
}
function recentWeather(){
 let c=currentWeather?.current;if(!config?.weather||!c)return null;
 const offset=Number(currentWeather.utc_offset_seconds)||0;
 const elapsed=Date.now()-Date.parse(c.time+':00Z')+offset*1000;
 if(!Number.isFinite(elapsed)||elapsed>10800000||elapsed< -3600000)return null;
 return c;
}
const weatherLabel=()=>config?.city?config.city+'天气':'天气';
function renderWeather(){
 const c=recentWeather(),b=$('.weatherbtn');
 let lunar='';
 try{lunar=new Intl.DateTimeFormat('zh-CN-u-ca-chinese',{month:'long',day:'numeric'}).format(new Date())}catch{}
 b.innerHTML=c?`${wIcon(c.weather_code,c.is_day,26)}<strong>${Math.round(c.temperature_2m)}°</strong><span>${esc(config.city||"天气")} · ${wName(c.weather_code)}</span>`:`${g('calendar',20)}<span>${esc(lunar||weatherLabel())}</span>`;
 b.title=c?weatherLabel()+' · '+c.time.slice(-5)+(offlineWeather?' · 缓存':''):'查看天气';
 renderRain();if(panel==='weather')weatherPanel();
}
function weatherPanel(){
 if(!config.city){citySetup();return}
 const c=recentWeather();
 if(!c){
  const box=popup(main,'weather','weatherpop',`<h3>${esc(weatherLabel())}</h3><p style="margin:22px 0">${config.weather?'暂时没有可用的天气数据。':'天气更新已关闭。'}</p><button class="secondary" data-action="weatherreload">${config.weather?'重新获取':'开启天气更新'}</button>`,false);
  anchorClock(box);return
 }
 const d=currentWeather.daily,h=currentWeather.hourly;
 const ix=Math.max(0,d.time.indexOf(c.time.slice(0,10)));
 let begin=Math.max(0,h.time.findIndex(t=>t>=c.time.slice(0,13)+':00'));
 const rows=h.time.slice(begin,begin+5).map((t,i)=>{
  const j=Math.max(0,d.time.indexOf(t.slice(0,10)));
  return `<span>${i?t.slice(11,13)+' 时':'现在'}${wIcon(h.weather_code[begin+i],t>=d.sunrise[j]&&t<d.sunset[j],22)}<b>${Math.round(i?h.temperature_2m[begin+i]:c.temperature_2m)}°</b></span>`
 }).join('');
 const box=popup(main,'weather','weatherpop',`<h3>${esc(config.city||'天气')} <small>　${esc(c.time.slice(-5))} ${offlineWeather?'缓存':'更新'}</small></h3><div class="now">${wIcon(c.weather_code,c.is_day,45)}<strong>${Math.round(c.temperature_2m)}°</strong><p>${wName(c.weather_code)}　体感 ${Math.round(c.apparent_temperature)}°<br>最高 ${Math.round(d.temperature_2m_max[ix])}°　最低 ${Math.round(d.temperature_2m_min[ix])}°</p></div><div class="hours">${rows}</div><div class="source"><small>Open-Meteo · CC BY 4.0</small><button title="刷新天气" data-action="weatherreload">${g('undo',16)} 刷新</button></div>`,false);
 anchorClock(box);
}
function refreshConfig(next){
 config=next;
 placeDock();
 scenerySettings();
 if(config.minutes)lastMinutes=config.minutes;
 changeWall(config.current);
 drawAudio();renderWeather();
 if(panel==='library')renderLibrary();
 if(panel==='settings')refreshSettings();
}
function startup(state){
 deviceId=state.device||view;tools=state.tools||{};optionsHere=state.data?.[deskKey()]||{};
 isPrimary=!!state.primary;shortcut=state.shortcut;hasNative=true;config=state.settings;store=state.data||{};
 placeDock();
 if(config.minutes)lastMinutes=config.minutes;
 artwork=state.media||null;
 currentWeather=state.weather||null;
 fit();drawTime();setCatalog(state.index);applyDock();applySongSize();drawTimer();drawAudio();drawCalendar();drawTasks();
 for(let [k,v] of Object.entries(store))given(k,v);
 scenerySettings();
 renderWeather();changeWall(config.current);
}
function deskReport(){
 const i=$('.scenery img:last-child',screenEl);
 const dockWrap=$('.dockwrap',screenEl);
 const localClock=$(view==='side'?'#sideClock':'.time',screenEl);
 const clockText=localClock?.textContent||'',clockVisible=!!localClock?.getClientRects().length;
 const line=$('.liveLine img',screenEl);
 const words={live:!!lyricSource,loaded:!!line&&line.complete&&line.naturalWidth>0,width:line?.naturalWidth||0,height:line?.naturalHeight||0};
 const dockBox=$('.dock',screenEl),rect=dockBox.getBoundingClientRect();
 const dockInfo={raised:barPixels>0,barPixels,inert:dockWrap.inert,opacity:parseFloat(getComputedStyle(dockWrap).opacity)*parseFloat(getComputedStyle(dockBox).opacity),reserved:document.body.classList.contains('withbar'),bottomGap:Math.round((innerHeight-rect.bottom)*devicePixelRatio),fits:rect.left>=0&&rect.right<=innerWidth};
 return {view,toolsReady:!!tools.hotkey,quick:!!tools.available,icons:Object.keys(icons).length,air:ambientReport(),ready:screenReady,appliedWall,theme:config?.group,minutes:config?.minutes,physical:[Math.round(innerWidth*devicePixelRatio),Math.round(innerHeight*devicePixelRatio)],source:i?[i.naturalWidth,i.naturalHeight]:null,apps:realApps.length,files:localFiles.length,dock:view==='side'?sidePins.length:pinned.length,dockInfo,weather:!!recentWeather(),player:!!artwork,mediaEngine:artwork?.engine||'',words,hasTitle:!!artwork?.title,hasArtist:!!artwork?.artist,playing:!!artwork?.playing,clock:!!clockText,clockText,clockVisible,broken:$$('img[src]',screenEl).filter(i=>i.complete&&!i.naturalWidth).length,panel,zen}
}
window.deskReport=deskReport;
