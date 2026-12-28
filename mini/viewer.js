function openMap(base,name){
 if(!/^[a-z0-9-]+$/.test(base))return
 const variants=['2d']
 if(['customs','ground-zero','interchange','lighthouse','reserve','shoreline','streets','woods'].includes(base))variants.push('3d')
 const events=new AbortController(),signal=events.signal
 const listen=(el,type,fn)=>el.addEventListener(type,fn,{signal,passive:false})
 dialog.classList.add('viewer')
 dialog.innerHTML='<div class="top"><h2>'+esc(name)+'</h2>'+variants.map(v=>'<button data-layer="'+v+'">'+v.toUpperCase()+'</button>').join('')+'<button id="close" aria-label="Закрыть карту">'+icon('close')+'</button></div>'+
 '<div class="viewport" tabindex="0" aria-label="Карта. Масштаб клавишами плюс и минус, перемещение стрелками"><img alt="" draggable="false"><span role="status"></span></div>'+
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
 function load(v){
  ready=false;layer=v;img.hidden=true;status.textContent='Загружаем карту…'
  dialog.querySelector('output').textContent='—'
  minus.disabled=plus.disabled=fit.disabled=true
  for(const b of dialog.querySelectorAll('[data-layer]'))b.setAttribute('aria-pressed',b.dataset.layer===v)
  img.src='https://tarkov.dev/maps/'+base+'-'+v+'.jpg'
 }
 listen(img,'load',()=>{ready=true;img.hidden=false;fit.disabled=false;status.textContent='';reset()})
 listen(img,'error',()=>{status.innerHTML='Карта недоступна<br><button>Повторить</button>';listen(status.querySelector('button'),'click',()=>load(layer))})
 for(const b of dialog.querySelectorAll('[data-layer]'))listen(b,'click',()=>load(b.dataset.layer))
 listen(minus,'click',()=>zoom(1/1.6));listen(plus,'click',()=>zoom(1.6));listen(fit,'click',reset)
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
 listen(view,'wheel',e=>{e.preventDefault();zoom(Math.exp(-e.deltaY*.002),point(e))})
 listen(dialog,'keydown',e=>{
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
  events.abort();observer.disconnect();points.clear()
  if(lock)tg.enableVerticalSwipes()
  dialog.classList.remove('viewer');dialog.replaceChildren()
 })
 dialog.showModal();backState();load('2d')
}
