const modelFiles={customs:'Customs',factory:'Factory','ground-zero':'GroundZero',interchange:'Interchange',labs:'Labs',lighthouse:'Lighthouse',reserve:'Reserve',shoreline:'Shoreline',streets:'StreetsOfTarkov',terminal:'Terminal',woods:'Woods'}
function openMap(base,name,initial='2d',slug){
 if(!/^[a-z0-9-]+$/.test(base))return
 const variants=['2d']
 if(modelFiles[base])variants.push('model')
 if(['customs','ground-zero','interchange','lighthouse','reserve','shoreline','streets','woods'].includes(base))variants.push('3d')
 const events=new AbortController(),signal=events.signal
 const listen=(el,type,fn)=>el.addEventListener(type,fn,{signal,passive:false})
 dialog.classList.add('viewer')
 dialog.innerHTML='<div class="top"><h2>'+esc(name)+'</h2>'+variants.map(v=>'<button data-layer="'+v+'">'+({model:'3D','3d':'Атлас','2d':'2D'})[v]+'</button>').join('')+'<button id="close" aria-label="Закрыть карту">'+icon('close')+'</button></div>'+
 '<div class="viewport" tabindex="0" aria-label="Карта. Масштаб клавишами плюс и минус, перемещение стрелками"><img alt="" draggable="false"><div class="floors"></div><div class="modelHelp"><button id="north" aria-label="Вид сверху">↑</button><button id="move" aria-pressed="true">Сдвиг</button><button id="turn" aria-pressed="false">Вращать</button><button id="hint">?</button></div><div class="modelInfo" hidden>Один палец двигает карту. В режиме «Вращать» он меняет угол и наклон. Два пальца меняют масштаб. Стрелка возвращает вид сверху. Двойное касание приближает точку. Мышь — левая и правая кнопки, колесо.<br>Высоты условные. Оранжевым выделены лестницы и закрытые помещения.<br>Планы и 3D-адаптация · <a href="plans/credits.txt" target="_blank" rel="noopener">the-hideout · CC BY-NC-SA 4.0</a></div><span role="status"></span></div>'+
 '<div class="zoom"><button aria-label="Уменьшить">−</button><output></output><button aria-label="Увеличить">+</button><button>Вписать</button></div>'
 const view=dialog.querySelector('.viewport'),img=view.querySelector('img'),status=view.querySelector('span')
 const [minus,plus,fit]=dialog.querySelectorAll('.zoom button')
 let scale=1,x=0,y=0,max=16,ready=false,layer,lastTap,down
 const points=new Map()
 const clamp=(n,m)=>Math.min(m,Math.max(-m,n))
 function paint(){
  if(!ready)return
  const w=view.clientWidth,h=view.clientHeight
  const unit=Math.min(w/img.naturalWidth,h/img.naturalHeight)
  max=Math.min(48,Math.max(8,2/unit))
  scale=Math.max(1,Math.min(scale,max))
  x=clamp(x,Math.max(0,(img.naturalWidth*unit*scale-w)/2))
  y=clamp(y,Math.max(0,(img.naturalHeight*unit*scale-h)/2))
  img.style.transform='translate3d('+x+'px,'+y+'px,0) scale('+scale+')'
  dialog.querySelector('output').textContent=Math.round(scale*100)+'%'
  minus.disabled=scale<=1;plus.disabled=scale>=max
 }
 function zoom(factor,from={x:0,y:0},to=from){
  const next=Math.min(max,Math.max(1,scale*factor))
  x=to.x-(from.x-x)*next/scale;y=to.y-(from.y-y)*next/scale
  scale=next;paint()
 }
 function reset(){x=y=0;scale=1;paint()}
 let scene,session
 const floors=view.querySelector('.floors'),info=view.querySelector('.modelInfo')
 listen($('#hint'),'click',()=>info.hidden=!info.hidden)
 listen($('#north'),'click',()=>scene?.reset(true))
 function turn(on){
  scene?.turn(on)
  $('#move').setAttribute('aria-pressed',!on)
  $('#turn').setAttribute('aria-pressed',on)
 }
 listen($('#turn'),'click',()=>turn(true))
 listen($('#move'),'click',()=>turn(false))
 listen(floors,'click',e=>{
  if(!scene||!e.target.dataset.level)return
  scene.select(e.target.dataset.level)
  for(const b of floors.children)b.setAttribute('aria-pressed',b===e.target)
 })
 async function load(v){
  session?.abort();session=new AbortController()
  const current=session.signal
  scene=null;points.clear();floors.replaceChildren();info.hidden=true
  view.classList.toggle('volume',v==='model')
  ready=false;layer=v;img.hidden=true;status.textContent='Загружаем карту…'
  dialog.querySelector('output').textContent='—'
  minus.disabled=plus.disabled=fit.disabled=true
  for(const b of dialog.querySelectorAll('[data-layer]'))b.setAttribute('aria-pressed',b.dataset.layer===v)
  if(v==='model'){
   img.removeAttribute('src')
   status.textContent='Строим объёмную схему…'
   try{
    const lib=await import('./scene.js')
    if(current.aborted)return
    const model=await lib.mount(view,modelFiles[base],current,(pct,angle)=>{
     dialog.querySelector('output').textContent=pct+'%'
     minus.disabled=pct<=45;plus.disabled=pct>=6000
     $('#north').style.setProperty('--angle',angle+'rad')
    })
    if(current.aborted)return
    scene=model;turn(false)
    const source=slug||({'labs':'the-lab','streets':'streets-of-tarkov'})[base]||base
    setupPins(view,model,source,current)
    if(model.layers.length>1)floors.innerHTML=[['all','Обзор'],...model.layers].map(([id,title])=>'<button data-level="'+id+'" aria-pressed="'+(id==='all')+'">'+title+'</button>').join('')
    status.textContent='';fit.disabled=false
   }catch(error){
    if(current.aborted)return
    session.abort()
    console.warn('3D',error)
    status.innerHTML='Не удалось открыть 3D. Нужен WebGL 2.<br><button>Открыть 2D</button>'
    listen(status.querySelector('button'),'click',()=>load('2d'))
   }
   return
  }
  img.src='https://tarkov.dev/maps/'+base+'-'+v+'.jpg'
 }
 listen(img,'load',()=>{if(layer==='model')return;ready=true;img.hidden=false;fit.disabled=false;status.textContent='';reset()})
 listen(img,'error',()=>{if(layer==='model')return;status.innerHTML='Карта недоступна<br><button>Повторить</button>';listen(status.querySelector('button'),'click',()=>load(layer))})
 for(const b of dialog.querySelectorAll('[data-layer]'))listen(b,'click',()=>load(b.dataset.layer))
 listen(minus,'click',()=>scene?scene.zoom(1/1.6):zoom(1/1.6));listen(plus,'click',()=>scene?scene.zoom(1.6):zoom(1.6));listen(fit,'click',()=>scene?scene.reset():reset)
 function point(e){
  const r=view.getBoundingClientRect()
  return {x:e.clientX-r.left-r.width/2,y:e.clientY-r.top-r.height/2}
 }
 function gesture(){
  const [a,b]=points.values()
  return b?{x:(a.x+b.x)/2,y:(a.y+b.y)/2,d:Math.max(1,Math.hypot(a.x-b.x,a.y-b.y))}:{...a,d:1}
 }
 listen(view,'pointerdown',e=>{
  if(!ready||e.button!==0||points.size>=2)return
  view.setPointerCapture(e.pointerId)
  points.set(e.pointerId,point(e));down=points.size===1?point(e):null
  if(!down)lastTap=null
 })
 listen(view,'pointermove',e=>{
  if(!points.has(e.pointerId))return
  const a=gesture(),p=point(e);points.set(e.pointerId,p);const b=gesture()
  if(down&&Math.hypot(p.x-down.x,p.y-down.y)>8)down=null
  zoom(b.d/a.d,a,b)
 })
 function end(e){
  if(!points.delete(e.pointerId))return
  if(e.type==='pointerup'&&down){
   const t=performance.now()
   if(lastTap&&t-lastTap.t<320&&Math.hypot(down.x-lastTap.x,down.y-lastTap.y)<30){
    if(scale>1)reset();else zoom(3,down)
    lastTap=null
   }else lastTap={...down,t}
  }
  down=null
 }
 for(const type of ['pointerup','pointercancel','lostpointercapture'])listen(view,type,end)
 listen(view,'wheel',e=>{if(!ready)return;e.preventDefault();zoom(Math.exp(-e.deltaY*.002),point(e))})
 listen(dialog,'keydown',e=>{
  if(scene){
   const actions={'+':()=>scene.zoom(1.5),'=':()=>scene.zoom(1.5),'-':()=>scene.zoom(1/1.5),'0':()=>scene.reset(),ArrowLeft:()=>scene.rotate(-.25),ArrowRight:()=>scene.rotate(.25)}
   if(actions[e.key]){e.preventDefault();actions[e.key]()}
   return
  }
  switch(e.key){
   case '+':case '=':zoom(1.5);break
   case '-':zoom(1/1.5);break
   case '0':reset();break
   case 'ArrowLeft':x+=60;break
   case 'ArrowRight':x-=60;break
   case 'ArrowUp':y+=60;break
   case 'ArrowDown':y-=60;break
   default:return
  }
  e.preventDefault();paint()
 })
 const observer=new ResizeObserver(paint);observer.observe(view)
 const lock=tg?.isVersionAtLeast('7.7')&&tg.isVerticalSwipesEnabled
 if(lock)tg.disableVerticalSwipes()
 listen(dialog,'close',()=>{
  session?.abort();events.abort();observer.disconnect();points.clear()
  if(lock)tg.enableVerticalSwipes()
  dialog.classList.remove('viewer');dialog.replaceChildren()
 })
 dialog.showModal();backState();load(variants.includes(initial)?initial:'2d')
}
