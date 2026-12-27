const root=$('#stage'),main=$('#main'),side=$('#side'),display=$('#displays');
let view='main',scale=1,before=false,noticeTimer=0,zen=false,tab='开发',startDock=[],pinned=startDock.slice();
let panel='',host=null,launcherFilter='全部',searchValue='',lastApp='',focusReturn=null;
let sidePins=[];
let expanded=false,chooseTrack=false;
let focusLength=25,remaining=1500,focusEnd=0;
let today=new Date(),chosen=new Date(),shownMonth=new Date(today.getFullYear(),today.getMonth(),1);
const pad=n=>String(n).padStart(2,'0'),timeStr=dt=>pad(dt.getHours())+':'+pad(dt.getMinutes()),duration=sec=>pad(Math.floor(sec/60))+':'+pad(Math.floor(sec%60));
const dayKey=dt=>dt.getFullYear()+'-'+pad(dt.getMonth()+1)+'-'+pad(dt.getDate());
let toDos=Object.create(null);
const weekdays='日一二三四五六';
const isToday=d=>dayKey(d)===dayKey(today);
function notice(t,life=2100){
 const el=$('#note');el.textContent=t;el.classList.add('up');clearTimeout(noticeTimer);noticeTimer=setTimeout(()=>el.classList.remove('up'),life)
}
function makeShelf(){
 $('#shelfTabs').innerHTML=Object.keys(shelves).map(k=>`<button data-shelf="${k}" aria-pressed="${k===tab}">${k}</button>`).join('');
 $('#shelfgrid').innerHTML=shelves[tab].filter(k=>realApps.includes(k)).map(k=>appbutton(k)).join('');
}
function dockIcon(k,side=false){
 if(!k)return '<i class="dockline" aria-hidden="true"></i>';
 const special={'启动台':'launch','桌面文件':'stack'};
 const data=special[k]?'data-action="'+special[k]+'"':'data-app="'+esc(k)+'"';
 const label=k==='启动台'?'启动台':k==='桌面文件'?'桌面文件':nice(k);
 const running=activeApps.has(k);
 return `<button aria-label="${esc(k)}" class="dockitem${running?' running':''}" ${data} ${(side?sidePins:pinned).includes(k)?'data-pin="'+esc(k)+'"':''}><span class="tip">${esc(label)}</span>${imageIcon(k)}</button>`;
}
function renderDocks(){
 $('#dock').innerHTML=['启动台','文件资源管理器',null,...pinned,null,'桌面文件','回收站'].map(k=>dockIcon(k)).join('');
 $('#sideDock').innerHTML=['启动台',null,...sidePins].map(k=>dockIcon(k,true)).join('');renderFolders();
}
function drawTime(){
 const dt=new Date(),t=timeStr(dt),dayChanged=dayKey(today)!==dayKey(dt);
 if(dayChanged){
  if(isToday(chosen)){chosen=dt;shownMonth=new Date(dt.getFullYear(),dt.getMonth(),1)}
  today=dt;drawCalendar();drawTasks();
 }
 const mainClock=$('.time'),sideClock=$('#sideClock');
 if(dayChanged||mainClock.dataset.time!==t||sideClock.dateTime!==t){
  const digits=t.replace(':','<span class="colon">:</span>');
  mainClock.dataset.time=t;
  mainClock.innerHTML=digits;
  sideClock.innerHTML=digits;
  sideClock.dateTime=t;
  sideClock.setAttribute('aria-label','当前时间 '+t);
  $('.todayLong').innerHTML=`<span>${dt.getMonth()+1}月${dt.getDate()}日</span><span>星期${weekdays[dt.getDay()]}</span>`;
  $('#sideDay').textContent=pad(dt.getDate());
  $('#sideWeek').textContent='星期'+weekdays[dt.getDay()];
  $('#sideMonth').textContent=dt.getFullYear()+' 年 '+(dt.getMonth()+1)+' 月';
  taskHead();$$('.winclock').forEach(el=>el.textContent=t)
 }
}
function drawTimer(){
 const ratio=remaining/(focusLength*60);
 $('#session').innerHTML=`<span><b class="timerDigits">${duration(remaining)}</b><small>${focusEnd?'专注中':remaining===focusLength*60?'专注计时':remaining?'已暂停':'已完成'}</small></span><i class="ring"><svg viewBox="0 0 72 72" fill="none"><circle cx="36" cy="36" r="32" stroke="#fff3" stroke-width="4"/><circle data-ring cx="36" cy="36" r="32" stroke="currentColor" stroke-width="4" stroke-linecap="round" pathLength="100" stroke-dasharray="${100*ratio} 100"/></svg>${g(focusEnd?'pause':'play',26)}</i>`;
}
function updateFocus(){
 if(!focusEnd)return;
 const n=Math.max(0,Math.ceil((focusEnd-Date.now())/1000));
 if(n===remaining)return;
 remaining=n;
 $$('.timerDigits').forEach(el=>el.textContent=duration(remaining));
 $$('[data-ring]').forEach(el=>el.setAttribute('stroke-dasharray',100*remaining/(focusLength*60)+' 100'));
 if(n===0){
  focusEnd=0;drawTimer();notice('这一段专注已结束，休息一下吧');if(isPrimary){send('finish');saveTimer()}
  if(panel==='timer')timerPanel(host);
 }
}
const monthNames=['一','二','三','四','五','六','七','八','九','十','十一','十二'];
function drawCalendar(){
 const y=shownMonth.getFullYear(),m=shownMonth.getMonth(),first=(shownMonth.getDay()+6)%7;
 const days=Array.from({length:42},(_,i)=>{
  const dt=new Date(y,m,1-first+i),key=dayKey(dt),active=key===dayKey(chosen);
  const cls=[dt.getMonth()!==m?'faint':'',active?'selected':'',isToday(dt)?'current':'',i%7>=5?'weekend':'',toDos[key]?.some(t=>!t.done)?'hastasks':''].join(' ');
  return `<button data-day="${key}" aria-label="${key}" aria-pressed="${active}" class="${cls}">${dt.getDate()}</button>`;
 }).join('');
 const html=`<div class="monthHead"><button data-action="today" title="回到今天">${monthNames[m]}月<span>${y}</span></button><div><button data-action="prevmonth" aria-label="上个月">${g('prev',20)}</button><button data-action="nextmonth" aria-label="下个月">${g('next',20)}</button></div></div><div class="week">${[...'一二三四五六日'].map(d=>'<span>'+d+'</span>').join('')}</div><div class="monthGrid">${days}</div>`;
 $$('.calendar').forEach(e=>e.innerHTML=html);
 if(typeof refreshAgenda==='function')refreshAgenda();
}
function drawTasks(){
 const tasks=toDos[dayKey(chosen)]||[],done=tasks.filter(t=>t.done).length;
 const name=isToday(chosen)?'今日待办':(chosen.getMonth()+1)+'月'+chosen.getDate()+'日';
 const list=tasks.map((t,i)=>`<div class="taskRow"><button class="task ${t.done?'done':''}" data-task="${i}" aria-pressed="${t.done}"><span class="dot">${t.done?g('check',16):''}</span><span>${t.alarm?timeStr(new Date(t.alarm))+'　':''}${esc(t.name)}</span></button><button class="editOne" data-edit="${i}" title="编辑、改期或专注">•••</button><button data-remove="${i}" aria-label="移除待办">${g('close',18)}</button></div>`).join('');
 $('#tasks').innerHTML=`<div class="todoHead"><button title="回到今天" data-action="today">${name}<span class="count">${done} / ${tasks.length}</span></button><button class="addtask" data-action="addtask" aria-label="添加待办">${g('plus',24)}</button></div><div class="todoList">${list||'<div class="emptyTasks"><span>这天还没有安排</span><button data-action="addtask">添加待办</button></div>'}</div><div class="todoFooter"><span>${tasks.length?(done===tasks.length?'全部完成':'还剩 '+(tasks.length-done)+' 项'):'暂无待办'}</span><span class="taskProgress"><i style="--done:${tasks.length?100*done/tasks.length:0}%"></i></span></div>`;
 taskHead();
}
function selectDay(date){
 chosen=date;shownMonth=new Date(date.getFullYear(),date.getMonth(),1);
 drawCalendar();drawTasks();
}
