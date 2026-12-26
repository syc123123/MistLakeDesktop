"use strict";
const $=(s,p=document)=>p.querySelector(s), $$=(s,p=document)=>[...p.querySelectorAll(s)];
const paths={
 photo:'M4 4h16a1.5 1.5 0 0 1 1.5 1.5v13c0 1-.5 1.5-1.5 1.5H4c-1 0-1.5-.5-1.5-1.5v-13C2.5 4.5 3 4 4 4ZM3 17l5-5 4 4 4-5 5 6M15 8a1.3 1.3 0 1 1-2.6 0A1.3 1.3 0 1 1 15 8Z',
 skip:'M5 5l10 7L5 19zM19 5v14',
 more:'M5 12h.5m6.5 0h.5m6.5 0h.5',
 cloud:'M7 19a5 5 0 0 1-.6-10A6.2 6.2 0 0 1 18.4 11a4 4 0 0 1-.4 8Z',
 rain:'M6 15a4 4 0 0 1 .4-8A5.6 5.6 0 0 1 17 8a3.5 3.5 0 1 1 1 7M7 18l-1 3m6-3-1 3m6-3-1 3',
 snow:'M12 2v20M3 7l18 10M3 17 21 7M9 4l3 3 3-3M9 20l3-3 3 3',
 mist:'M5 5h12m-14 5h18M5 15h15M4 20h13',
 music:'M9 17V5l11-2v12m0-8L9 9M9 17a3.5 3 0 1 1-7 0 3.5 3 0 1 1 7 0Zm11-2a3.5 3 0 1 1-7 0 3.5 3 0 1 1 7 0Z',
 monitor:'M3 4h18v13H3zM8 21h8M12 17v4',portrait:'M6 2.5h12v19H6zM10.5 18.5h3',
 pair:'M1 7h13v10H1zM5 20h5m-2-3v3M17 3h6v18h-6z',
 compare:'M9 4H3v16h6M15 4h6v16h-6M12 2v20',undo:'M4 11a8 8 0 1 1 2 7M4 4v7h7',
 info:'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0M12 11v6M12 7.5v.15',
 full:'M8 4H4v4m12-4h4v4M4 16v4h4m8 0h4v-4',exit:'M4 8h4V4m8 0v4h4M8 20v-4H4m16 0h-4v4',
 close:'M6 6l12 12M18 6 6 18',search:'M17.5 10.5a7 7 0 1 1-14 0 7 7 0 1 1 14 0Zm-1.6 5.4 5 5',
 volume:'M3 9h4l5-4v14l-5-4H3zM15.5 8.6a5 5 0 0 1 0 6.8M18 6a8 8 0 0 1 0 12',
 wifi:'M2 8.3a15 15 0 0 1 20 0M5 11.4a10 10 0 0 1 14 0M8 14.6a6 6 0 0 1 8 0M11 17.8a1.25 1.25 0 1 0 2 0 1.25 1.25 0 1 0-2 0Z',
 moon:'M20.7 14.4A9.1 9.1 0 0 1 9.6 3.3 9.1 9.1 0 1 0 20.7 14.4Z',
 switch:'M6.5 4h11a3 3 0 0 1 0 6h-11a3 3 0 0 1 0-6Zm0 10h11a3 3 0 0 1 0 6h-11a3 3 0 0 1 0-6Zm0-7h.1m10.8 10h.1',
 lock:'M5.5 10h13a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1h-13a1 1 0 0 1-1-1v-9a1 1 0 0 1 1-1ZM8 9.5V7a4 4 0 0 1 8 0v2.5M12 14v3',
 next:'M9 5l7 7-7 7',prev:'M15 5l-7 7 7 7',up:'m5 15 7-7 7 7',down:'m5 9 7 7 7-7',
 plus:'M5 12h14M12 5v14', check:'M4.5 12.5 10 18l10-12', list:'M4 5h15M4 11h10M4 17h8M18 10v8.5a2 2 0 1 1-2-2h2m0-6.5 3-1',
 heart:'M12 20C5 15.3 2.7 12.1 2.7 8.9A4.9 4.9 0 0 1 12 6.6a4.9 4.9 0 0 1 9.3 2.3c0 3.2-2.3 6.4-9.3 11.1Z',
 pin:'m9 4 11 11M7.6 8.2l8.2 8.2M5.6 13.6l4.8 4.8M3 21l5-5M9.5 4.5l-1.8 4L5 11l-1 .2 8.8 8.8.2-1 2.5-2.7 4-1.8',
 trash:'M4 6h16M7 6l1 15h8l1-15m-8 0V3h6v3m-5 4v7m4-7v7',
 calendar:'M5 5h14a1.5 1.5 0 0 1 1.5 1.5v13A1.5 1.5 0 0 1 19 21H5a1.5 1.5 0 0 1-1.5-1.5v-13A1.5 1.5 0 0 1 5 5ZM8 3v4m8-4v4M4 10h16M8 14h2m4 0h2m-8 3h2',
 clock:'M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0M12 6v6l4 2',
 folder:'M2.5 6.5A1.5 1.5 0 0 1 4 5h5l2 2h9a1.5 1.5 0 0 1 1.5 1.5V18a1.5 1.5 0 0 1-1.5 1.5H4A1.5 1.5 0 0 1 2.5 18zm0 3.5h19',
 grid:'M4 4h6v6H4zm10 0h6v6h-6zM4 14h6v6H4zm10 0h6v6h-6z',
 sun:'M17 12a5 5 0 1 1-10 0 5 5 0 0 1 10 0M12 1v2m0 18v2M1 12h2m18 0h2M4 4l1.5 1.5m13 13L20 20M20 4l-1.5 1.5m-13 13L4 20'
};
const filled={
 play:'M6.4 4.1a1.5 1.5 0 0 1 2.3-1.2l12.1 7.9a1.45 1.45 0 0 1 0 2.4l-12.1 7.9a1.5 1.5 0 0 1-2.3-1.2Z',
 pause:'M5 4a1 1 0 0 1 1-1h3a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1Zm9 0a1 1 0 0 1 1-1h3a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1h-3a1 1 0 0 1-1-1Z',
 forward:'M4 5a1.1 1.1 0 0 1 1.7-.9L17 11V5a1 1 0 0 1 1-1h1a1 1 0 0 1 1 1v14a1 1 0 0 1-1 1h-1a1 1 0 0 1-1-1v-6L5.7 19.9A1.1 1.1 0 0 1 4 19z',
 liked:paths.heart
};
function g(name,size=18){
 if(name==='launch')return '<svg viewBox="0 0 30 30" aria-hidden="true">'+Array.from({length:9},(_,i)=>`<rect x="${(i%3)*11}" y="${Math.floor(i/3)*11}" rx="2.2" width="8" height="8" fill="currentColor"/>`).join('')+'</svg>';
 const reverse=name==='back'; if(reverse)name='forward';
 return `<svg width="${size}" height="${size}" viewBox="0 0 24 24" aria-hidden="true" ${filled[name]?'fill="currentColor"':'fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"'}><path ${reverse?'transform="translate(24 0) scale(-1 1)"':''} d="${filled[name]||paths[name]||''}"/></svg>`;
}
$$('[data-i]').forEach(i=>i.innerHTML=g(i.dataset.i));
const esc=x=>String(x).replace(/[&<>'"]/g,ch=>({'&':'&amp;','<':'&lt;','>':'&gt;',"'":'&#39;','"':'&quot;'}[ch]));
// Runtime data comes from Windows. Optional launcher defaults live under data/.
const icons=Object.create(null),gridMap=Object.create(null),aliases=Object.create(null);
const nice=k=>gridMap[k]||k;
const categories={'开发':[],'办公':[],'沟通':[],'创作':[],'工具':[],'游戏':[]};
const shelves={'开发':[],'办公':[],'创作':[]};
const shelfNames={'开发':'开发','办公':'办公','创作':'创作'};
const whiteTile=new Set(),darkTile=new Set(),tinyIcon=new Set();

function categoryFor(name){
 if(/开发|编程|code|studio|IDE(?:A)?\b|terminal|python|node\.?js|git|sdk|tools|compiler|编译器/i.test(name))return '开发';
 if(/笔记|文档|办公|word|excel|point|office|pdf|note|docs|sheet|mind|文稿|写作/i.test(name))return '办公';
 if(/会议|通讯|聊天|chat|teams|meeting|mail|messenger|通话|微信|邮箱/i.test(name))return '沟通';
 if(/音乐|剪辑|剪映|图片|图像|视频|音频|绘画|photo|design|art|music|canvas|editor|audio|player|画图/i.test(name))return '创作';
 if(/游戏|game|steam|play/i.test(name))return '游戏';
 return '工具';
}
function fillMap(output,source){
 for(const key of Object.keys(output))delete output[key];
 for(const [k,v] of Object.entries(source||{})){
  if(typeof v==='string'&&v.length<=128)output[k]=v;
 }
}
function fromList(input,known){
 return [...new Set(Array.isArray(input)?input.filter(x=>typeof x==='string'&&known.has(x)):[])];
}
function makeCatalog(data){
 const prefs=data.defaults||{},apps=Array.isArray(data.apps)?data.apps:[],known=new Set(apps);
 for(const key of Object.keys(icons))delete icons[key];
 for(const [k,url] of Object.entries(data.pictures||{})){
  if(typeof url==='string'&&/^data:image\/png;base64,[a-z0-9+/=]+$/i.test(url))icons[k]=url;
 }
 fillMap(gridMap,prefs.shortNames);
 fillMap(aliases,prefs.aliases);
 for(const [set,items] of [[whiteTile,prefs.whiteTile],[darkTile,prefs.darkTile],[tinyIcon,prefs.tinyIcon]]){
  set.clear();fromList(items,known).forEach(k=>set.add(k));
 }
 const other=new Set(known);
 for(const section of Object.keys(categories)){
  categories[section]=fromList(prefs.groups?.[section],other);
  categories[section].forEach(k=>other.delete(k));
 }
 for(const k of other)categories[categoryFor(k)].push(k);
 for(const section of Object.keys(shelves)){
  const custom=fromList(prefs.shelves?.[section],known);
  const fallback=[...categories[section],...categories['工具'],...known];
  shelves[section]=(custom.length?custom:[...new Set(fallback)]).slice(0,8);
 }
 realApps=Object.values(categories).flat();
 localFiles=Array.isArray(data.files)?data.files:[];
 startDock=fromList(prefs.dock,known);
 if(!startDock.length)startDock=apps.slice(0,8);
 pinned=fromList(store.dock||startDock,known).slice(0,14);
 sidePins=fromList(prefs.sidePins,known).slice(0,6);
 if(!sidePins.length)sidePins=[...apps.filter(k=>!pinned.includes(k)),...pinned].slice(0,6);
}
function imageIcon(k,plain=false){
 if(!icons[k]&&k!=='启动台')return '<span class="icon fallback">'+esc(String(k).slice(0,1))+'</span>';
 const mark=k==='启动台';
 let cls=mark?' grid':whiteTile.has(k)&&!plain?' fitted'+(darkTile.has(k)?' dark':''):tinyIcon.has(k)?' tiny':k==='桌面文件'?' stack':'';
 return `<span class="icon${cls}">${mark?g('launch'):`<img alt="" draggable="false" src="${icons[k]}">`}</span>`;
}
function appbutton(k,compact=true){
 return `<button class="appbtn" data-app="${esc(k)}" title="${esc(k)}" aria-label="${esc(k)}">${imageIcon(k)}<span>${esc(compact?nice(k):k)}</span></button>`;
}
function wave(){return '<span class="wave" aria-hidden="true">'+[7,14,21,12,18,9].map((h,i)=>`<span style="--h:${h}px;--d:${.6+i*.071}s;--offset:-${i*.4}s"></span>`).join('')+'</span>'}
