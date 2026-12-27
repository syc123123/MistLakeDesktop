// Date-specific edits are independent of the live clock and of calendar navigation.
let taskDraft=null,removed=null,undoTimer=0,focusTask='';
const uuid=()=>crypto.randomUUID?.()||String(Date.now())+Math.random().toString(36).slice(2);
function pendingPast(){
 const todayKey=dayKey(today);
 return Object.keys(toDos).filter(day=>day<todayKey&&Array.isArray(toDos[day])).sort().reverse()
  .flatMap(day=>toDos[day].map((t,i)=>({day,i,t}))).filter(item=>!item.t.done);
}
function taskHead(){
 const past=pendingPast().length;
 for(const at of [$('.todoHead'),$('.brief')]){
  if(!at)continue;
  $('[data-x=backlog]',at)?.remove();
  if(past)at.firstElementChild.after(buttonX('backlog','未完 '+past,'past'));
 }
 const current=store.countdown;let el=$('.sideDate .deadline');
 if(!current?.day||!current.name){el?.remove();return}
 if(!el){el=buttonX('deadline','','deadline');$('.sideDate>div').append(el)}
 const date=new Date(current.day+'T00:00:00'),diff=Math.round((date-new Date(dayKey(today)+'T00:00:00'))/86400000);
 const hours=Math.ceil((new Date(current.day+'T'+(current.time||'23:59'))-Date.now())/3600000);
 const status=hours<0?'已过期':current.time&&hours<=24?'还剩 '+hours+' 小时':diff===0?'今天':diff+' 天';
 el.textContent=current.name+' · '+status;el.title=el.textContent;
}
function buttonX(name,text,cls=''){
 const btn=document.createElement('button');btn.dataset.x=name;btn.textContent=text;btn.className=cls;return btn;
}
function backlog(){
 const past=pendingPast();
 const rows=past.map(({day,i,t})=>`<div class="backRow"><span><small>${day}</small>${esc(t.name)}</span><button data-resume="${day}" data-index="${i}">移到今天</button><button data-revise="${day}" data-index="${i}">改期</button><button data-finishday="${day}" data-index="${i}">完成</button></div>`).join('');
 popup(screenEl,'backlog','sheet',`<h3>以往未完 · ${past.length}</h3><p>保留原日期，直到你决定如何安排。</p>${rows||'<p>已整理完毕</p>'}`);
}
function addTask(index=-1,key=dayKey(chosen)){
 const task=toDos[key]?.[index],alarm=task?.alarm?new Date(task.alarm):null;
 taskDraft={key,index,task,day:key};
 const box=popup(screenEl,'task','taskEditor sheet',`<h3>${task?'编辑待办':'新待办'} · ${key}</h3>
 <input id="taskName" maxlength="140" aria-label="新待办内容" autocomplete="off" placeholder="写下要做的事" value="${esc(task?.name||'')}">
 <div class="taskMeta"><span id="chars"></span><span>提醒保存在本机</span></div>
 <div class="dates"><label>日期<input aria-label="日期" id="taskDate" type="date" value="${key}"></label><label>提醒时间<input aria-label="提醒时间" id="taskAt" type="time" value="${alarm?timeStr(alarm):''}"></label><button data-x="today">今天</button></div>
 <div class="choices">${task?'<button class="secondary" data-x="taskFocus">开始专注</button>':''}<button class="secondary" data-action="close">取消</button><button class="primary" data-action="newtask">${task?'保存':'添加'}</button></div>`);
 const input=$('#taskName',box);
 const hint=()=>{$('#chars').textContent=input.value.length+' / 140';$('.taskEditor h3').textContent=(task?'编辑待办':'新待办')+' · '+($('#taskDate').value||key)};
 input.addEventListener('input',hint);$('#taskDate').onchange=hint;hint();input.focus();
}
function locateTask(draft){
 const list=toDos[draft.key]||[],task=draft.task;
 if(!task)return -1;
 if(task.id)return list.findIndex(t=>t.id===task.id);
 return list[draft.index]?.name===task.name?draft.index:-1;
}
function saveTask(forTimer=false){
 const draft=taskDraft;if(!draft||!$('#taskName'))return;
 let name=$('#taskName').value.trim(),date=$('#taskDate').value,at=$('#taskAt').value;
 if(!name||!date){notice('请填写待办和日期');return}
 if(JSON.stringify(toDos).length>208000&&!draft.task){notice('请先整理历史待办');return}
 const alarm=at?new Date(date+'T'+at).getTime():0;
 if(alarm&&alarm<=Date.now()){notice('提醒时间已过，请调整时间或清空提醒');return}
 const i=locateTask(draft);
 if(draft.task&&i<0){notice('这项待办已改变，请重新选择');closePanels();return}
 const row={...(i>=0?toDos[draft.key][i]:{done:false}),name,alarm};
 row.id||=uuid();
 if(i>=0&&date===draft.key)toDos[date][i]=row;
 else{
  if(i>=0)toDos[draft.key].splice(i,1);
  (toDos[date]??=[]).push(row);
 }
 taskDraft=null;closePanels();saveTasks();showAgenda(date);
 if(forTimer)return row;
 $('.todoList').scrollTop=$('.todoList').scrollHeight;
 notice('已保存到 '+date+(at?' · '+at:''));
}
function removeOne(index){
 const day=dayKey(chosen),t=toDos[day].splice(index,1)[0];
 removed={day,t,index};clearTimeout(undoTimer);
 $('#undoToast')?.remove();
 const el=buttonX('undoTask','已移除待办　撤销');el.id='undoToast';screenEl.append(el);
 undoTimer=setTimeout(()=>{el.remove();removed=null},5000);
}
function startLinked(){
 const d=taskDraft,i=locateTask(d);if(i<0)return;
 let t=toDos[d.key][i];
 if((focusEnd||remaining!==focusLength*60)&&remaining&&focusTask!==t.id){
  $('#taskName').focus();
  const b=$('[data-x=taskFocus]');if(!b.dataset.confirm){b.dataset.confirm=1;b.textContent='替换本轮？';return}
 }
 t=saveTask(true);if(!t)return;
 focusTask=t.id;remaining=60*focusLength;focusEnd=Date.now()+remaining*1000;
 saveTimer();drawTimer();drawAudio();closePanels();notice('开始专注 · '+t.name);
}
function taskForTimer(){
 if(!focusTask)return null;
 return Object.values(toDos).flat().find(t=>t.id===focusTask);
}
function changeDuration(minutes){
 if(minutes===focusLength)return;
 if(remaining>0&&(focusEnd||remaining!==60*focusLength)){
  const b=$('.timerPanel .timerWarning');b.hidden=false;
  b.innerHTML=`切换将结束本轮计时 <button class="secondary" data-confirm-length="${minutes}">改为 ${minutes} 分钟</button>`;return;
 }
 resetDuration(minutes);
}
function resetDuration(minutes){
 focusEnd=0;focusLength=minutes;remaining=60*minutes;focusTask='';timerPanel(screenEl);drawTimer();drawAudio();saveTimer();
}
function extendTimer(){
 if(focusEnd)updateFocus();
 remaining+=300;
 if(focusEnd)focusEnd+=300000;
 drawTimer();drawAudio();saveTimer();timerPanel(screenEl);
}
function fileStack(refresh=false){
 const old=refresh?$('.deskStack'):null,area=old&&$('.filesIn',old);
 const y=area?.scrollTop||0,find=old&&$('.fileQuery',old),search=find?.value||'';
 const found=area&&$$('.localRow:not([hidden])',area).find(b=>b.offsetTop+b.offsetHeight>y);
 const focus=document.activeElement,oldTitle=focus?.title,idx=found?.dataset.name,offset=(found?.offsetTop||0)-y;
 const items=localFiles.map((x,i)=>{
  const ext=x.kind==='folder'?'目录':x.kind?.slice(1,6).toUpperCase()||'文件';
  return `<div class="localRow" data-name="${esc(x.name)}"><button data-file="${i}" title="${esc(x.name)}"><small>${esc(ext)}</small><span>${esc(x.name)}</span></button>${x.kind==='folder'?'':`<button data-bin="${i}" title="加入暂存区">＋</button>`}<button data-locate="${i}" title="在资源管理器中显示">${g('folder',20)}</button></div>`
 }).join('');
 const box=popup(screenEl,'files','filepop deskStack',`<h3>桌面文件　<small>${localFiles.length} 项</small></h3><input class="fileQuery" aria-label="搜索桌面文件" placeholder="文件名或拼音　·　空格预览" value="${esc(search)}"><div class="filesIn">${items||'<p>这里还没有文件</p>'}</div><div class="filebar"><button data-folder="desk">打开目录</button><button data-tool="shelf">文件暂存</button><button data-tool="pin">固定目录</button></div>`,false);
 const anchor=$('#dock [data-action="stack"]').getBoundingClientRect();
 const x=(anchor.left+anchor.width*.5-main.getBoundingClientRect().left)/scale;
 box.style.right=view==='side'?'50px':Math.max(28,main.offsetWidth-x-box.offsetWidth*.5)+'px';
 const scroll=$('.filesIn',box),field=$('.fileQuery',box),rows=$$('.localRow',box);
 field.oninput=()=>{for(const item of rows)item.hidden=!matchesText(item.dataset.name,field.value);scroll.scrollTop=0};
 field.oninput();
 const row=rows.find(b=>b.dataset.name===idx);
 scroll.scrollTop=row?row.offsetTop-offset:y;
 if(find&&focus===find){field.focus({preventScroll:true});field.setSelectionRange(field.value.length,field.value.length)}
 else if(oldTitle)rows.find(b=>b.dataset.name===oldTitle)?.querySelector('[data-file]')?.focus({preventScroll:true});
 field.onkeydown=e=>{
  if(['ArrowDown','Enter'].includes(e.key)){
   const top=$('.localRow:not([hidden]) [data-file]',box);if(!top)return;
   e.preventDefault();if(e.key==='Enter')top.click();else top.focus();
  }
 };
 box.addEventListener('keydown',e=>{
  const btn=e.target.closest('[data-file]');if(!btn)return;
  const choices=$$('.localRow:not([hidden]) [data-file]',box),j=choices.indexOf(btn);
  if(e.key===' '){e.preventDefault();send('filePreview',btn.title)}
  if(e.key==='ArrowUp'||e.key==='ArrowDown'){e.preventDefault();choices[clamp(j+(e.key==='ArrowUp'?-1:1),0,choices.length-1)]?.focus()}
 });
}
function productivityClick(d){
 if(d.bin!==undefined){send('shelve',localFiles[d.bin].name);return true}
 if(d.edit!==undefined){addTask(+d.edit);return true}
 if(d.revise){addTask(+d.index,d.revise);return true}
 if(d.resume||d.finishday){
  const day=d.resume||d.finishday,rows=toDos[day],t=rows?.[+d.index];if(!t)return true;
  if(d.resume){rows.splice(+d.index,1);t.alarm=0;(toDos[dayKey(today)]??=[]).push(t)}
  else t.done=true;
  saveTasks();drawCalendar();drawTasks();backlog();return true;
 }
 if(d.confirmLength){resetDuration(+d.confirmLength);return true}
 switch(d.x){
 case 'backlog':backlog();break;
 case 'today':$('#taskDate').value=dayKey(new Date());$('#taskDate').onchange();break;
 case 'taskFocus':startLinked();break;
 case 'extend':extendTimer();break;
 case 'doneFocus':{
  const linked=taskForTimer();if(linked){linked.done=true;saveTasks();drawTasks();drawCalendar()}
  focusTask='';focusEnd=0;remaining=60*focusLength;saveTimer();drawTimer();drawAudio();closePanels();break;
 }
 case 'undoTask':
  if(removed){
   const {day,index,t}=removed;(toDos[day]??=[]).splice(index,0,t);saveTasks();showAgenda(day);removed=null;$('#undoToast')?.remove()
  }break;
 default:return false;
 }
 return true;
}
