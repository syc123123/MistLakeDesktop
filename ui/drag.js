let ignoreClick=false;
let drag=null;
const clamp=(n,min,max)=>Math.min(max,Math.max(min,n));
display.addEventListener('pointerdown',e=>{
 if(before||e.button!==0||e.target.closest('.scrim')||e.target.closest('input, .todoList, .monthGrid, .week, .playcontrols, .playbtn, #session'))return;
 const pinnedBtn=e.target.closest('[data-pin]'),widget=e.target.closest('.movable'),el=pinnedBtn||widget;
 if(!el||(!pinnedBtn&&optionsHere.lock))return;
 if(!pinnedBtn&&e.target.closest('button')&&!e.target.closest('#clock'))return;
 const where=el.closest('.screen'),base=where.getBoundingClientRect(),bounds=el.getBoundingClientRect();
 drag={el,where,pins:view==='side'?sidePins:pinned,kind:pinnedBtn?'dock':'widget',id:e.pointerId,started:false,x:e.clientX,y:e.clientY,left:(bounds.left-base.left)/scale,top:(bounds.top-base.top)/scale,w:bounds.width/scale,h:bounds.height/scale,sw:where.offsetWidth,sh:where.offsetHeight};
});
function clearMag(){ $$('.dockitem').forEach(b=>{b.style.removeProperty('--mag');b.style.removeProperty('translate')}) }
display.addEventListener('pointermove',e=>{
 if(!drag||drag.id!==e.pointerId)return;
 const d=drag,dx=(e.clientX-d.x)/scale,dy=(e.clientY-d.y)/scale;
 if(!d.started&&Math.hypot(dx,dy)<7)return;
 if(!d.started){
  d.started=true;d.el.setPointerCapture(e.pointerId);ignoreClick=true;
  if(d.kind==='widget'){d.el.classList.remove('snapShelf');d.el.classList.add('drag');d.el.style.bottom='auto';d.el.style.right='auto'}
  else{clearMag();d.el.closest('.dock').classList.add('reordering');d.el.classList.add('moving');d.from=d.pins.indexOf(d.el.dataset.pin)}
 }
 if(d.kind==='widget'){
  const mid=(d.sw-d.w)/2,snap=Math.abs(d.left+dx-mid)<10;
  screenEl.classList.toggle('aligned',snap);
  d.el.style.left=clamp(snap?mid:d.left+dx,14,d.sw-d.w-14)+'px';
  d.el.style.top=clamp(d.top+dy,15,d.sh-d.h-146)+'px';
 }else{
  const dock=d.el.closest('.dock');
  if(!dock)return;
  const zoom=Number(getComputedStyle(dock).zoom)||1;
  const pitch=d.el.offsetWidth+(parseFloat(getComputedStyle(dock).columnGap)||0);
  d.to=clamp(d.from+Math.round(dx/(pitch*zoom)),0,d.pins.length-1);
  $$('.dock [data-pin]',screenEl).forEach((b,i)=>{
   b.style.translate=b===d.el?clamp(dx/zoom,-pitch*d.from-20,pitch*(d.pins.length-1-d.from)+20)+'px -11px':
    i>d.from&&i<=d.to?-pitch+'px 0':i<d.from&&i>=d.to?pitch+'px 0':'0 0';
  });
 }
});
function finishDrag(e){
 if(!drag||drag.id!==e.pointerId)return;
 const d=drag;drag=null;screenEl.classList.remove('aligned');
 if(!d.started)return;
 if(d.el.hasPointerCapture(e.pointerId))d.el.releasePointerCapture(e.pointerId);
 d.el.classList.remove('drag','moving');
 if(d.kind==='dock'){
  d.el.closest('.dock')?.classList.remove('reordering');clearMag();
  if(d.to!==d.from&&d.to!==undefined&&e.type==='pointerup'){
   const key=d.pins.splice(d.from,1)[0];d.pins.splice(d.to,0,key);renderDocks();savePins();
  }
 }
 if(d.kind==='widget')savePosition();
 lowerDock();setTimeout(()=>{ignoreClick=false},0);
}
document.addEventListener('pointerup',finishDrag);
document.addEventListener('pointercancel',finishDrag);
$$('.dock').forEach(dock=>{
 dock.addEventListener('pointermove',e=>{
  if(drag?.started||e.pointerType==='touch')return;
  const items=$$('.dockitem',dock),r=dock.getBoundingClientRect(),x=(e.clientX-r.left)/(scale*(Number(getComputedStyle(dock).zoom)||1));
  const w=items[0]?.offsetWidth||76;
  const positions=items.map(b=>b.offsetLeft+b.offsetWidth/2);
  items.forEach((b,i)=>{
   const dist=(x-positions[i])/w;
   const amount=Math.exp(-.92*dist*dist)*(optionsHere.zoom??15)/41;
   b.style.setProperty('--mag',amount.toFixed(3));
   const shift=dist===0?0:-Math.sign(dist)*Math.min(1,Math.abs(dist))*Math.exp(-.07*dist*dist)*12*(optionsHere.zoom??15)/41;
   b.style.translate=shift.toFixed(2)+'px 0';
  });
 });
 dock.addEventListener('pointerleave',()=>{if(!drag?.started)clearMag()});
});
