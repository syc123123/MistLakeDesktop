// A request stays local to this WebView. The host owns all native handles.
let windowChoice=null,windowRequest=0;
function releaseChoice(dismiss){
 const job=windowChoice;
 if(!job)return;
 windowChoice=null;
 clearTimeout(job.deadline);
 job.button.removeAttribute('aria-busy');
 job.button.removeAttribute('aria-expanded');
 if(dismiss)send('dismissWindows',String(job.id));
}
function askWindows(app,button){
 closePanels();
 const bounds=button.getBoundingClientRect(),screen=screenEl.getBoundingClientRect();
 const dock=button.closest('.dock').getBoundingClientRect();
 const job={id:++windowRequest,app,button,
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
 if(!Array.isArray(data.rows)||data.rows.length<2)return;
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
   return `<button class="pickRow" data-window-slot="${esc(r.slot)}" title="${title}"${current?' aria-current="page"':''}><span class="pickMark">${mark}</span><b dir="auto">${title}</b>${detail?'<small>'+detail+'</small>':''}</button>`;
  }).join('');
  return `<section class="pickGroup">${heading}${items}</section>`;
 }).join('');
 const actions=`<button class="openDesk pickNew" data-fresh="${esc(job.app)}">${g('plus',19)}再次启动<small>Shift + 单击</small></button>`;
 const box=popup(screenEl,'windows','filepop windowPicker',head+search+'<div class="filesIn pickScroll">'+list+'<p role="status" hidden>没有匹配的窗口或标签页</p></div>'+actions,false);
 windowChoice=job;
 job.button.setAttribute('aria-expanded','true');
 clearMag();
 const x=clamp(job.x-box.offsetWidth/2,22,screenEl.offsetWidth-box.offsetWidth-22);
 const bottom=Math.max(120,job.gap+16);
 Object.assign(box.style,{left:x+'px',right:'auto',bottom:bottom+'px',maxHeight:(screenEl.offsetHeight-bottom-22)+'px',transformOrigin:(job.x-x)+'px bottom'});
 const field=$('.pickSearch input',box),scroll=$('.pickScroll',box);
 if(field){
  field.addEventListener('input',()=>{
   const q=normalize(field.value);
   for(const row of $$('.pickRow',scroll))row.hidden=!normalize(row.title).includes(q);
   for(const group of $$('.pickGroup',scroll))group.hidden=!$('.pickRow:not([hidden])',group);
   $('p',scroll).hidden=!!$('.pickRow:not([hidden])',scroll);
   scroll.scrollTop=0;
  });
  field.focus({preventScroll:true});
 }else $('.pickRow',box).focus({preventScroll:true});
 job.deadline=setTimeout(()=>{if(windowChoice===job)closePanels()},110000);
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
