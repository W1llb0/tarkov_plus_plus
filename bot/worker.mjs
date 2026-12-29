import {normalize} from '../tools/bot-index.mjs'
const home='https://w1llb0.github.io/tarkov_plus_plus/'
const links={maps:['Локации и выходы',0],ammo:['Баллистика',3],keys:['Ключи',5],tasks:['Задания',6],craft:['Крафты',8],kappa:['Каппа',9],raid:['План рейда','raid'],market:['Барахолка','market']}
const modes={pvp:'regular',pve:'pve',season:'pvp-season',price:'regular'}
export const commands=Object.entries({start:'Открыть меню',price:'Цена по названию · PvP',pve:'Цена в PvE',season:'Цена в Season',...Object.fromEntries(Object.entries(links).map(([k,[v]])=>[k,v]))}).map(([command,description])=>({command,description}))
const button=(text,params)=>({text,web_app:{url:home+'?'+new URLSearchParams(params)}})
const menu=Object.values(links).map(([name,page])=>button(name,{page}))
const cache=new Map()
export async function catalog(mode){
 const old=cache.get(mode)
 if(old?.until>Date.now())return old.body
 const res=await fetch(home+mode+'.txt',{signal:AbortSignal.timeout(6000)})
 if(!res.ok)throw Error('catalog')
 const body=await res.text()
 if(!body.includes('\t{"id":'))throw Error('catalog format')
 cache.set(mode,{body,until:Date.now()+900000})
 return body
}
export function lookup(index,q){
 const hits=[]
 for(let pos=0;(pos=index.indexOf(q,pos))!==-1;){
  const start=index.lastIndexOf('\n',pos)+1,tab=index.indexOf('\t',start)
  const end=index.indexOf('\n',pos)
  if(pos<tab){
   const names=index.slice(start,tab).split(' ')
   const rank=names[0]===q?0:names.includes(q)?1:names[0].startsWith(q)?2:3
   hits.push({rank,start:tab+1,end:end<0?index.length:end,size:names[0].length})
  }
  if(end<0)break
  pos=end+1
 }
 hits.sort((a,b)=>a.rank-b.rank||a.size-b.size)
 return hits.slice(0,hits[0]?.rank===0?1:3).map(h=>JSON.parse(index.slice(h.start,h.end)))
}
async function describe(i,mode){
 const season=mode==='pvp-season'
 if(!i.banned)try{
  const res=await fetch('https://json.tarkov.dev/'+mode+'/prices/'+i.id,{signal:AbortSignal.timeout(4500)})
  const p=(await res.json()).data.findLast(x=>x.currency===(season?'EUR':'RUB')&&x.priceMin>0)
  if(p&&(!i.time||p.timestamp>=Date.parse(i.time))){i.price=p.priceMin;i.time=p.timestamp}
 }catch{}
 const money=v=>Math.round(v).toLocaleString('ru-RU')+(season?' €':' ₽')
 const age=i.time?Math.max(0,Math.floor((Date.now()-new Date(i.time))/60000)):null
 return [i.name,i.banned?'Запрет на барахолке':i.price?'Барахолка  '+money(i.price)+(age!=null?' · '+(age<60?age+' мин':Math.floor(age/60)+' ч')+' назад':''):'Нет цены',
 !i.banned&&i.price&&i.slots>1?'За ячейку  '+money(i.price/i.slots):'',
 i.seller&&i.seller[0]+'  '+i.seller[1].toLocaleString('ru-RU')+' ₽',
 i.ammo&&'Урон '+i.ammo[0]+' · Пробитие '+i.ammo[1]+' · '+i.ammo[3]+' м/с'].filter(Boolean).join('\n')
}
export async function answer(message,get=catalog){
 if(message?.chat?.type!=='private'||!message.text)return
 const [,cmd='price',query]=message.text.trim().match(/^(?:\/(\w+)(?:@\w+)?\s*)?([\s\S]*)$/)
 const reply=(text,...inline_keyboard)=>({chat_id:message.chat.id,text,reply_markup:{inline_keyboard}})
 if(Object.hasOwn(links,cmd))return reply(links[cmd][0],[button('Открыть',{page:links[cmd][1]})])
 if(!Object.hasOwn(modes,cmd))return reply('ТАРКОВ ++  /  Полевой терминал\n\nПришли название на русском или английском, например LEDX или M855. По умолчанию ищу в PvP.\n\n/pve болты  ·  /season LEDX\n\nВ плане рейда можно собрать задания, отметить цели и посчитать бюджет.',[menu[7],menu[6]],[menu[0],menu[1]],[menu[3],menu[2]],[menu[4],menu[5]])
 const mode=modes[cmd],q=normalize(query)
 const open=[button('Открыть барахолку',{mode})]
 if(q.length<2||q.length>100)return reply('Введи название от 2 до 100 символов. Например /'+cmd+' LEDX',open)
 try{
  const found=lookup(await get(mode),q)
  if(!found.length)return reply('Не нашёл. Попробуй короткое название или индекс модели.',open)
  return reply(({regular:'PvP',pve:'PvE','pvp-season':'Season'})[mode]+'  /  Tarkov.dev\n\n'+(await Promise.all(found.map(i=>describe(i,mode)))).join('\n\n'),...found.map(i=>[button(i.name.slice(0,52),{mode,item:i.id})]))
 }catch{return reply('Каталог временно недоступен. Попробуй ещё раз позже.',open)}
}
export async function telegram(token,method,data){
 const r=await fetch('https://api.telegram.org/bot'+token+'/'+method,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data),signal:AbortSignal.timeout(35000)})
 if(!r.ok)throw Error(String(r.status))
 return (await r.json()).result
}
export default {async fetch(req,env){
 if(!env.WEBHOOK_SECRET||req.method!=='POST'||req.headers.get('X-Telegram-Bot-Api-Secret-Token')!==env.WEBHOOK_SECRET)return new Response(null,{status:403})
 const out=await answer((await req.json()).message)
 return out?Response.json({method:'sendMessage',...out}):new Response('ok')
}}
