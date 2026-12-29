const planKey=()=> 'raid-'+(account||'local')+'-'+mode
const plan=()=>read(planKey(),{tasks:[],done:{},bag:{},compare:[]})
function pinTask(id){
 return '<button class="pin" data-task="'+id+'">'+(plan().tasks.includes(id)?'✓ В плане · убрать':'+ В план рейда')+'</button>'
}
function buy(i){
 const n=plan().bag[i.id]
 return '<button class="pin" data-buy="'+i.id+'">'+(n?'✓ В покупках · '+n+' шт.  /  +1':'+ В список покупок')+'</button>'
}
function compare(i){
 return '<button class="pin" data-compare="'+i.id+'">'+(plan().compare.includes(i.id)?'✓ В сравнении · убрать':'+ Сравнить в плане рейда')+'</button>'
}
function ticker(){
 const best=rows.filter(i=>price(i)&&quote(i)?.lastOfferCount>=5&&Number.isFinite(quote(i).changeLast48hPercent)&&price(i)>=(eur()?5:10000))
 const change=i=>quote(i).changeLast48hPercent
 best.sort((a,b)=>change(a)-change(b))
 if(best.length<6)return ''
 return '<div class="tape">'+[best[0],best.at(-1),best[1],best.at(-2),best[2],best.at(-3)].map(i=>
 '<button data-id="'+i.id+'">'+image(i)+'<span>'+esc(i.name)+'</span><b>'+money(price(i))+'</b><em class="'+(change(i)<0?'minus':'plus')+'">'+(change(i)>0?'+':'')+change(i).toFixed(1)+'%</em></button>').join('')+'</div>'
}
function raidView(){
 const p=plan(),tasks=p.tasks.map(id=>wiki.tasks.find(t=>t.id===id)).filter(Boolean)
 const bag=Object.keys(p.bag).map(id=>items.get(id)).filter(Boolean)
 const bullets=p.compare.map(id=>items.get(id)).filter(Boolean)
 const steps=tasks.flatMap(t=>t.steps.map((_,j)=>t.id+'-'+j))
 const count=steps.filter(k=>p.done[k]).length
 const cost=bag.reduce((s,i)=>s+p.bag[i.id]*price(i),0)
 const missing=bag.filter(i=>!price(i)).length
 const weight=bag.reduce((s,i)=>s+p.bag[i.id]*(i.weight||0),0)
 const keys=[...new Set(tasks.flatMap(t=>t.keys))]
 return '<div class="metrics"><div>Цели<b>'+count+' / '+steps.length+'</b></div><div>Покупки<b>'+money(cost)+'</b></div><div>Вес<b>'+weight.toFixed(1)+' кг</b></div></div>'+
 '<div class="shortcuts">'+[0,6,3,5].map(j=>'<button data-guide="'+j+'">'+photo(covers[j])+'<span>'+atlas[j]+'</span></button>').join('')+'</div>'+
 kappaProgress()+'<h3>Задания <button data-guide="6">+ Добавить</button></h3>'+
 (tasks.length?tasks.map(t=>{
  const m=wiki.maps.find(m=>m.name===t.map)
  return '<article class="mission"><div>'+photo(t.img)+'<b>'+esc(t.name)+'<small>'+esc([t.npc,t.map,t.xp&&t.xp+' XP'].filter(Boolean).join(' · '))+'</small></b></div>'+
  t.steps.map((s,j)=>{const k=t.id+'-'+j;return '<button class="step" data-step="'+k+'" aria-pressed="'+!!p.done[k]+'"><i>'+(p.done[k]?'✓':'')+'</i>'+esc(s)+'</button>'}).join('')+
  (m?mapButton(m):'')+pinTask(t.id)+'</article>'
 }).join(''):'<p>Добавьте задания из справочника. Здесь появятся цели, нужные ключи и карты локаций.</p>')+
 section('Ключи для заданий',related(keys))+
 '<h3>Покупки <button data-tab="0">+ Предмет</button></h3>'+
 (bag.length?bag.map(i=>'<div class="purchase"><button data-id="'+i.id+'">'+image(i)+'<span>'+esc(i.name)+'<small>'+(price(i)?money(price(i)*p.bag[i.id]):'Нет цены')+'</small></span></button><button data-less="'+i.id+'" aria-label="Уменьшить">−</button>'+p.bag[i.id]+'<button data-buy="'+i.id+'" aria-label="Добавить">+</button></div>').join('')+
 '<small>По минимуму барахолки · без учёта запасов'+(missing?' · без цены: '+missing:'')+(bag.some(i=>!i.weight)?' · вес неполный':'')+'</small>':'<p>Откройте предмет на барахолке и добавьте его в список, чтобы рассчитать бюджет и вес.</p>')+
 '<h3>Баллистика <button data-guide="3">+ Патрон</button></h3>'+
 (bullets.length?'<div class="ballistics"><small>Патрон / цена</small><small>Урон</small><small>Проб.</small><small>м/с</small><span></span>'+bullets.map(i=>'<button data-id="'+i.id+'">'+esc(i.name)+'<small>'+money(price(i))+'</small></button>'+[0,1,3].map(n=>'<b class="'+(i.ammo[n]===Math.max(...bullets.map(x=>x.ammo[n]))?'active':'')+'">'+i.ammo[n]+(n===0&&i.ammo[4]>1?'×'+i.ammo[4]:'')+'</b>').join('')+'<button data-compare="'+i.id+'" aria-label="Убрать">×</button>').join('')+'</div>':'<p>Добавьте патроны из карточек, чтобы сравнить урон, пробитие, скорость и цену.</p>')+
 '<small>План сохраняется на этом устройстве · '+modes[mode]+'</small>'
}
function editRaid(b){
 const d=b.dataset,p=plan()
 if(d.craft!==undefined){
  for(const [id,n,tool] of wiki.crafts[+d.craft].parts)if(!tool)p.bag[id]=(p.bag[id]||0)+n
  b.textContent='✓ Добавлено  /  ещё один комплект'
 }else if(d.task||d.compare){
  const k=d.task?'tasks':'compare',id=d.task||d.compare
  p[k]=p[k].includes(id)?p[k].filter(x=>x!==id):[...p[k],id]
 }else if(d.step)p.done[d.step]=!p.done[d.step]
 else if(d.buy||d.less){
  const id=d.buy||d.less
  p.bag[id]=(p.bag[id]||0)+(d.buy?1:-1)
  if(p.bag[id]<=0)delete p.bag[id]
 }else return
 save(planKey(),p)
 if(tab===3)render()
 else if(d.step){
  b.closest('.collect').outerHTML=kappaGoal(wiki.Goals.find(g=>g.Code===d.step))
  $('#pulse').innerHTML=kappaProgress()
 }else if(d.task)b.outerHTML=pinTask(d.task)
 if(dialog.open&&(d.buy||d.compare))b.outerHTML=d.buy?buy(items.get(d.buy)):compare(items.get(d.compare))
}
function kappaProgress(){
 const goals=wiki.Goals.filter(g=>g.Kind==='Каппа'),p=plan()
 const n=goals.filter(g=>p.done[g.Code]).length
 return '<button class="kappa" data-guide="9">'+photo(covers[9])+'<span>Коллекционер · Каппа<b>'+n+' / '+goals.length+'</b><progress value="'+n+'" max="'+(goals.length||1)+'"></progress></span></button>'
}
function kappaGoal(g){
 const checked=!!plan().done[g.Code]
 return '<div class="collect">'+requirements(g)+'<button class="step" data-step="'+esc(g.Code)+'" aria-pressed="'+checked+'"><i>'+(checked?'✓':'')+'</i>'+(checked?'Собрано':'Отметить собранным')+'</button></div>'
}
function craftEstimate(c){
 const parts=c.parts.filter(r=>!r[2])
 const unit=id=>items.has(id)?price(items.get(id)):0
 const cost=parts.reduce((sum,[id,n])=>sum+unit(id)*n,0)
 const gross=unit(c.product)*c.count
 const diff=gross-cost
 const signed=n=>(n<0?'−':'+')+(n?money(Math.abs(n)):'0')
 return (parts.some(([id])=>!unit(id))||!gross?'<p>Недостаточно цен для расчёта разницы.</p>':
 pair('Расходники',money(cost))+pair('Продукция',money(gross))+pair('Разница',signed(diff))+(c.duration?pair('В час',signed(diff*3600/c.duration)):'')+'<small>По минимуму барахолки без комиссии, топлива и инструментов</small>')+
 (parts.length&&parts.every(([id])=>items.has(id))?'<button class="pin" data-craft="'+wiki.crafts.indexOf(c)+'">+ Расходники в покупки</button>':'')
}
