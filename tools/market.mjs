import {writeMarkers} from './markers.mjs'
import {buildIndex} from "./bot-index.mjs"
import {dossiers,stats} from './dossiers.mjs'
import {readFile,mkdir,cp,writeFile} from 'node:fs/promises'
import {execFileSync} from 'node:child_process'
const out='dist/mobile'
await mkdir(out,{recursive:true})
await cp('mini',out,{recursive:true})
const guide=JSON.parse(await readFile('Goals.json'))
const names={'54cb50c76803fa8b248b4571':'Прапор','54cb57776803fa99248b456e':'Терапевт','579dc571d53a0658a154fbec':'Скупщик','58330581ace78e27b8b10cee':'Лыжник','5935c25fb3acc3127c3d8cd9':'Миротворец','5a7c2eca46aef81a7ca2145d':'Механик','5ac3b934156ae10c4430e83c':'Барахольщик','5c0647fdd443bc2504c2d371':'Егерь'}
for(const mode of ['regular','pve','pvp-season']){
 const cache=new Map()
 const read=path=>{if(cache.has(path))return cache.get(path)
 const data=JSON.parse(execFileSync('curl',['--max-time','60','--retry','3','--compressed','-fsSL','https://json.tarkov.dev/'+mode+'/'+path],{maxBuffer:100000000})).data
 if(['maps','maps_ru','tasks','tasks_ru'].includes(path))cache.set(path,data)
 return data}
 await writeMarkers(read,out,mode)
 const {items,itemCategories}=read('items'),ru=read('items_ru'),en=read('items_en'),{prices}=read('prices')
 const rows=[]
 for(const i of Object.values(items)){
   const name=ru[i.name]||en[i.name]
   if(!name||!/^[a-f0-9]{24}$/.test(i.id))continue
   const cat=itemCategories[i.categories[0]]
   const offers=i.sellToTrader.filter(o=>o.priceRUB>0).sort((a,b)=>b.priceRUB-a.priceRUB).map(o=>[names[o.trader]||'Торговец',o.priceRUB])
   const p=i.properties
   const ammo=p?.propertiesType==='ItemPropertiesAmmo'?[p.damage,p.penetrationPower,p.armorDamage,p.initialSpeed,p.projectileCount]:undefined
   rows.push({ammo,stats:stats(p),weight:i.weight,uses:p?.propertiesType==='ItemPropertiesKey'?p.uses:undefined,id:i.id,name,aliases:[en[i.name],en[i.shortName],ru[i.shortName]].filter(Boolean).join(' '),cat:ru[cat?.name]||en[cat?.name]||'Прочее',types:i.types,w:i.width,h:i.height,offers})
 }
 if(rows.length<1000||!prices)throw Error('Incomplete catalog')
 await writeFile(out+'/'+mode+'.json',JSON.stringify({rows,prices}))
 await writeFile(out+'/'+mode+'.txt',buildIndex({rows,prices},mode))
 const stations=read('hideout'),loc=read('hideout_ru')
 const crafts=read('crafts').filter(c=>c.productItem?.item).map(c=>({
   product:c.productItem.item,count:c.productItem.count,duration:c.duration,
   station:(loc[stations[c.station]?.name]||stations[c.station]?.normalizedName||'Убежище')+' · ур. '+c.level,
   parts:c.requiredItems.map(r=>[r.item,r.count,!!r.attributes?.tool])
 }))
 await writeFile(out+'/'+mode+'-wiki.json',JSON.stringify({...guide[mode],crafts,...dossiers(read,stations,loc,names)}))
 console.log(mode,rows.length,Object.keys(prices).length)
}
