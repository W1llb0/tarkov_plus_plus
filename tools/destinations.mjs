// Run after tools/market.mjs. Same extents and Labs fit as tools/markers.mjs.
import {readFileSync, writeFileSync} from 'node:fs'
const read=path=>JSON.parse(readFileSync(path,'utf8'))
const result={}
const source=process.argv[2]?read(process.argv[2]):await (await fetch('https://json.tarkov.dev/regular/maps')).json()
const tasks=(process.argv[3]?read(process.argv[3]):await (await fetch('https://json.tarkov.dev/regular/tasks')).json()).data.tasks
const maps=Object.values(source.data.maps)
const anchors=read('mini/plans/places.json')
const items=new Map(read('dist/mobile/regular.json').rows.map(i=>[i.id,i.name]))
for(const [key,{bounds:[[x1,z1],[x2,z2]],rotation}] of Object.entries(read('tools/map-bounds.json'))){
 const rows=new Map()
 const locks=maps.find(m=>m.normalizedName===key).locks.filter(l=>l.lockType==='door')
 for(const [index,mode] of ['regular','pve','pvp-season'].entries()){
  const pins=read('dist/mobile/'+mode+'-'+key+'-pins.json')
  for(const [a,b,level,type,label,detail,ids,task] of pins){
   if(!['quest','exit','power','danger','route','lock'].includes(type))continue
   const name=type==='lock'?(items.get(ids[0])||'Запертая дверь'):label
   const info=type==='lock'?('Дверь'+(detail?' · '+detail:'')):type==='exit'?detail.split(' · ')[0]:detail.includes('_DESC')?'Переход':detail
   const id=JSON.stringify([a,b,level,type,name,info])
   if(!rows.has(id)){
    let u=a/1e5,v=b/1e5
    let [s,t]=rotation===90?[v,1-u]:[u,v]
    const x=key==='the-lab'?(v*586-873)/3:x1+s*(x2-x1)
    const z=key==='the-lab'?(u*720-1433)/3.25:z1+t*(z2-z1)
    const dist=l=>Math.hypot(x-l.position.x,z-l.position.z)
    const lock=type==='lock'?locks.find(l=>l.key===ids[0]&&dist(l)<.1):null
    if(type==='lock'&&!lock)continue
    const scale=key==='the-lab'?[720/3.25,586/3]:rotation===90?[z2-z1,x2-x1]:[x2-x1,z2-z1]
    const nearby=anchors[key].map(([i,j,,title])=>[Math.hypot((u-i/1e5)*scale[0],(v-j/1e5)*scale[1]),title]).sort((a,b)=>a[0]-b[0])[0]
    const points=type==='quest'?(tasks[task]?.objectives||[]).flatMap(o=>[...(o.zones||[]).map(l=>l.position),...(o.possibleLocations||[]).flatMap(l=>l.positions)]).filter(p=>p&&Math.hypot(p.x-x,p.z-z)<.03):[]
    const hint=nearby&&nearby[0]<90?'Ориентир: '+nearby[1]+' (~'+Math.round(nearby[0])+' м)':''
    rows.set(id,{Hint:hint,Height:lock?.position.y??(points.length&&points.every(p=>Math.abs(p.y-points[0].y)<1)?points[0].y:null),Type:type,Name:name,Info:info,Exit:type==='exit',Floor:level,U:u,V:v,X:+x.toFixed(2),Z:+z.toFixed(2),Modes:0})
   }
   rows.get(id).Modes|=1<<index
  }
 }
 result[key]=[...rows.values()]
 console.log(key,rows.size)
}
writeFileSync('Atlas/destinations.json',JSON.stringify(result))
