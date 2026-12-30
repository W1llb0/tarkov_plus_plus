// Plan coordinates use the same normalized axes as the point-of-interest overlay.
function placeGuide({host,view,model,slug,signal,show,close,sheet,nearby}){
 const base=({'night-factory':'factory','ground-zero-21':'ground-zero','ground-zero-tutorial':'ground-zero','the-lab-dark':'the-lab'})[slug]||slug
 const hud=document.createElement('div')
 hud.className='placeHUD'
 hud.innerHTML='<canvas aria-hidden="true"></canvas><div class="placeTools"><button class="placeIndex">'+icon('glass')+'Места</button><button class="names" aria-label="Подписи на карте">Аа</button></div><div class="selectedPlace" hidden><button class="returnPlace"></button><button class="around">Рядом</button><button class="clearPlace" aria-label="Снять выделение">×</button></div>'
 host.prepend(hud)
 const canvas=hud.querySelector('canvas'),ctx=canvas.getContext('2d')
 const inset=document.createElement('button')
 inset.className='overviewInset'
 inset.setAttribute('aria-label','Перейти к точке на мини-карте')
 inset.hidden=true
 const mini=document.createElement('canvas')
 inset.append(mini);hud.append(inset)
 const pen=mini.getContext('2d')
 let background,previous,ratio
 inset.onclick=e=>{
  const r=mini.getBoundingClientRect()
  clear()
  model.visit([(e.clientX-r.left)*1e5/r.width,(e.clientY-r.top)*1e5/r.height,+floor||0],ratio)
 }
 function miniature(level,scale){
  ratio=scale
  const index=+level||0
  if(previous!==index){
   previous=index;background=null
   model.thumbnail(index).then(img=>{
    if(!img||signal.aborted||previous!==index)return
    background=img;mini.width=img.width;mini.height=img.height
    model.draw()
   }).catch(()=>{})
  }
  inset.hidden=!background||scale<1.65||view.clientHeight<330
  if(inset.hidden)return
  const w=mini.width,h=mini.height
  pen.clearRect(0,0,w,h);pen.drawImage(background,0,0)
  pen.beginPath()
  for(const [x,y] of model.footprint())pen.lineTo(x*w,y*h)
  pen.closePath();pen.fillStyle='#ffba7040';pen.fill()
  pen.lineWidth=4;pen.strokeStyle='#ffbf73';pen.stroke()
 }
 const opts=document.createElement('button')
 opts.className='displayMode';opts.textContent='Вид'
 hud.querySelector('.placeTools').append(opts)
 let detailed=read('mapRelief',true),evening=read('mapSunset',false),clean=false
 model.landscape(detailed);model.sunset(evening)
 function cleanView(value){
  clean=value;host.classList.toggle('clean',value)
  opts.textContent=value?'Вернуть':'Вид'
  model.draw()
 }
 opts.onclick=()=>{
  if(clean)return cleanView(false)
  show('Вид карты','<div class="viewChoices">'+
   '<button data-detail="1" aria-pressed="'+detailed+'">Объёмный вид<small>'+(model.outside?'Растительность, фасады и перспектива при приближении':'Текстуры стен и перекрытий')+'</small></button>'+
   '<button data-detail="0" aria-pressed="'+!detailed+'">Схема<small>Минимум деталей для поиска проходов</small></button>'+
   '<button data-light aria-pressed="'+evening+'">Вечерний свет<small>Низкое солнце и длинные тени</small></button>'+
   '<button data-clean>Скрыть подписи и метки<small>Нажмите «Вернуть», чтобы снова их видеть</small></button></div>'+
   '<small>Рельеф приблизительный. Деревья и детали построек декоративные.</small>')
  for(const b of sheet.querySelectorAll('[data-detail]'))b.onclick=()=>{
   detailed=b.dataset.detail==='1';save('mapRelief',detailed)
   model.landscape(detailed);close()
  }
  sheet.querySelector('[data-light]').onclick=()=>{
   evening=!evening;model.sunset(evening);save('mapSunset',evening);close()
  }
  sheet.querySelector('[data-clean]').onclick=()=>{cleanView(true);close()}
 }
 const toggle=hud.querySelector('.names'),card=hud.querySelector('.selectedPlace')
 const multi=model.layers.length>1
 const floorText=p=>model.layers.find(([id])=>id===String(p[2]))?.[1]||''
 hud.classList.toggle('multi',multi)
 let places=[],rects=[],anchors=[],active=null,enabled=read('showLandmarks',true),floor='all'
 toggle.setAttribute('aria-pressed',enabled)
 toggle.onclick=()=>{
  enabled=!enabled;save('showLandmarks',enabled)
  toggle.setAttribute('aria-pressed',enabled);model.draw()
 }
 const clear=()=>{active=null;card.hidden=true;model.draw()}
 card.querySelector('.clearPlace').onclick=clear
 view.parentElement.querySelector('.zoom button:last-child').addEventListener('click',clear,{signal})
 view.querySelector('.floors').addEventListener('click',clear,{signal})
 function focus(p){
  close()
  const next=p[2]&&base!=='customs'?String(p[2]):'all'
  if(next!==floor){
   const b=view.querySelector('[data-level="'+next+'"]')
   b?.click()
   if(b)b.parentElement.scrollLeft=b.offsetLeft-b.parentElement.clientWidth/2+b.offsetWidth/2
  }
  active=p
  card.hidden=false
  card.querySelector('.returnPlace').textContent=p[3]
  model.visit(p,base==='customs'&&p[2]?9:base==='factory'||base==='the-lab'?3.2:p[5]===3?8:5)
 }
 card.querySelector('.returnPlace').onclick=()=>focus(active)
 card.querySelector('.around').onclick=()=>nearby(active,base)
 function directory(){
  show('Места · '+places.length,'<input type="search" aria-label="Поиск места" placeholder="Здание, район или магазин"><div class="landmarkList"></div>')
  const input=sheet.querySelector('input'),list=sheet.querySelector('.landmarkList')
  function populate(){
   const q=key(input.value)
   list.innerHTML=places.map((p,i)=>{
    const extra=({'Общежития':'общага общаги','Крепость':'цитадель стройка здание зэс','Красный склад':'биг ред красный ангар','Медлаборатория':'медичка крэкхаус','Техносвет':'технолайт','Санаторий':'санка санка resort'})[p[3]]||''
    if(!key(p[3]+' '+p[4]+' '+extra).includes(q))return ''
    return '<button data-place-index="'+i+'"><div>'+esc(p[3])+(p[4]?'<small>'+esc(p[4])+'</small>':'')+'</div><small>'+(p[2]||base==='factory'||base==='the-lab'?esc(floorText(p)):'')+'  ↗</small></button>'
   }).join('')||'<p>Совпадений нет</p>'
  }
  input.oninput=populate;populate()
  list.onclick=e=>{
   const b=e.target.closest('button')
   if(b)focus(places[+b.dataset.placeIndex])
  }
 }
 const index=hud.querySelector('.placeIndex')
 async function load(){
  try{
   const res=await fetch('plans/places.json',{signal})
   places=(await res.json())[base]
   if(!places?.length)throw Error()
   index.onclick=directory
   model.draw()
  }catch{index.textContent='Повторить';index.onclick=load}
 }
 load()
 function paint(project,level,scale,groups,w,h){
  floor=level;miniature(level,scale)
  const dpr=Math.min(devicePixelRatio,2)
  if(canvas.width!==Math.round(w*dpr)||canvas.height!==Math.round(h*dpr)){
   canvas.width=Math.round(w*dpr);canvas.height=Math.round(h*dpr)
  }
  ctx.setTransform(dpr,0,0,dpr,0,0);ctx.clearRect(0,0,w,h)
  rects=[];anchors=[]
  if(clean)return
  const top=multi?62:6
  const pad=scale<1.6?15:19
  const busy=groups.map(({x,y})=>[x-pad,y-pad-3,x+pad+5,y+pad])
  busy.push([0,top,208,top+54])
  if(!inset.hidden)busy.push([w-120,top,w,top+105])
  const maxY=h-(active?130:73)
  ctx.textAlign='center';ctx.textBaseline='middle'
  for(const p of active?[active,...places]:places){
   const highlight=p===active
   if(highlight&&rects.some(r=>r.p===p))continue
   if(!highlight){
    if(base==='customs'&&p[4]==='Dorms'&&scale>2.6)continue
    if(!enabled||scale<[0,.84,1.52,2.4][p[5]])continue
    if(level==='all'?p[2]<0:p[2]!==+level&&!(level==='1'&&!p[2]&&base!=='interchange'&&base!=='the-lab'))continue
   }
   const point=project(p)
   const x=Math.round((1+point.x)*w/2),y=Math.round((1-point.y)*h/2)
   if(x<0||x>w||y<top||y>h-60)continue
   anchors.push({x,y,p})
   const major=p[5]<2||highlight
   ctx.font=(major?'15':'13')+'px Os, sans-serif'
   const text=p[3],width=Math.ceil(ctx.measureText(text).width)+18,height=major?28:25
   const left=x<w/2?-1:1
   const offsets=[[0,-36],[0,36],[left*(width/2+17),-22],[-left*(width/2+17),-22],[left*(width/2+17),23],[-left*(width/2+17),23],[0,-64],[0,64]]
   if(base==='customs'&&p[4]==='3-story dorms')offsets.unshift([0,72],[-50,70],[45,62])
   if(major){
    for(const dy of [-52,52,-83,83]){
     for(const dx of [0,-width*.4,width*.4,-width*.8,width*.8])offsets.push([dx,dy])
    }
   }
   if(highlight){
    busy.push([x-17,y-17,x+17,y+17])
    ctx.strokeStyle='#ffb361';ctx.lineWidth=2;ctx.beginPath();ctx.arc(x,y,17,0,2*Math.PI);ctx.stroke()
   }
   for(const [dx,dy] of offsets){
    const l=Math.round(x+dx-width/2),t=Math.round(y+dy-height/2),r=l+width,b=t+height
    if(l<6||r>w-6||t<top||b>maxY)continue
    if(busy.some(([x1,y1,x2,y2])=>l<x2+4&&r>x1-4&&t<y2+5&&b>y1-5))continue
    busy.push([l,t,r,b]);rects.push({l,t,r,b,p})
    const ink=highlight?'#ffba70':major?'#ffce94':'#f3f6ea'
    ctx.lineWidth=1.4;ctx.strokeStyle=ink
    ctx.beginPath();ctx.moveTo(x,y);ctx.lineTo(l+width/2,t+height/2);ctx.stroke()
    ctx.fillStyle=ink;ctx.beginPath();ctx.arc(x,y,3,0,Math.PI*2);ctx.fill()
    ctx.strokeStyle='#141715';ctx.lineWidth=1;ctx.stroke()
    ctx.fillStyle=highlight?'#ffb86b':'rgba(13,20,20,.94)'
    ctx.beginPath()
    if(ctx.roundRect)ctx.roundRect(l,t,width,height,5)
    else ctx.rect(l,t,width,height)
    ctx.fill();ctx.strokeStyle=major?'#b1956f':'#6f7874';ctx.stroke()
    ctx.fillStyle=highlight?'#161c1b':ink;ctx.fillText(text,l+width/2,t+height/2)
    break
   }
  }
 }
 function tap(x,y){
  const hit=rects.find(r=>x>=r.l-2&&x<=r.r+2&&y>=r.t-4&&y<=r.b+4)
  if(hit)focus(hit.p)
  return !!hit
 }
 function anchor(x,y){
  let nearest,dist=20
  for(const a of anchors){
   const d=Math.hypot(a.x-x,a.y-y)
   if(d<dist){dist=d;nearest=a.p}
  }
  if(nearest)focus(nearest)
  return !!nearest
 }
 return {paint,tap,anchor}
}
const placeDistances={"streets-of-tarkov":[603,827],"ground-zero":[348,488],"customs":[1070,544],"factory":[131.9,142.5],"interchange":[1031,868],"the-lab":[222,195],"lighthouse":[1060,1723],"reserve":[592,546],"shoreline":[1560,1033],"terminal":[896,1055],"woods":[1407,1356]}
