// Run after tools/market.mjs. Same extents and Labs fit as tools/markers.mjs.
import {readFileSync, writeFileSync} from 'node:fs'
const read=path=>JSON.parse(readFileSync(path,'utf8'))
const result={}
for(const [key,{bounds:[[x1,z1],[x2,z2]],rotation}] of Object.entries(read('tools/map-bounds.json'))){
 const rows=new Map()
 for(const [index,mode] of ['regular','pve','pvp-season'].entries()){
  const pins=read('dist/mobile/'+mode+'-'+key+'-pins.json')
  for(const [a,b,level,type,name,detail] of pins){
   if(!['quest','exit','power','danger','route'].includes(type))continue
   const info=type==='exit'?detail.split(' · ')[0]:detail.includes('_DESC')?'Переход':detail
   const id=JSON.stringify([a,b,level,type,name,info])
   if(!rows.has(id)){
    let u=a/1e5,v=b/1e5
    let [s,t]=rotation===90?[v,1-u]:[u,v]
    const x=key==='the-lab'?(v*586-873)/3:x1+s*(x2-x1)
    const z=key==='the-lab'?(u*720-1433)/3.25:z1+t*(z2-z1)
    rows.set(id,{Type:type,Name:name,Info:info,Exit:type==='exit',Floor:level,U:u,V:v,X:+x.toFixed(2),Z:+z.toFixed(2),Modes:0})
   }
   rows.get(id).Modes|=1<<index
  }
 }
 result[key]=[...rows.values()]
 console.log(key,rows.size)
}
writeFileSync('Atlas/destinations.json',JSON.stringify(result))
