let previousPanel='',activeOverlay=null;
function closePanels(keepIsland=false){
 releaseChoice(true);
 $$('.scrim').forEach(e=>e.remove());panel='';host=null;activeOverlay=null;
 if(expanded&&!keepIsland){expanded=false;chooseTrack=false;drawAudio()}
}
const closeButton=()=>`<button class="popclose" aria-label="关闭面板" data-action="close">${g('close',22)}</button>`;
function popup(onScreen,key,cls,html,center=true,noClose=false){
 closePanels();host=onScreen;panel=key;
 const layer=document.createElement('div');layer.className='scrim'+(center?' centered':'');layer.setAttribute('role','dialog');layer.setAttribute('aria-label',({calendar:'日历',weather:'天气',settings:'控制中心',files:'桌面文件',windows:'窗口与标签页',timer:'专注计时器',task:'添加待办',music:'音乐应用',library:'壁纸与轮换',context:'桌面菜单'})[key]||'雾湖桌面');
 layer.innerHTML=`<div class="pop glass ${cls}">${noClose?'':closeButton()}${html}</div>`;
 onScreen.append(layer);activeOverlay=layer;
 return $('.pop',layer);
}
function launch(onScreen,keep=false){
 closePanels();host=onScreen;panel='launch';if(!keep){launcherFilter='全部';searchValue=''}
 const layer=document.createElement('section');layer.className='scrim launcher';layer.setAttribute('role','dialog');layer.setAttribute('aria-label','启动台');
 layer.innerHTML=`${closeButton()}<div class="launchSheet"><label class="launchSearch">${g('search',24)}<input type="text" maxlength="80" autocomplete="off" spellcheck="false" aria-label="搜索 ${realApps.length} 个应用" placeholder="搜索 ${realApps.length} 个应用" value="${esc(searchValue)}"><button data-action="clear" aria-label="清空搜索" hidden>${g('close',18)}</button></label><div class="tabs" role="group" aria-label="应用类别">${['全部',...Object.keys(categories)].map(k=>`<button data-category="${k}">${k}</button>`).join('')}</div><div class="launchResults"></div></div>`;
 onScreen.append(layer);activeOverlay=layer;launchResults();$('.launchSearch input').focus({preventScroll:true});
}
const normalize=s=>s.toLowerCase().replace(/[\s._-]+/g,'');
function matches(){
 const q=normalize(searchValue);
 const list=launcherFilter==='全部'?realApps:categories[launcherFilter];
 return !q?list:list.filter(k=>normalize(k+' '+nice(k)+' '+(aliases[k]||'')).includes(q));
}
function launchResults(){
 const all=matches(),area=$('.launchResults');
 $$('.tabs button').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.category===launcherFilter)));
 $('.launchSearch button').hidden=!searchValue;
 area.innerHTML=all.length?all.map(k=>appbutton(k,false)).join(''):`<div class="noResults">${g('search',34)}<span>没有找到符合条件的应用</span><button data-action="clearall">查看全部</button></div>`;
 area.scrollTop=0;
}
function anchorClock(box){
 const r=$('#clock').getBoundingClientRect(),b=main.getBoundingClientRect();
 const x=(r.left-b.left)/scale+6,y=(r.bottom-b.top)/scale+10;
 box.style.left=Math.max(16,Math.min(1904-box.offsetWidth,x))+'px';
 box.style.top=Math.max(17,Math.min(1063-box.offsetHeight,y))+'px';
}
function datePanel(){
 const cal=popup(main,'calendar','calendar calpop','',false,true);
 drawCalendar();anchorClock(cal);
}
function timerPanel(where){
 popup(where,'timer','timerPanel',`<h3>专注计时</h3><span class="clockRead timerDigits">${duration(remaining)}</span><div class="positionButtons">${[15,25,45].map(n=>`<button class="${n===focusLength?'active':''}" data-length="${n}">${n} 分钟</button>`).join('')}</div><div class="choices"><button class="secondary" data-action="timerreset">${g('undo',19)}重置</button><button class="primary" data-action="timerplay">${g(focusEnd?'pause':'play',17)}${focusEnd?'暂停':remaining>0&&remaining<focusLength*60?'继续':'开始'}</button></div>`);
}
function addTask(){
 const box=popup(side,'task','taskEditor',`<h3>${chosen.getMonth()+1}月${chosen.getDate()}日 · 新待办</h3><input maxlength="32" type="text" aria-label="新待办内容" autocomplete="off" placeholder="写下要做的事"><p>保存在本机 · ${chosen.getFullYear()} 年</p><div class="choices"><button class="secondary" data-action="close">取消</button><button class="primary" data-action="newtask">添加</button></div>`);
 $('input',box).focus();
}
function saveTask(){
 const el=$('.taskEditor input'),name=el.value.trim();
 if(!name){el.focus();notice('请先输入待办内容');return}
 if(JSON.stringify(toDos).length>200000){notice('待办数量已到上限，请先整理。');return}
 const key=dayKey(chosen);(toDos[key]??=[]).push({name,done:false});closePanels();drawTasks();drawCalendar();saveTasks();
 $('.todoList').scrollTop=$('.todoList').scrollHeight;
}
function toggleZen(){
 zen=!zen;main.classList.toggle('zen',zen);
 $('.miniFocus').classList.toggle('active',zen);$('.miniFocus').setAttribute('aria-pressed',String(zen));
 expanded=false;chooseTrack=false;drawAudio();
}
function resetWidgets(){
 $$('.movable').forEach(el=>{el.removeAttribute('style');el.classList.remove('drag')});
}
