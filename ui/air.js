// Compact desktop, ambient colors and per-monitor workload.
const groupShelf=$('#shelf'),groupGrid=$('#shelfgrid');
let shelfTimer=0,weekOverride=null,weekStamp='',weekPending=0,resting=false,mediaWanted=null;
const airEnabled=()=>!!config&&config.air!==false;
function settingTip(key,plain){
 const tips={air:'悬停展开应用，点副屏周历展开月历和待办',ambient:'让玻璃、按钮、时钟阴影和歌词高亮随壁纸配色',byTime:'自动轮换时，按早晨、白天、傍晚和夜间选择当前分组内的壁纸',saver:'全屏遮挡时按屏减少刷新，锁屏时暂停动画'};
 return tips[key]||plain;
}
function toneCaption(){
 const name=config.ambient!==false&&config.tones?.[config.current]?.[0];
 return (name?'<i class="toneChip"></i>'+esc(name):'双屏壁纸')+' · '+timerLabel();
}
function paintScene(id){
 const palette=config?.tones?.[id];
 const tone=config?.ambient!==false&&palette?palette:null;
 screenEl.classList.toggle('toned',!!tone);
 screenEl.dataset.tone=tone?tone[0]:'';
 screenEl.style.setProperty('--warm',tone?tone[1]:'#ffd2a4');
 screenEl.style.setProperty('--glint',tone?tone[2]:'#acc8e1');
 screenEl.style.setProperty('--deep',tone?tone[3]:'#0a1b30');
}
function positionShelf(){
 if(view!=='main')return;
 const saved=store[positionKey()]||store['pos-main']||{},p=saved.shelf;
 // Optically align just the original group with the clock. Do not change saved coordinates.
 const tidy=!saved.clock&&!p;
 groupShelf.classList.toggle('snapShelf',airEnabled()&&tidy&&!groupShelf.classList.contains('drag'));
}
function shelfOpen(yes){
 clearTimeout(shelfTimer);
 if(view!=='main')return;
 const auto=airEnabled();
 const open=auto&&yes&&!zen&&!main.classList.contains('noshelf');
 if(open){
  const y=groupShelf.offsetTop;
  const lift=Math.max(0,y+266+135-main.offsetHeight);
  groupShelf.style.setProperty('--lift',lift+'px');
 }
 groupShelf.classList.toggle('unfolded',open);
 groupGrid.inert=auto&&!open;
 for(const b of $$('#shelfTabs button')){
  b.setAttribute('aria-controls','shelfgrid');
  b.setAttribute('aria-expanded',String((open||!auto)&&b.getAttribute('aria-pressed')==='true'));
 }
}
function laterShelf(yes,ms){
 clearTimeout(shelfTimer);
 if(view!=='main'||!airEnabled())return;
 shelfTimer=setTimeout(()=>{
  if(drag?.started||yes&&panel)return;
  if(!yes&&groupShelf.contains(document.activeElement)&&document.activeElement.matches(':focus-visible'))return;
  shelfOpen(yes);
 },ms);
}
groupShelf.addEventListener('pointerenter',e=>{if(e.pointerType!=='touch')laterShelf(true,125)});
groupShelf.addEventListener('pointerleave',e=>{if(e.pointerType!=='touch')laterShelf(false,305)});
groupShelf.addEventListener('focusin',()=>{if(airEnabled())shelfOpen(true)});
groupShelf.addEventListener('focusout',e=>{if(!groupShelf.contains(e.relatedTarget)&&!groupShelf.matches(':hover'))laterShelf(false,160)});
document.addEventListener('pointerdown',e=>{
 if(airEnabled()&&!groupShelf.contains(e.target)&&view==='main')shelfOpen(false);
},true);
function refreshAgenda(){
 if(view!=='side'||!config)return;
 const key=dayKey(today);
 const pending=(toDos[key]||[]).filter(x=>!x.done).length;
 if(key!==weekStamp){
  weekOverride=null;weekStamp=key;
 }else if(pending>weekPending&&weekOverride!==true){
  weekOverride=null;
 }else if(weekPending>0&&!pending&&weekOverride===null&&!side.classList.contains('weekOnly')){
  // Keep the list under the pointer so the last check can be undone.
  weekOverride=true;
 }
 weekPending=pending;
 const expandedAgenda=!airEnabled()||(weekOverride===null?pending>0:weekOverride);
 side.classList.toggle('weekOnly',!expandedAgenda);
 const row=$('#weekDays');
 const buttons=Array.from({length:7},(_,i)=>{
  const date=new Date(today.getFullYear(),today.getMonth(),today.getDate()-(today.getDay()+6)%7+i,12);
  const k=dayKey(date),limit=(toDos[k]||[]).filter(x=>!x.done).length;
  const label=(date.getMonth()+1)+'月'+date.getDate()+'日'+(limit?'，'+limit+' 项待办':'')+'，展开月历';
  return `<button data-weekday="${k}" class="${isToday(date)?'today ':''}${limit?'planned':''}" ${isToday(date)?'aria-current="date"':''} aria-label="${label}" title="${label}"><small>${'一二三四五六日'[i]}</small><b>${date.getDate()}</b></button>`;
 }).join('');
 if(row.dataset.snapshot!==buttons){row.innerHTML=buttons;row.dataset.snapshot=buttons}
 const label=$('.brief [data-action=weekshow] b');
 label.textContent=pending?'今日待办 · '+pending:'今日待办';
 taskHead();const tools=$('#month .monthHead>div');
 if(tools&&!$('[data-action=weekfold]',tools)){
  tools.insertAdjacentHTML('beforeend',`<button data-action="weekfold" title="收起为周历" aria-label="收起为周历">${g('up',19)}</button>`);
 }
}
function showAgenda(key){
 weekOverride=true;
 selectDay(key?new Date(key+'T12:00:00'):new Date());
 refreshAgenda();
}
function foldAgenda(){
 weekOverride=false;
 selectDay(new Date());
 refreshAgenda();
}
function scenerySettings(){
 const prev=screenEl.classList.contains('air');
 const next=airEnabled();
 screenEl.classList.toggle('air',next);fitDock();
 screenEl.classList.toggle('still',config.transitions===false);
 if(view==='main'){
  positionShelf();
  if(prev!==next||!groupShelf.classList.contains('unfolded'))shelfOpen(false);
 }else{
  if(prev!==next)weekOverride=null;
  refreshAgenda();
 }
 paintScene(appliedWall||config.current);
}
function requestLine(){
 const wants=screenOn&&!resting&&artwork?.engine==='netease'&&(view==='side'||expanded);
 if(wants===mediaWanted)return;
 mediaWanted=wants;
 send('lineview','',!!wants);
}
function setRest(value){
 resting=!!value;
 document.body.classList.toggle('resting',resting);
 requestLine();
 if(!resting&&screenOn){if(config)changeWall(config.current);drawTime();updateFocus();updateTrack();renderWeather()}
}
function ambientReport(){
 const w=$('#sideWeekBar'),s=$('#shelf');
 return {compact:airEnabled(),tone:screenEl.dataset.tone,accent:screenEl.style.getPropertyValue('--warm'),resting,
  album:!!artwork?.cover,timeline:artwork?.total>0,canSeek:!!artwork?.canSeek,
  weekOnly:view==='side'&&side.classList.contains('weekOnly'),days:$$('#weekDays button').length,
  wantsLine:!!mediaWanted,shelfOpen:s.classList.contains('unfolded'),shelfHeight:view==='main'?s.offsetHeight:0,
  weekHeight:view==='side'?w.offsetHeight:0,dockWidth:$('.dock',screenEl).offsetWidth};
}
