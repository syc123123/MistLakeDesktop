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
 return !q?list:list.filter(k=>normalize(k+' '+nice(k)+' '+(aliases[k]||'')+' '+(phonetic[k]||'')).includes(q));
}
function launchResults(){
 const all=matches(),area=$('.launchResults');
 $$('.tabs button').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.category===launcherFilter)));
 $('.launchSearch button').hidden=!searchValue;
 area.innerHTML=all.length?all.map(k=>appbutton(k,false)).join(''):`<div class="noResults">${g('search',34)}<span>没有找到符合条件的应用</span><button data-action="clearall">查看全部</button></div>`;
 if(searchValue.trim()){
  const hits=localFiles.map((f,i)=>matchesText(f.name,searchValue)?`<button class="appbtn" data-file="${i}" title="${esc(f.name)}">${g('folder',39)}<span>${esc(f.name)}</span></button>`:'').filter(Boolean);
  if(hits.length){if(!all.length)area.innerHTML='';area.insertAdjacentHTML('beforeend',hits.join(''))}
 }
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
 popup(where,'timer','timerPanel',`<h3>专注计时</h3><p class="focusLinked">${esc(taskForTimer()?.name||"")}</p><span class="clockRead timerDigits">${duration(remaining)}</span><div class="positionButtons">${[15,25,45].map(n=>`<button class="${n===focusLength?'active':''}" data-length="${n}">${n} 分钟</button>`).join('')}</div><div class="timerWarning" hidden></div><div class="timerExtra"><button data-x="extend">＋ 5 分钟</button>${taskForTimer()?'<button data-x="doneFocus">完成待办</button>':""}</div><div class="choices"><button class="secondary" data-action="timerreset">${g('undo',19)}重置</button><button class="primary" data-action="timerplay">${g(focusEnd?'pause':'play',17)}${focusEnd?'暂停':remaining>0&&remaining<focusLength*60?'继续':'开始'}</button></div>`);
}
function toggleZen(){
 zen=!zen;main.classList.toggle('zen',zen);
 $('.miniFocus').classList.toggle('active',zen);$('.miniFocus').setAttribute('aria-pressed',String(zen));
 expanded=false;chooseTrack=false;drawAudio();
}
function resetWidgets(){
 $$('.movable').forEach(el=>{el.removeAttribute('style');el.classList.remove('drag')});
}
