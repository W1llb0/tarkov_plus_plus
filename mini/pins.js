// Records: horizontal coordinates in 1/100000 of the plan, level, type, title, note, item IDs, task ID.
function setupPins(view,model,slug,signal){
 const kinds={
  exit:['Выходы','#79e4a6','M10 4H4v16h6M8 12h13m-5-5 5 5-5 5'],
  route:['Переходы и БТР','#87d9ef','M3 8h17l-4-4M21 16H4l4 4'],
  spawn:['Спавны ЧВК','#8ebaff','M12 3 21 20l-9-4-9 4Z'],
  scav:['Спавны Диких','#97c1bd','M4 20v-3q8-7 16 0v3M16 7a4 4 0 1 1-8 0 4 4 0 1 1 8 0'],
  boss:['Боссы','#ff8065','M5 15a9 8 0 1 1 14 0h-2v5H7v-5ZM8 10l2 2m4 0 2-2m-4 7v3'],
  quest:['Задания','#ffbf62','M5 5h14v16H5ZM9 3h6v4H9Zm0 10 2 2 4-4'],
  box:['Контейнеры','#d9c497','M3 6h18v13H3Zm0 5h18m-10 0v3h2v-3'],
  loot:['Лут','#cfabff','M12 2 3 7v10l9 5 9-5V7ZM3 7l9 5 9-5m-9 5v10'],
  lock:['Замки','#f7dc6d','M12 9a5 5 0 1 1-10 0 5 5 0 1 1 10 0Zm-1 3 9 9m-3-3 3-3'],
  power:['Питание','#eee797','M14 2 4 14h7l-1 8 10-12h-7Z'],
  danger:['Опасные зоны','#f88d9d','M12 2 2 21h20ZM12 9v5m0 3v.1']
 }
 const symbol=k=>'<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="'+kinds[k][2]+'"/></svg>'
 const host=document.createElement('div')
 host.className='pins'
 host.innerHTML='<div class="dots"></div><button class="layers">Метки…</button><div class="sheet" hidden></div>'
 view.append(host)
 const [dots,layers,sheet]=host.children
 const selected=new Set(read('mapTypes',['exit','boss']))
 let available=new Set(),query=''
 const levelName=n=>model.layers.find(([id])=>id===String(n))?.[1]||'Земля'
 const labels=p=>levelName(p[2])+' · '+kinds[p[3]][0]+(p[3]==='exit'?' · '+p[5].split(' · ')[0]:'')
 let rows=[],visible=[],groups=[],q='',mine=false,loaded=false,activeFloor='all',list=[]
 function close(){sheet.hidden=true;sheet.replaceChildren()}
 function show(title,html){
  view.querySelector('.modelInfo').hidden=true
  sheet.innerHTML='<div class="sheetBar"><b>'+esc(title)+'</b><button data-dismiss aria-label="Закрыть панель">×</button></div><div class="sheetBody">'+html+'</div>'
  sheet.hidden=false
 }
 function match(p){
  if(!q)return true
  return key(p[4]+' '+p[5]).includes(q)||p[6].some(id=>items.get(id)?.search.includes(q))
 }
 function filter(){
  const tasks=plan().tasks
  const hits=rows.filter(p=>(!mine||p[3]!=='quest'||tasks.includes(p[7]))&&match(p))
  visible=hits.filter(p=>selected.has(p[3]))
  layers.textContent='Метки · '+[...selected].filter(k=>available.has(k)).length+(q?' ⌕':'')
  for(const el of sheet.querySelectorAll('[data-kind]')){
   const k=el.dataset.kind
   el.setAttribute('aria-pressed',selected.has(k))
   el.querySelector('small').textContent=hits.filter(p=>p[3]===k).length
  }
  const found=sheet.querySelector('[data-results]')
  if(found){
   found.hidden=!q
   found.textContent='Все совпадения · '+hits.length
   found.onclick=()=>{if(hits.length){list=hits;group()}}
  }
  const go=sheet.querySelector('[data-go]')
  if(go)go.textContent='На карту · '+visible.length
  model.draw()
 }
 function filters(){
  if(!loaded)return
  show('Метки на карте','<input type="search" aria-label="Поиск по меткам" placeholder="Предмет, выход или задание" value="'+esc(query)+'"><button data-results hidden></button><div class="quick"><button data-all>Все</button><button data-none>Снять все</button><button data-mine aria-pressed="'+mine+'">Мои задания</button></div><div class="choices">'+
   Object.keys(kinds).filter(k=>rows.some(p=>p[3]===k)).map(k=>'<button data-kind="'+k+'" style="--ink:'+kinds[k][1]+'">'+symbol(k)+esc(kinds[k][0])+'<small></small></button>').join('')+
   '</div><small>Счётчики по всей локации · Tarkov.dev. Этажи и зоны ориентировочные.</small><button data-go></button>')
  sheet.querySelector('input').oninput=e=>{query=e.target.value;q=key(query);filter()}
  filter()
 }
 function detail(p){
  const [u,v,,k,name,note,ids,task]=p
  const goods=ids.map(id=>items.get(id)).filter(Boolean)
  const t=task&&wiki?.tasks.find(t=>t.id===task)
  show(name,'<div class="pinType" style="color:'+kinds[k][1]+'">'+symbol(k)+esc(labels(p))+'</div>'+
   (note?'<p>'+esc(k==='exit'?note.split(' · ').slice(1).join(' · '):note)+'</p>':'')+
   (t?'<p>'+esc(t.npc)+(t.level?' · ур. '+t.level:'')+(t.xp?' · '+t.xp+' XP':'')+'</p><button data-plan>'+ (plan().tasks.includes(task)?'✓ В плане · убрать':'+ В план рейда')+'</button>':'')+
   (k==='lock'&&goods.length?'<small>Подходящий ключ</small>':'')+
   goods.map(i=>'<div class="pinItem">'+image(i)+esc(i.name)+'<b>'+money(price(i))+'</b></div>').join('')+
   (u<0||u>100000||v<0||v>100000?'<small>Точка за границей нарисованного плана</small>':'')+
   '<div class="quick">'+(list.length>1?'<button data-list>← К группе</button>':'')+'<button data-center>Приблизить</button></div>')
  sheet.querySelector('[data-center]').onclick=()=>{
   close()
   if(!selected.has(k)){selected.add(k);filter()}
   if(activeFloor!=='all'&&activeFloor!==String(p[2]))view.querySelector('[data-level="all"]')?.click()
   model.focus(p)
  }
  const pin=sheet.querySelector('[data-plan]')
  if(pin)pin.onclick=()=>{
   const state=plan()
   state.tasks=state.tasks.includes(task)?state.tasks.filter(id=>id!==task):state.tasks.concat(task)
   save(planKey(),state);filter();detail(p)
   if(tab===3)render()
  }
 }
 function group(){
  if(list.length===1)return detail(list[0])
  show('Рядом · '+list.length,'<button data-focus>Приблизить группу</button>'+list.map((p,i)=>'<button data-row="'+i+'" style="--ink:'+kinds[p[3]][1]+'">'+symbol(p[3])+'<div>'+esc(p[4])+'<small>'+esc(labels(p))+'</small></div></button>').join(''))
 }
 sheet.onclick=e=>{
  const b=e.target.closest('button')
  if(!b)return
  const d=b.dataset
  if('dismiss'in d||'go'in d)return close()
  if('row'in d)return detail(list[+d.row])
  if('list'in d)return group()
  if('focus'in d){close();model.focus(list[0]);return}
  if('kind'in d)selected.has(d.kind)?selected.delete(d.kind):selected.add(d.kind)
  else if('all'in d)rows.forEach(p=>selected.add(p[3]))
  else if('none'in d)selected.clear()
  else if('mine'in d){
   mine=!mine;b.setAttribute('aria-pressed',mine)
   if(mine)selected.add('quest')
  }else return
  save('mapTypes',[...selected]);filter()
 }
 function choose(g){list=g.pins;group()}
 function nearby(p,base){
  const [width,height]=placeDistances[base]
  const radius=base==='factory'?16:base==='the-lab'?23:55
  const distance=row=>Math.hypot((row[0]-p[0])*width,(row[1]-p[1])*height)/100000
  const near=rows.filter(row=>distance(row)<=radius).sort((a,b)=>distance(a)-distance(b))
  list=near
  if(!list.length){show(p[3],'<p>В радиусе около '+radius+' м меток нет.</p>');return}
  const categories=Object.keys(kinds).filter(k=>near.some(row=>row[3]===k))
  show(p[3],'<small>В радиусе около '+radius+' м · все этажи</small><div class="choices nearby">'+categories.map(k=>'<button data-around="'+k+'" style="--ink:'+kinds[k][1]+'">'+symbol(k)+esc(kinds[k][0])+'<small>'+near.filter(row=>row[3]===k).length+'</small></button>').join('')+'</div>')
  for(const b of sheet.querySelectorAll('[data-around]'))b.onclick=()=>{
   list=near.filter(row=>row[3]===b.dataset.around)
   group()
  }
 }
 const guide=placeGuide({host,view,model,slug,signal,show,close,sheet,nearby})
 function paint(project,floor,scale){
  if(activeFloor!==floor){activeFloor=floor;close()}
  groups=[]
  const w=view.clientWidth,h=view.clientHeight,top=model.layers.length>1?77:17
  const grid=new Map(),cell=scale<1.35?55:44
  for(const p of visible){
   if(floor!=='all'&&p[2]!==+floor&&!(floor==='1'&&!p[2]&&['customs','shoreline','streets-of-tarkov','ground-zero','ground-zero-21'].includes(slug)))continue
   const pt=project(p),x=Math.round((pt.x+1)*w/2),y=Math.round((1-pt.y)*h/2)
   if(x<8||x>w-8||y<top||y>h-68)continue
   if((x<210&&y<top+54)||(scale>=1.65&&h>=330&&x>w-127&&y<top+108))continue
   const a=Math.floor(x/cell),b=Math.floor(y/cell)
   let found
   for(let i=a-1;i<=a+1&&!found;i++)for(let j=b-1;j<=b+1;j++){
    const near=grid.get(i*10000+j)
    if(near&&Math.abs(near.x-x)<cell&&Math.abs(near.y-y)<cell){found=near;break}
   }
   if(found){found.pins.push(p);continue}
   const entry={x,y,pins:[p]}
   groups.push(entry);grid.set(a*10000+b,entry)
  }
  guide.paint(project,floor,scale,groups,w,h)
  while(dots.children.length>groups.length)dots.lastChild.remove()
  groups.forEach(({x,y,pins},i)=>{
   let dot=dots.children[i]
   if(!dot){
    dot=document.createElement('button');dots.append(dot)
    dot.onclick=()=>choose(groups[i])
   }
   const k=pins[0][3],n=pins.length,tag=k+n+pins[0][4]
   const mixed=pins.some(p=>p[3]!==k)
   dot.classList.toggle('mixed',mixed)
   if(dot.dataset.tag!==tag){
    dot.dataset.tag=tag;dot.style.setProperty('--ink',kinds[k][1])
    dot.setAttribute('aria-label',n>1?'Группа · '+n:pins[0][4])
    dot.innerHTML=symbol(k)+(n>1?'<b>'+n+'</b>':'')
   }
   dot.style.transform='translate('+x+'px,'+y+'px) scale('+(scale<1.6?.79:1)+')'
  })
 }
 function tap(x,y){
  if(!sheet.hidden){close();return true}
  if(host.classList.contains('clean'))return false
  if(guide.tap(x,y))return true
  const hit=groups.find(g=>Math.abs(g.x-x)<=22&&Math.abs(g.y-y)<=22)
  if(hit)choose(hit)
  return !!hit||guide.anchor(x,y)
 }
 async function load(){
  layers.textContent='Метки…'
  try{
   const res=await fetch(mode+'-'+slug+'-pins.json',{signal})
   if(!res.ok)throw Error()
   rows=await res.json()
   if(signal.aborted)return
   available=new Set(rows.map(p=>p[3]))
   if(!read('mapTypes',null)&&!rows.some(p=>selected.has(p[3])))selected.add(rows[0]?.[3])
   loaded=true;filter()
  }catch{layers.textContent='Повторить'}
 }
 layers.onclick=()=>loaded?filters():load()
 model.markers(paint,tap)
 signal.addEventListener('abort',()=>host.remove(),{once:true})
 load()
}
