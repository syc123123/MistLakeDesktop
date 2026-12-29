// Each screen keeps its own controls. Earlier releases used one record per orientation.
let deviceId='',tools={},optionsHere={},phonetic={},lastLayout=null,previewTimer=0,hoverRow=false;
const deskKey=()=>'desk-'+deviceId,positionKey=()=>'pos-'+view+'-'+deviceId;
function matchesText(name,q){return normalize(name+' '+(phonetic[name]||'')).includes(normalize(q))}
function restorePins(){
 const list=optionsHere[view];if(!Array.isArray(list))return;
 const pins=list.filter(k=>realApps.includes(k));
 if(view==='side')sidePins=pins.slice(0,6);else pinned=pins.slice(0,14);
}
function savePins(){
 optionsHere[view]=[...(view==='side'?sidePins:pinned)];
 remember(deskKey(),optionsHere);
}
function renderFolders(){
 const dock=$('.dock',screenEl);
 const add=(tools.folders||[]).map((name,i)=>`<button class="dockitem directory" data-dir="${i}" title="${esc(name)}"><span class="tip">${esc(name)}</span><span class="icon">${g('folder',38)}<small>${esc(name.slice(0,3))}</small></span></button>`).join('');
 if(add)dock.insertAdjacentHTML('beforeend','<i class="dockline"></i>'+add);
 fitDock();
}
function fitDock(){
 const dock=$('.dock',screenEl);
 if(!dock||!dock.childElementCount)return;
 dock.style.zoom='';
 const available=screenEl.offsetWidth-84;
 if(available>0&&dock.offsetWidth>available)dock.style.zoom=String(Math.floor(1000*available/dock.offsetWidth)/1000);
}
function applyDock(){
 screenEl.style.setProperty('--dock-size',(optionsHere.size??(view==='side'?51:46))+'px');
 screenEl.style.setProperty('--hover-factor',String((optionsHere.zoom??15)/41));
 screenEl.classList.toggle('locked',!!optionsHere.lock);
}
function applySongSize(){
 const size=store.lyricSize||'normal';
 document.body.dataset.lyric=size;
}
function flipPin(k){
 const list=view==='side'?sidePins:pinned,limit=view==='side'?6:14;
 if(!realApps.includes(k))return;
 if(list.includes(k)){list.splice(list.indexOf(k),1);notice('已从本屏移除 '+nice(k))}
 else if(list.length<limit){list.push(k);notice('已固定到本屏 Dock')}
 else{notice('本屏最多固定 '+limit+' 个应用，请先移除一个');return}
 savePins();renderDocks();
}
const choice=(id,title,items,value)=>`<label class="formLine">${title}<select id="${id}">${items.map(([val,name])=>`<option value="${esc(val)}" ${String(val)===String(value)?'selected':''}>${esc(name)}</option>`).join('')}</select></label>`;
function sheet(name,title,body,actions='',back=true){
 const box=popup(screenEl,name,'sheet',`<h3>${title}</h3>${body}<div class="sheetActions">${back?'<button data-x="hub" class="secondary">返回工具</button>':''}${actions}</div>`);
 box.parentElement.setAttribute('aria-label',title);
 return box;
}
const okBtn=(key,label='保存')=>`<button class="primary" data-x="${key}">${label}</button>`;
function hubItems(){
 const key=tools.available?'Ctrl + Alt + '+tools.hotkey:'在快捷键设置中更换';
 return [
  ['quick','search','快捷搜索',key,'搜索 拼音 应用 窗口 记事 ss search',true],
  ['dock','monitor','本屏 Dock 与布局','大小、悬停与位置锁定','底栏 任务栏 布局 图标 屏幕'],
  ['work','pair','窗口工作区','保存和恢复窗口位置','分屏 工作区 gzq 窗口',true],
  ['undo','undo','撤回窗口移动','回到上一次的位置','还原 撤销 跨屏',true],
  ['folders','folder','常用目录',(tools.folders?.length||0)+' / 4 个固定目录','项目 文件夹 目录 ml 创建 新建'],
  ['shelf','grid','文件暂存区','收集后一次拖走','临时 文件 拖放 zc zcq',true],
  ['player','music','音乐与歌词',tools.cloud?'已锁定网易云音乐':'自动选择播放器','网易云 播放 音量 字号 yy gc'],
  ['schedule','photo','壁纸时间表','分时轮换与临时停留','壁纸 轮换 暂停 bz 计划'],
  ['city','cloud','天气与通勤',config.city||'搜索城市','下雨 地点 城市 天气 tq'],
  ['deadline','calendar','倒数日',store.countdown?.name||'在日程屏显示','日历 倒计时 截止 日期 dsr'],
  ['hotkey','switch','快捷键与启动','热键和桌面快捷方式','快捷方式 启动 自启 热键 kjj'],
  ['brightness','sun','当前屏幕亮度','按需检测显示器支持','亮度 屏幕 明暗 ld',true]
 ];
}
function hubPins(){
 const list=Array.isArray(store.toolPins)?store.toolPins:[];
 const ids=new Set(hubItems().map(a=>a[0]));
 return [...new Set(list.filter(id=>ids.has(id)))].slice(0,4);
}
function paintHub(){
 const grid=$('.tileGrid',activeOverlay);
 if(!grid)return;
 const pins=hubPins(),q=normalize($('#toolQuery').value);
 const rank=id=>pins.includes(id)?pins.indexOf(id):4;
 const items=hubItems().sort((a,b)=>rank(a[0])-rank(b[0])).filter(([id,,title,note,tags])=>normalize([title,note,id,tags].join(' ')).includes(q));
 grid.innerHTML=items.map(([id,icon,title,note,,native])=>{
  const pin=pins.includes(id),label=(pin?'取消置顶':'置顶')+title;
  return `<div class="toolRow ${pin?'pinned':''}">
   <button class="tile" data-${native?'tool':'x'}="${id}"><i>${g(icon,23)}</i><b>${title}</b><small>${esc(note)}</small></button>
   <button class="toolPin" data-tool-pin="${id}" aria-pressed="${pin}" title="${label}" aria-label="${label}">${g('pin',16)}</button>
  </div>`;
 }).join('');
 $('#toolEmpty').hidden=items.length>0;
 $('#clearTool').hidden=!$('#toolQuery').value;
 $('#toolCount').textContent=q?items.length+' 项结果':pins.length?'已置顶 '+pins.length+' / 4':'点图钉置顶常用工具';
}
function hub(){
 const info=tools.screens?.find(w=>w.device===deviceId);
 const box=sheet('hub','桌面工具',`<div class="hubMeta">${view==='main'?'时钟与应用':'日程与音乐'}<i></i>${info?.width||Math.round(innerWidth*devicePixelRatio)} × ${info?.height||Math.round(innerHeight*devicePixelRatio)}<span id="toolCount" aria-live="polite"></span></div>
 <div class="hubSearch">${g('search',20)}<input id="toolQuery" aria-label="搜索桌面工具" placeholder="搜索工具，例如壁纸、文件、歌词" autocomplete="off" spellcheck="false"><button id="clearTool" aria-label="清除搜索" data-x="clearTool" hidden>${g('close',16)}</button><kbd>↵</kbd></div>
 <div class="tileGrid"></div><div id="toolEmpty" hidden>没找到对应的工具。按 Esc 清除搜索。</div>`,
 `<button class="repairBar" data-action="repairbar" title="重新检测系统任务栏，雾湖管理的自动隐藏会短暂关闭再恢复">${g('undo',17)}修复底栏</button><button class="secondary" data-action="settings">控制中心 ${g('next',15)}</button>`,false);
 box.classList.add('toolHub');
 const field=$('#toolQuery',box);
 field.oninput=paintHub;paintHub();field.focus({preventScroll:true});
}
function clearTool(){
 const field=$('#toolQuery');field.value='';paintHub();field.focus();
}
function hubKey(e,key){
 if(panel!=='hub')return false;
 const field=$('#toolQuery');
 if(key==='escape'&&field.value){e.preventDefault();clearTool();return true}
 const tiles=$$('.tile',activeOverlay);
 if(key==='enter'&&e.target===field){e.preventDefault();tiles[0]?.click();return true}
 const i=tiles.indexOf(e.target);
 if(i<0&&e.target!==field)return false;
 if(!['arrowdown','arrowup','arrowleft','arrowright'].includes(key))return false;
 if(i<0&&(key==='arrowleft'||key==='arrowright'))return false;
 e.preventDefault();
 if(!tiles.length)return true;
 const step={arrowleft:-1,arrowright:1,arrowdown:2,arrowup:-2}[key];
 const next=i<0?(step>0?0:tiles.length-1):i+step;
 if(next<0)field.focus();else tiles[Math.min(next,tiles.length-1)].focus();
 return true;
}
function dockSettings(){
 const info=tools.screens?.find(w=>w.device===deviceId);
 const list=view==='side'?sidePins:pinned;
 const size=optionsHere.size??(view==='side'?51:46),zoom=optionsHere.zoom??15;
 const box=sheet('dockSetup','本屏 Dock 与布局',`
 <p>屏幕 ${info?.no||1}　·　拖动固定图标可排序。调整只作用于这块屏幕。</p>
 <div class="dockDemo">${list.slice(0,5).map(k=>imageIcon(k)).join('')||g('grid',42)}</div>
 <label class="formLine">图标大小<input id="dockSize" type="range" value="${size}" min="34" max="60"><span>${size} px</span></label>
 <label class="formLine">悬停放大<input id="dockZoom" type="range" value="${zoom}" min="0" max="45" step="1"><span>${zoom}%</span></label>
 <label class="formLine">锁定卡片位置<input type="checkbox" id="lockWidgets" ${optionsHere.lock?'checked':''}></label>
 ${choice('layoutRole','界面布局',[['','自动识别'],['main','时钟与应用'],['side','日程与音乐']],info?.mode||'')}
 <p>切换布局会重新加载桌面。图标尺寸按屏幕比例缩放。</p>
 <div class="sheetActions"><button class="secondary" data-x="restoreLayout">重置本屏位置</button>${lastLayout?'<button class="secondary" data-x="revertLayout">撤销重置</button>':''}</div>`,okBtn('saveDock'));
 const draw=()=>{
  const size=+$('#dockSize').value,zoom=+$('#dockZoom').value;
  $('.dockDemo',box).style.setProperty('--test-size',size+'px');
  $('.dockDemo',box).style.setProperty('--test-zoom',String(1+zoom/100));
  $('#dockSize').nextElementSibling.textContent=size+' px';$('#dockZoom').nextElementSibling.textContent=zoom+'%';
 };
 box.oninput=draw;draw();
}
function hotkeyPanel(){
 sheet('hotkeys','快捷键与启动',`<p>搜索应用、窗口与桌面文件。输入 &gt; 查看暂存区、工作区和固定目录，输入「+ 明早9点交稿」可以快速记事。</p>
 ${choice('changeKey','Ctrl + Alt +',Array.from('ABCDEFGHIJKLMNOPQRSTUVWXYZ',c=>[c,c]),tools.hotkey||'K')}
 <p>${tools.available?'搜索快捷键已启用':'热键未注册，请选择其他字母'}。关闭搜索框按 Esc。</p>
 <hr><p>${shortcut?'Ctrl + Alt + F11 可切换桌面。':'切换热键被占用，请双击托盘山形图标。'}程序已退出时，使用「打开雾湖桌面」重新进入。</p>
 <button class="secondary" data-tool="shortcut">创建桌面快捷方式</button>`,okBtn('saveKey'));
}
function playerSetup(){
 sheet('audioSetup','音乐与歌词',`${choice('sourceMode','播放来源',[['auto','自动选择'],['on','锁定网易云音乐']],tools.cloud?'on':'auto')}
 ${choice('lineSize','歌词大小',[['small','小'],['normal','标准'],['large','大']],store.lyricSize||'normal')}
 <p>网易云播放时点击「词」开关桌面歌词。将鼠标放在唱片上滚动，每格调整 4% 的网易云应用音量。</p><p>控制无响应时，请检查网易云「设置 → 快捷键 → 启用全局快捷键」。</p>`,okBtn('saveAudio'));
}
function scheduleSetup(){
 const phases=config.phases||[5,10,16,19];
 const blocks=['晨间','日间','傍晚','夜间'].map((title,i)=>`<div class="phase"><label>${title} <select data-phase="${i}">${Array.from({length:24},(_,h)=>`<option value="${h}" ${phases[i]===h?'selected':''}>${pad(h)}:00</option>`).join('')}</select></label><div>${config.ids.map(id=>`<button data-plan="${id}" aria-pressed="${!!config.playlists?.[i]?.includes(id)}" aria-label="${esc(titleFor(id))}" title="${esc(titleFor(id))}">${cover(id)}</button>`).join('')}</div></div>`).join('');
 sheet('schedule','壁纸时间表',`<p>选择每个时段的起点和画面。留空使用原推荐，继续遵守当前分组与收藏。</p>${blocks}
 <p>${config.hold>Date.now()?'暂留至 '+new Date(config.hold).toLocaleString('zh-CN'):'只想暂时保留这张壁纸？'}</p>
 <div class="filebar"><button data-hold="60">留一小时</button><button data-hold="night">留到 20:00</button><button data-hold="0">取消暂留</button></div>`,okBtn('saveSchedule','启用时间表'));
}
function deadlineSetup(){
 const v=store.countdown||{};
 sheet('deadline','倒数日',`<p>在日程屏日期下显示一件重要的事。</p>
 <input class="entry" id="eventName" maxlength="20" placeholder="项目交付" value="${esc(v.name||'')}">
 <div class="dates"><input id="eventDate" type="date" value="${esc(v.day||dayKey(today))}"><input id="eventTime" type="time" value="${esc(v.time||'')}"></div>`,'<button class="secondary" data-x="noDeadline">移除</button>'+okBtn('saveDeadline'));
}
function folderSetup(){
 const rows=(tools.folders||[]).map((name,i)=>`<div class="filebar"><button data-dir="${i}">${esc(name)}</button><button data-unpin="${i}">移除入口</button></div>`).join('');
 sheet('folders','常用目录',`<p>固定到两屏 Dock，最多 4 个。移除入口不影响文件。空格预览文件，Ctrl + D 加入暂存。</p>${rows}`,'<button class="secondary" data-tool="project">新建项目目录</button><button data-tool="pin" class="primary">固定目录</button>');
}
function citySetup(){
 const d=store.commute||{start:8,end:18,prob:60};
 const hours=Array.from({length:24},(_,h)=>[h,pad(h)+':00']);
 sheet('city','天气与通勤',`<p>当前城市　${esc(config.city||'未设置')}。搜索会把输入的地名发送给 Open-Meteo，确认城市后按当地坐标请求天气。</p>
 <div class="filebar"><input class="entry" id="cityQuery" maxlength="40" placeholder="输入城市名"><button class="secondary" data-x="findCity">搜索</button></div>
 <div id="cityRows"></div>
 ${choice('morningTrip','出发',hours,d.start)}${choice('eveningTrip','返回',hours,d.end)}
 ${choice('rainChance','提示降水概率',[['0','不提示'],['40','≥ 40%'],['60','≥ 60%'],['80','≥ 80%']],d.prob)}
 <p>取下一次通勤前后一小时的预报。缓存过期时不提示。</p>`,'<button class="secondary" data-city="-1">清除城市</button>'+okBtn('saveTrips','保存通勤时间'));
 $('#cityQuery').onkeydown=e=>{if(e.key==='Enter'&&!e.isComposing)$('[data-x=findCity]').click()};
}
function renderRain(){
 const c=recentWeather(),h=currentWeather?.hourly,d=store.commute||{start:8,end:18,prob:60};
 if(!c||!d.prob||!h?.precipitation_probability||offlineWeather||!Array.isArray(h.time))return;
 const local=Date.now()+1000*(currentWeather.utc_offset_seconds||0);
 const chance=h.time.map((s,i)=>({end:Date.parse(s+':00Z'),value:h.precipitation_probability[i]}))
 .filter(x=>x.end>local&&x.end<=local+6*3600000&&[+d.start,+d.end].some(t=>[t,(t+1)%24].includes(new Date(x.end).getUTCHours()))&&x.value>=d.prob)
 .sort((a,b)=>b.value-a.value)[0];
 if(!chance)return;
 const hour=new Date(chance.end-3600000).getUTCHours();
 const line=pad(hour)+'–'+pad((hour+1)%24)+' 时降水 '+chance.value+'%';
 $('.weatherbtn').insertAdjacentHTML('beforeend',`<span class="rain">${line}</span>`);
}

function extraClick(btn,d){
 if(productivityClick(d))return true;
 if(d.toolPin){
  const pins=hubPins(),id=d.toolPin;
  if(!pins.includes(id)&&pins.length===4){notice('最多置顶 4 个工具，请先取消一个');return true}
  remember('toolPins',pins.includes(id)?pins.filter(k=>k!==id):[...pins,id]);
  paintHub();$$('.toolPin',activeOverlay).find(b=>b.dataset.toolPin===id)?.focus({preventScroll:true});
  return true;
 }
 if(d.tool){if(panel==='context'||panel==='hub')closePanels();send('tool',d.tool);return true}
 if(d.dir!=null){send('openFolder','',+d.dir);return true}
 if(d.unpin!=null){send('unpinFolder','',+d.unpin);return true}
 if(d.city!=null){send('setCity','',+d.city);closePanels();return true}
 if(d.hold!=null){
  const dt=new Date();dt.setHours(20,0,0,0);if(+dt<=Date.now())dt.setDate(dt.getDate()+1);
  send('hold','',d.hold==='night'?Math.ceil((dt-Date.now())/60000):+d.hold);
  closePanels();notice(d.hold==='0'?'已取消暂留':'已暂留当前壁纸');return true;
 }
 if(d.plan){btn.setAttribute('aria-pressed',String(btn.getAttribute('aria-pressed')!=='true'));return true}
 if(d.move!=null||d.peek!=null){
  if(windowChoice)send(d.move!=null?'windowTool':'miniWindow',String(windowChoice.id),+(d.move??d.peek));return true
 }
 if(d.filter){
  btn.setAttribute('aria-pressed',String(btn.getAttribute('aria-pressed')!=='true'));
  filterChoices();return true;
 }
 switch(d.x){
 case 'hub':hub();break;
 case 'clearTool':clearTool();break;
 case 'folders':folderSetup();break;
 case 'dock':dockSettings();break;
 case 'restoreLayout':case 'revertLayout':{
  const key=positionKey(),val=d.x==='restoreLayout'?{}:lastLayout||{};
  lastLayout=d.x==='restoreLayout'?store[key]||store['pos-'+view]||{}:null;
  given(key,val);remember(key,val);dockSettings();break;
 }
 case 'saveDock':{
  Object.assign(optionsHere,{size:+$('#dockSize').value,zoom:+$('#dockZoom').value,lock:$('#lockWidgets').checked});
  remember(deskKey(),optionsHere);applyDock();
  const mode=$('#layoutRole').value;
  if(mode!==(tools.screens?.find(x=>x.device===deviceId)?.mode||''))send('tool','role',mode);
  closePanels();notice('本屏设置已保存');break;
 }
 case 'schedule':scheduleSetup();break;
 case 'saveSchedule':{
  const phases=$$('[data-phase]').map(e=>+e.value);
  if(phases.some((h,i)=>i&&h<=phases[i-1])){notice('开始时间需从早到晚依次排列');return true}
  const playlists=$$('.phase').map(row=>$$('[data-plan][aria-pressed=true]',row).map(e=>+e.dataset.plan));
  send('wallPlan','',{phases,playlists});closePanels();break;
 }
 case 'player':playerSetup();break;
 case 'saveAudio':remember('lyricSize',$('#lineSize').value);applySongSize();send('tool','cloud',$('#sourceMode').value);closePanels();break;
 case 'hotkey':hotkeyPanel();break;
 case 'saveKey':send('tool','key',$('#changeKey').value);break;
 case 'city':citySetup();break;
 case 'findCity':{
  const value=$('#cityQuery').value.trim();if(value.length<2){notice('至少输入两个字');break}
  $('#cityRows').textContent='正在搜索…';send('cityFind',value);break;
 }
 case 'saveTrips':
  remember('commute',{start:+$('#morningTrip').value,end:+$('#eveningTrip').value,prob:+$('#rainChance').value});
  closePanels();renderWeather();notice('已保存通勤时间');break;
 case 'deadline':deadlineSetup();break;
 case 'saveDeadline':case 'noDeadline':{
  const val={name:$('#eventName').value.trim(),day:$('#eventDate').value,time:$('#eventTime').value};
  if(d.x==='saveDeadline'&&(!val.name||!val.day)){notice('请填写名称和日期');break}
  remember('countdown',d.x==='noDeadline'?{}:val);taskHead();closePanels();break;
 }
 default:return false;
 }
 return true;
}
function extraMessage(type,data){
 if(type==='tools'){
  tools=data||{};renderDocks();drawAudio();
  if(panel==='hub')paintHub();
  if(panel==='folders')folderSetup();
  if(panel==='hotkeys')hotkeyPanel();
 }
 if(type==='cities'&&panel==='city'&&$('#cityQuery').value.trim()===data.q){
  $('#cityRows').innerHTML=data.failed?'搜索失败，请检查网络':data.labels.map((label,i)=>`<button data-city="${i}">${esc(label)}　·　选用</button>`).join('')||'没有找到城市';
 }
 if(type==='moved'){closePanels();notice('已移动窗口 · 右键桌面可撤回')}
}
let scrollAt=0;
display.addEventListener('wheel',e=>{
 if(!e.target.closest('.artBtn,.minihead .cover')||artwork?.engine!=='netease')return;
 e.preventDefault();
 if(Date.now()-scrollAt>75){scrollAt=Date.now();send('volume','',-Math.sign(e.deltaY))}
},{passive:false});
const dropTip=document.createElement('div');dropTip.className='dropZone';dropTip.textContent='松开加入文件暂存区';screenEl.append(dropTip);
let dropJob;
document.addEventListener('dragover',e=>{
 e.preventDefault();
 if(!e.dataTransfer.types.includes('Files'))return;
 dropTip.classList.add('show');e.dataTransfer.dropEffect=e.target.closest('.dropZone,.dock')?'copy':'none';
 clearTimeout(dropJob);dropJob=setTimeout(()=>dropTip.classList.remove('show'),300);
});
document.addEventListener('drop',e=>{
 e.preventDefault();dropTip.classList.remove('show');
 if(!e.target.closest('.dropZone,.dock'))return;
 try{api.postMessageWithAdditionalObjects({op:'drop'},Array.from(e.dataTransfer.files).slice(0,80))}
 catch{send('tool','shelf');notice('请将文件拖入暂存区')}
});
