// A request stays local to this WebView. The host owns all native handles.
let windowChoice=null,windowRequest=0;
function releaseChoice(dismiss){
 const job=windowChoice;
 if(!job)return;
 clearTimeout(previewTimer);if(hoverRow){hoverRow=false;send("tool","previewOff")}
 windowChoice=null;
 clearTimeout(job.deadline);
 job.button.removeAttribute('aria-busy');
 job.button.removeAttribute('aria-expanded');
 if(dismiss)send('dismissWindows',String(job.id));
}
function askWindows(app,button){
 const fromDock=!!button.closest('.dock');
 const bounds=button.getBoundingClientRect(),screen=screenEl.getBoundingClientRect();
 const dock=$('.dock',screenEl).getBoundingClientRect();
 closePanels();
 const job={id:++windowRequest,app,button,fromDock,
  x:(bounds.left+bounds.width/2-screen.left)/scale,
  gap:(screen.bottom-dock.top)/scale};
 windowChoice=job;
 button.setAttribute('aria-busy','true');
 job.deadline=setTimeout(()=>{
  if(windowChoice===job){
   releaseChoice(true);
   notice('窗口暂时没有响应，请再试一次');
  }
 },6000);
 send('windows',app,job.id);
}
function activateChoice(slot){
 if(!windowChoice||panel!=='windows')return;
 const id=windowChoice.id;
 releaseChoice(false);
 closePanels();
 send('activateWindow',String(id),Number(slot));
}
function receiveWindows(data){
 const job=windowChoice;
 if(!job||panel==='windows'||job.id!==data?.request||job.app!==data.app)return;
 releaseChoice(false);
 if(!Array.isArray(data.rows)||data.rows.length<1)return;
 const groups=new Map();
 let count=0;
 for(const row of data.rows){
  if(!groups.has(row.group))groups.set(row.group,[]);
  groups.get(row.group).push(row);
  if(row.tab)count++;
 }
 const summary=groups.size+' 个窗口'+(count?' · '+count+' 个标签页':'');
 const head=`<div class="pickHead">${imageIcon(job.app)}<div><h3>${esc(nice(job.app))}</h3><small>${summary}</small></div></div>`;
 const search=data.rows.length<6?'':`<label class="pickSearch">${g('search',19)}<input placeholder="搜索窗口或标签页" aria-label="搜索窗口或标签页" maxlength="100" autocomplete="off" spellcheck="false"></label>`;
 const list=Array.from(groups.values()).map(rows=>{
  const first=rows[0],location=esc(first.screen)+(first.minimized?' · 已最小化':'');
  const heading=count?`<div class="pickCaption">${g('monitor',16)}窗口 ${esc(first.group)}<span>${location}</span></div>`:'';
  const items=rows.map(r=>{
   const title=esc(r.title),current=r.tab&&r.selected;
   const mark=current?g('check',17):r.tab?'<i></i>':g('monitor',20);
   const detail=count?(current?'当前页':r.tab?'':'窗口'):location;
   return `<button class="pickRow" data-window-slot="${esc(r.slot)}" data-local="${r.local??true}" data-location="${location}" title="${title}"${current?' aria-current="page"':''}><span class="pickMark">${mark}</span><b dir="auto">${title}</b>${detail?'<small>'+detail+'</small>':''}</button>`;
  }).join('');
  const helpers=first.local==null?'':`<div class="pickTools"><button data-peek="${first.slot}">悬浮预览</button>${!first.local?`<button data-move="${first.slot}">移到本屏（整个窗口）</button>`:''}</div>`;
  return `<section class="pickGroup">${heading}${helpers}${items}</section>`;
 }).join('');
 const actions=`<button class="openDesk pickNew" data-fresh="${esc(job.app)}">${g('plus',19)}再次启动<small>Shift + 单击</small></button>`;
 const box=popup(screenEl,'windows','filepop windowPicker',head+(data.rows.some(r=>r.local!=null)?'<button class="localFilter" data-filter="local" aria-pressed="false">仅看本屏</button>':'')+search+'<div class="filesIn pickScroll">'+list+'<p role="status" hidden>没有匹配的窗口或标签页</p></div>'+actions,false);
 windowChoice=job;
 job.button.setAttribute('aria-expanded','true');
 clearMag();
 const x=clamp((job.fromDock?job.x:screenEl.offsetWidth/2)-box.offsetWidth/2,22,screenEl.offsetWidth-box.offsetWidth-22);
 const bottom=job.fromDock?Math.max(120,job.gap+16):Math.max(74,(screenEl.offsetHeight-box.offsetHeight)/2);
 Object.assign(box.style,{left:x+'px',right:'auto',bottom:bottom+'px',maxHeight:(screenEl.offsetHeight-bottom-22)+'px',transformOrigin:(job.x-x)+'px bottom'});
 const field=$('.pickSearch input',box),scroll=$('.pickScroll',box);
 if(field){
  field.addEventListener('input',filterChoices);
  field.focus({preventScroll:true});
 }else $('.pickRow',box).focus({preventScroll:true});
 for(const row of $$('.pickRow[data-local]',scroll)){
  if(!data.rows.some(r=>r.local!=null))break;
  row.onpointerenter=()=>{
   clearTimeout(previewTimer);
   previewTimer=setTimeout(()=>{if(windowChoice===job&&row.isConnected&&row.matches(':hover')){hoverRow=true;send('windowTool',String(job.id),-1-Number(row.dataset.windowSlot))}},560);
  };
  row.onpointerleave=()=>{clearTimeout(previewTimer);if(hoverRow){hoverRow=false;send('tool','previewOff')}};
 }
 job.deadline=setTimeout(()=>{if(windowChoice===job)closePanels()},110000);
}
function filterChoices(){
 const scroll=$('.pickScroll');if(!scroll)return;
 const q=normalize($('.pickSearch input')?.value||''),only=$('.localFilter')?.getAttribute('aria-pressed')==='true';
 for(const row of $$('.pickRow',scroll))row.hidden=(only&&row.dataset.local!=='true')||!normalize(row.title+' '+row.dataset.location).includes(q);
 for(const group of $$('.pickGroup',scroll))group.hidden=!$('.pickRow:not([hidden])',group);
 $('p',scroll).hidden=!!$('.pickRow:not([hidden])',scroll);scroll.scrollTop=0;
}
function choiceKey(e,key){
 if(!windowChoice)return false;
 if(key==='escape'){
  e.preventDefault();
  const from=windowChoice.button;
  closePanels();
  if(from.isConnected)from.focus({preventScroll:true});
  return true;
 }
 if(panel!=='windows')return false;
 const field=$('.pickSearch input',activeOverlay);
 if(key==='enter'&&field&&document.activeElement===field){
  e.preventDefault();
  $('.pickRow:not([hidden])',activeOverlay)?.click();
  return true;
 }
 if(key!=='arrowdown'&&key!=='arrowup')return false;
 e.preventDefault();
 const rows=$$('.pickRow:not([hidden])',activeOverlay);
 if(!rows.length)return true;
 const i=rows.indexOf(document.activeElement);
 const index=key==='arrowdown'?(i+1)%rows.length:(i<1?rows.length-1:i-1);
 rows[index].focus({preventScroll:true});
 rows[index].scrollIntoView({block:'nearest'});
 return true;
}
document.addEventListener('pointerdown',()=>{
 if(windowChoice&&panel!=='windows')releaseChoice(true);
},true);
window.addEventListener('blur',()=>{if(windowChoice)closePanels()});
