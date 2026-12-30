'use strict'
const $=s=>document.querySelector(s), tg=window.Telegram?.WebApp
const dialog=$('dialog'), search=$('#query'), list=$('#list'), summary=$('#summary')
const modes={regular:'PvP',pve:'PvE','pvp-season':'Season'}
const paths={raid:'M12 2v5m0 10v5M2 12h5m10 0h5M20 12a8 8 0 1 1-16 0 8 8 0 1 1 16 0M11 12h2',
 star:'M12 2l3 6.4 7 1-5 5 1.2 7L12 18l-6.2 3.4L7 14.4l-5-5 7-1Z',
 refresh:'M21 5v6h-6 M21 11a9 9 0 1 0-2 7',
 market:'M3 9h18l-2-6H5L3 9Zm1 1v11h16V10M9 21v-7h6v7M9 4 8 9m7-5 1 5',
 wiki:'M12 6Q7 3 2 5v15q5-2 10 1 5-3 10-1V5q-5-2-10 1v15',
 glass:'M17 17l5 5M18 10a8 8 0 1 1-16 0 8 8 0 1 1 16 0',
 close:'M5 5l14 14M19 5 5 19'}
function icon(k,fill=false){return '<svg width="21" height="21" viewBox="0 0 24 24" fill="'+(fill?'currentColor':'none')+'" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="'+paths[k]+'"/></svg>'}
const esc=s=>String(s??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;')
const key=s=>s.toLowerCase().replace(/ё/g,'е').replace(/[^a-zа-я0-9]/g,'')
function read(k,d){try{return JSON.parse(localStorage.getItem('tpp-'+k))??d}catch{return d}}
function save(k,v){try{localStorage.setItem('tpp-'+k,JSON.stringify(v))}catch{$('#status').textContent='Хранилище недоступно. Изменения могут потеряться после закрытия.'}}
const tabs=['Барахолка','Избранное','Справочник','План рейда']
const groups=['Все','Бартер','Оружие','Патроны','Ключи','Медицина','Экипировка','Моды','Провизия','Контейнеры']
const tags=['','barter','gun','ammo','keys','meds','wearable','mods','provisions','container']
let mode=read('mode','regular'),tab=0,filter=0,sort=0,limit=35,epoch=0,detail=0,loading=false
let rows=[],items=new Map(),prices={},favorites=new Set(),wiki,controller,results=[]
const eur=()=>mode==='pvp-season'
const currency=()=>eur()?'EUR':'RUB'
const money=(n,unit=eur()?'€':'₽')=>n>0?Math.round(n).toLocaleString('ru-RU')+' '+unit:'—'
const rub=n=>money(n,'₽')
const quote=i=>prices[i.id]?.[currency()]
const price=i=>i.types.includes('noFlea')?0:quote(i)?.lastLowPrice||0
document.addEventListener('error',e=>{const el=e.target
 if(!(el instanceof HTMLImageElement)||el.closest('.viewer'))return
 if(el.src.endsWith('-icon.webp'))el.src=el.src.replace('-icon.webp','-image.webp')
 else if(!el.src.endsWith('avatar.jpg'))el.src='avatar.jpg'
 else el.style.visibility='hidden'},true)
const image=(i,big=false)=>'<img loading="lazy" alt="" class="'+(big?'':'thumb')+'" src="https://assets.tarkov.dev/'+i.id+(big?'-image.webp':'-icon.webp')+'">'
const pair=(n,v)=>'<div class="pair"><span>'+esc(n)+'</span><b>'+esc(v)+'</b></div>'
function age(stamp){
 const m=Math.max(0,Math.floor((Date.now()-Date.parse(stamp))/60000))
 return !Number.isFinite(m)?'Без даты':m<1?'Сейчас':m<60?m+' мин назад':m<1440?Math.floor(m/60)+' ч назад':Math.floor(m/1440)+' дн назад'
}
function mark(i){const on=favorites.has(i.id);return '<button class="mark '+(on?'on':'')+'" data-star="'+i.id+'" aria-label="Избранное" aria-pressed="'+on+'">'+icon('star',on)+'</button>'}
function row(i){
 const p=price(i),a=tab===2&&filter===3&&i.ammo
 const note=a?'Урон '+i.ammo[0]+' · Скорость '+i.ammo[3]+' м/с':tab===2&&filter===5?wiki?.Doors[i.id]||'Ключ':i.cat
 const value=a?i.ammo[1]:p?money(p):i.types.includes('noFlea')?'Запрет':'—'
 const change=quote(i)?.changeLast48hPercent
 const trend=tab!==2&&p&&Number.isFinite(change)&&change!==0?'<em class="'+(change<0?'minus':'plus')+'">'+(change>0?'↗ ':'↘ ')+Math.abs(change).toFixed(1)+'% · 48ч</em>':''
 return '<div class="row"><button class="item" data-id="'+i.id+'">'+image(i)+'<span><span class="name">'+esc(i.name)+'</span><small>'+esc(note)+'</small></span><span class="amount"><b>'+value+'</b>'+trend+'<small>'+(a?'Пробитие':p?age(quote(i).lastScan):'Нет цены')+'</small></span></button>'+mark(i)+'</div>'
}
function part(id,count,tool=false){
 const i=items.get(id)
 return i?'<button class="part" data-id="'+id+'">'+image(i)+'<span>'+esc(i.name)+'</span>'+(tool?'инструмент':'× '+count)+'</button>':'<small>Нет данных о предмете</small>'
}
function requirements(g){
 return (g.Fir?'<small>Найти в рейде</small>':'')+g.Ids.map(id=>part(id,g.Count)).join('<small>или</small>')
}
function controls(){
 renderCloud();backState()
 const inside=tab===2&&filter>=0
 document.body.dataset.view=tab===3?"raid":inside?'chapter':tab===2?'index':'market'
 $('#back').hidden=!inside
 $('#issue').textContent=tab===3?'ПОДГОТОВКА  /  '+modes[mode]:inside?'':tab===2?'12 РАЗДЕЛОВ':tab===1?'ЛИЧНАЯ ПОДБОРКА':'ТОРГОВЫЙ ТЕРМИНАЛ'
 $('#title').textContent=inside?atlas[filter]:tabs[tab]
 $('nav').innerHTML=tabs.map((t,j)=>'<button data-tab="'+j+'" class="'+(j===tab?'active':'')+'">'+icon(['market','star','wiki','raid'][j])+t+'</button>').join('')
 document.querySelectorAll('[data-mode]').forEach(b=>b.classList.toggle('active',b.dataset.mode===mode))
 $('#filters').innerHTML=(tab>=2?[]:groups).map((g,j)=>'<button data-filter="'+j+'" class="'+(j===filter?'active':'')+'">'+g+'</button>').join('')
 const active=$('#filters .active')
 $('#filters').scrollLeft=active?Math.max(0,active.offsetLeft-48):0
 search.placeholder=tab===2?'Название или предмет':'Предмет, модель или калибр'
}
function render(){
 const q=key(search.value),book=tab===2, sections=book&&!categories[filter]
 $('#pulse').innerHTML=book&&filter===9&&wiki?kappaProgress():tab===0&&!q&&!filter&&rows.length?ticker():''
 if(!rows.length){summary.innerHTML='';list.innerHTML='<div class="empty">'+(loading?'Загружаем каталог…':'Каталог недоступен. Нажмите ↻ для повтора.')+'</div>';return}
 if((book||tab===3)&&!wiki?.maps){summary.innerHTML='';list.innerHTML='<div class="empty">'+(loading?'Загружаем справочник…':'Данные недоступны. Нажмите ↻ для повтора.')+'</div>';return}
 if(tab===3){summary.innerHTML='';list.innerHTML=raidView();return}
 if(book&&filter===-1){summary.innerHTML='';list.innerHTML=directory();return}
 let sorts=['По умолчанию','Сначала дешевле','Сначала дороже','По названию','Цена за ячейку','Сначала свежие']
 if(book&&filter===3)sorts.push('Пробитие','Урон')
 if(sections)results=records(q)
 else{
  results=rows.filter(i=>{
   if(tab===1&&!favorites.has(i.id))return false
   if(book?!matches(i,filter):filter&&!i.types.includes(tags[filter]))return false
   return !q||i.search.includes(q)||key(i.cat).includes(q)||(book&&filter===5&&key(wiki?.Doors[i.id]||'').includes(q))
  })
  const value=[null,i=>price(i)||Infinity,i=>-price(i),null,i=>-price(i)/(i.w*i.h),i=>-Date.parse(quote(i)?.lastScan||'1970-01-01'),i=>-i.ammo[1],i=>-i.ammo[0]][sort]
  results.sort((a,b)=>sort===3?a.name.localeCompare(b.name,'ru'):sort?value(a)-value(b):
   (q?Number(b.search.startsWith(q))-Number(a.search.startsWith(q)):0)||Number(!price(a))-Number(!price(b))||a.rank-b.rank)
 }
 summary.innerHTML='<span>Найдено · '+results.length+'</span>'+(sections?'<span>'+atlas[filter]+'</span>':'<select aria-label="Сортировка">'+sorts.map((s,j)=>'<option value="'+j+'" '+(sort===j?'selected':'')+'>'+s+'</option>').join('')+'</select>')
 list.innerHTML=results.length?'':'<div class="empty">'+(tab===1&&!favorites.size?'Нажмите звезду рядом с предметом, чтобы сохранить его здесь.':sections&&!wiki?'Нет данных справочника':'Ничего не найдено. Измените запрос или категорию.')+'</div>'
 append(0)
}
function append(start){
 $('#more')?.remove()
 list.insertAdjacentHTML('beforeend',results.slice(start,limit).map(r=>typeof r==='function'?r():row(r)).join('')+(limit<results.length?'<button id="more">Показать ещё</button>':''))
}
async function json(url,signal){
 const res=await fetch(url,{signal,credentials:'omit'})
 if(!res.ok)throw Error(res.status)
 return res.json()
}
async function load(m){
 const n=++epoch
 controller?.abort()
 controller=new AbortController()
 const signal=controller.signal
 const changed=mode!==m||!rows.length
 mode=m;save('mode',m);favorites=new Set(read(favoriteKey(m),[]));$('#syncNote').textContent='';synchronize(m)
 if(changed){rows=[];items.clear();wiki=null;prices={}}
 loading=true;$('#refresh').disabled=true;$('#status').textContent=''
 controls();render()
 const timer=setTimeout(()=>controller.abort(),30000)
 try{
  if(changed){
   const data=await json(m+'.json',signal)
   if(n!==epoch)return
   prices=data.prices
   const featured=['Видеокарта','LEDX','Газоанализатор','Болты','Гофрированный шланг','Набор инструментов','Водяной фильтр','Кабель питания']
   rows=data.rows.map(i=>{
    const j=featured.findIndex(s=>i.name===s||s==='LEDX'&&i.name.includes(s))
    return {...i,rank:j<0?100:j,search:key(i.name+' '+i.aliases)}
   })
   items=new Map(rows.map(i=>[i.id,i]));render()
  }
  const [book,latest]=await Promise.allSettled([json(m+'-wiki.json',signal),json('https://json.tarkov.dev/'+m+'/prices',signal)])
  if(n!==epoch)return
  if(book.value)wiki=book.value
  if(latest.value?.data?.prices)prices=latest.value.data.prices
  $('#status').textContent=[!wiki?'Справочник недоступен.':'',!latest.value?'Показаны сохранённые цены.':'',eur()?'Сезонные цены в евро. Покрытие ограничено.':''].filter(Boolean).join(' ')
 }catch{if(n===epoch)$('#status').textContent='Ошибка подключения.'}
 finally{clearTimeout(timer);if(n===epoch){loading=false;$('#refresh').disabled=false;render()}}
}
function graph(points){
 const data=points.filter(p=>p.currency===currency()&&p.priceMin>0).slice(-80)
 if(data.length<2)return '<small>Недостаточно данных для графика</small>'
 const values=data.map(p=>p.priceMin),lo=Math.min(...values),hi=Math.max(...values)
 const line=values.map((p,j)=>j*320/(values.length-1)+','+(hi===lo?55:103-96*(p-lo)/(hi-lo))).join(' ')
 const date=p=>new Date(p.timestamp).toLocaleDateString('ru-RU')
 return '<svg class="chart" role="img" aria-label="Минимальные цены" viewBox="0 0 320 110" preserveAspectRatio="none"><polygon points="0,110 '+line+' 320,110" fill="#eabb7216"/><polyline points="'+line+'" stroke="#eabb72" fill="none" stroke-width="2"/></svg><small>'+date(data[0])+' — '+date(data.at(-1))+' · '+money(lo)+' – '+money(hi)+'</small>'
}
function offers(data){
 const levels=data.supplyPressure?.filter(r=>r.totalUnits>0&&r.price>0).sort((a,b)=>a.price-b.price)
 if(!levels?.length)return '<small>Нет данных о предложениях</small>'
 const max=Math.max(...levels.map(r=>r.totalUnits))
 const warn=data.price?.isStale||data.price?.isLowConfidence||data.price?.minPrice!==levels[0].price
 return '<small class="'+(warn?'low':'')+'">'+age(data.price?.updatedAt)+' · '+(warn?'Есть расхождения или устаревшие данные. ':'')+'Наличие в игре может измениться.</small>'+
 '<div class="tools">Штук <input id="qty" aria-label="Количество" type="number" inputmode="numeric" min="1" value="1"><output></output></div>'+
 levels.map(r=>'<details><summary class="level" style="--depth:'+Math.round(100*r.totalUnits/max)+'%">'+rub(r.price)+' · '+r.totalUnits+' шт. · лотов '+r.offers+'</summary><small>В каждом лоте, шт. · '+esc(r.offerCounts?.join(', '))+'</small></details>').join('')
}
function calculate(levels){
 const qty=$('#qty')
 if(!qty)return
 let n=Number(qty.value),total=0
 if(!Number.isSafeInteger(n)||n<1){$('output').textContent='Введите количество';return}
 for(const r of levels.slice().sort((a,b)=>a.price-b.price)){
  if(!(r.price>0&&r.totalUnits>0))continue
  const take=Math.min(n,r.totalUnits);n-=take;total+=take*r.price
 }
 $('output').textContent=n?'Не хватает '+n+' шт.':'≈ '+rub(total)
}
let requests
function show(i){
 if(!i)return
 const token=++detail
 requests?.abort()
 requests=new AbortController()
 const signal=requests.signal,timeout=setTimeout(()=>{if(detail===token)requests.abort()},16000)
 const p=price(i),a=i.ammo,q=quote(i)
 const goals=wiki?.Goals.filter(g=>g.Ids.includes(i.id))||[]
 dialog.innerHTML='<div class="top"><span>'+modes[mode]+' / '+esc(i.cat)+'</span>'+mark(i)+'<button id="close" aria-label="Закрыть">'+icon('close')+'</button></div>'+
 '<div class="hero">'+image(i,true)+'<div><h2>'+esc(i.name)+'</h2><small>'+i.w+' × '+i.h+' яч.</small></div></div>'+
 buy(i)+(a?compare(i):'')+
 pair('Барахолка',i.types.includes('noFlea')?'Запрещено':p?money(p):'Нет цены')+
 (p?'<small>'+age(q.lastScan)+' · предложений '+(q.lastOfferCount??'—')+'</small>'+pair('Средняя за сутки',money(q.avg24hPrice))+pair('За ячейку',money(p/(i.w*i.h))):'')+
 (a?'<h3>Баллистика</h3>'+meter('Урон'+(a[4]>1?' × '+a[4]:''),a[0],200)+meter('Пробитие',a[1],100)+meter('Урон броне, %',a[2],100)+pair('Скорость',a[3]+' м/с'):'')+
 section('Характеристики',(i.stats||[]).map(([k,v])=>pair(k,v)).join('')+(i.weight?pair('Вес',i.weight+' кг'):''))+
 (i.uses?pair('Ресурс ключа',i.uses):'')+(wiki?.Doors[i.id]?'<p>'+esc(wiki.Doors[i.id])+'</p>':'')+
 (i.types.includes('noFlea')?'':'<h3>История минимума</h3><div id="chart">Загрузка…</div><h3>Предложения · снимок</h3><div id="levels">Загрузка…</div>')+
 (i.offers.length?'<h3>Продажа торговцам · эквивалент</h3>'+i.offers.map(([n,v])=>pair(n,rub(v))).join(''):'')+
 (goals.length?'<h3>Где нужен</h3>'+goals.map(g=>pair(g.Kind+' / '+g.Target+(g.Fir?' · из рейда':'')+(g.Ids.length>1?' · один из вариантов':''),'× '+g.Count)).join(''):'')
 if(!dialog.open)dialog.showModal()
 dialog.scrollTop=0
 if(tg?.isVersionAtLeast('6.1'))tg.BackButton.show()
 if(!$('#chart')){clearTimeout(timeout);return}
 const history=json('https://json.tarkov.dev/'+mode+'/prices/'+i.id,signal)
 const supply=eur()?Promise.resolve(null):json('https://api.tarkov-stammtisch.de/api/fleaprice/item/'+i.id+'?game='+(mode==='regular'?'eft':'pve'),signal)
 Promise.allSettled([history,supply]).then(([h,s])=>{
  clearTimeout(timeout)
  if(token!==detail)return
  $('#chart').innerHTML=Array.isArray(h.value?.data)?graph(h.value.data):'<small>История недоступна</small>'
  $('#levels').innerHTML=eur()?'<small>Распределение лотов в евро недоступно</small>':s.value?offers(s.value):'<small>Источник предложений не отвечает</small>'
  if($('#qty')){$('#qty').oninput=()=>calculate(s.value.supplyPressure);calculate(s.value.supplyPressure)}
 })
}
function backState(){
 if(tg?.isVersionAtLeast('6.1')){
  if(dialog.open||tab===2&&filter>=0)tg.BackButton.show()
  else tg.BackButton.hide()
 }
}
dialog.onclose=()=>{detail++;requests?.abort();backState()}
function reset(){limit=35;sort=0;search.value='';controls();render();window.scrollTo(0,0)}
document.addEventListener('click',e=>{
 const b=e.target.closest('button')
 if(!b)return
 const d=b.dataset
 editRaid(b)
 if(d.mode&&d.mode!==mode){load(d.mode);reset()}
 if(d.tab!==undefined){tab=+d.tab;filter=tab===2?-1:0;reset()}
 if(d.filter!==undefined){filter=+d.filter;sort=0;limit=35;controls();render()}
 if((d.guide!==undefined&&!(tab===2&&filter===+d.guide))||b.id==='back'){tab=2;filter=b.id==='back'?-1:+d.guide;reset()}
 if(d.boss){filter=1;reset();search.value=wiki.bosses.find(x=>x.id===d.boss).name;render();list.querySelector('details').open=true}
 if(d.map)openMap(d.map,d.place,d.model?'model':'2d',d.slug)
 if(d.id)show(items.get(d.id))
 if(d.star){
  if(favorites.has(d.star))favorites.delete(d.star);else favorites.add(d.star)
  remember(d.star)
  document.querySelectorAll('[data-star="'+d.star+'"]').forEach(x=>x.outerHTML=mark(items.get(d.star)))
  if(tab===1)render()
 }
 if(b.id==='cloud')switchCloud()
 if(b.id==='more'){const start=limit;limit+=35;append(start)}
 if(b.id==='refresh')load(mode)
 if(b.id==='close')dialog.close()
})
search.oninput=()=>{limit=35;render()}
summary.onchange=e=>{sort=+e.target.value;limit=35;render()}
$('#glass').innerHTML=icon('glass');$('#refresh').innerHTML=icon('refresh')
if(tg){
 tg.ready();tg.expand()
 if(tg.isVersionAtLeast('6.1'))tg.BackButton.onClick(()=>{if(dialog.open)dialog.close();else if(tab===2&&filter>=0){filter=-1;reset()}})
}
document.addEventListener('visibilitychange',()=>{if(!document.hidden)synchronize(mode)})
const params=new URLSearchParams(location.search),page=params.get('page')
if(page==='raid')tab=3
else if(page&&/^(?:[0-9]|1[01])$/.test(page)){tab=2;filter=+page}
const requested=params.get('mode')
load(Object.hasOwn(modes,requested)?requested:Object.hasOwn(modes,mode)?mode:'regular').then(()=>{
 if(epoch===1&&params.has('item')&&!dialog.open&&tab===0&&!search.value)show(items.get(params.get('item')))
})
