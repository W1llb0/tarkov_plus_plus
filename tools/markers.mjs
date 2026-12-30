import {readFile,writeFile} from 'node:fs/promises'
// World-space extents from https://github.com/the-hideout/tarkov-dev/blob/main/src/data/maps.json
const calibration=JSON.parse(await readFile(new URL('./map-bounds.json',import.meta.url)))
const aliases={'night-factory':'factory','ground-zero-21':'ground-zero','ground-zero-tutorial':'ground-zero','the-lab-dark':'the-lab'}
const between=(v,a,b)=>v>=Math.min(a,b)&&v<=Math.max(a,b)
function locate(slug,{x,y,z},type){
 const {bounds:[[x1,z1],[x2,z2]],rotation,layers}=calibration[slug]
 let level=0
 for(const [floor,[lo,hi],boxes] of layers){
  if(y>=lo&&y<hi&&(!boxes||boxes.some(([[a,b],[c,d]])=>between(x,a,c)&&between(z,b,d))))level=floor
 }
 let u=(x1-x)/(x1-x2),v=(z-z1)/(z2-z1)
 if(rotation===90)[u,v]=[1-v,u]
 // Labs uses a separate stylised plan. Fit the red, yellow, blue and black keycard doors.
 if(slug==='the-lab'){
  u=(z*3.25+1433)/720
  v=(x*3+873)/586
 }
 const margin=type==='exit'||type==='route'?.14:0
 if(!(u>=-margin&&u<=1+margin&&v>=-margin&&v<=1+margin))return null
 return [Math.round(u*100000),Math.round(v*100000),level]
}
const factions={pmc:'ЧВК',scav:'Дикие',shared:'Совместный',all:'ЧВК и Дикие'}
export async function writeMarkers(read,out,mode){
 const {maps,mobs,lootContainers}=read('maps'),ru=read('maps_ru'),tr=read('tasks_ru')
 const tasks=Object.values(read('tasks').tasks)
 for(const m of Object.values(maps)){
  const slug=aliases[m.normalizedName]||m.normalizedName
  if(!Object.hasOwn(calibration,slug))continue
  const pins=[],seen=new Set()
  function add(pos,type,label,info='',ids=[],task=''){
   const point=pos&&locate(slug,pos,type)
   if(!point)return
   const row=[...point,type,label,info,ids,task]
   const key=JSON.stringify(row)
   if(!seen.has(key)){pins.push(row);seen.add(key)}
  }
  for(const e of m.extracts){
   const switches=(e.switches||[]).map(id=>m.switches.find(s=>s.id===id)).filter(Boolean)
   add(e.position,'exit',ru[e.name]||e.name,[factions[e.faction],switches.length?'Связан с переключателем: '+switches.map(s=>ru[s.name]||'питание').join(', '):'', 'Доступность проверьте в списке выходов рейда.'].filter(Boolean).join(' · '))
  }
  for(const s of m.spawns){
   if(!s.categories.some(c=>['player','all'].includes(c)))continue
   const side=s.sides.find(k=>factions[k])
   if(side)add(s.position,side==='scav'?'scav':'spawn','Старт · '+factions[side],ru[s.zoneName]||'Возможная точка начала рейда')
  }
  for(const b of m.bosses){
   if(!b.mob.startsWith('boss'))continue
   for(const zone of b.spawnLocations){
    const ps=zone.positions||[]
    if(!ps.length)continue
    const dist=p=>ps.reduce((s,q)=>s+Math.hypot(p.x-q.x,p.z-q.z),0)
    const p=ps.reduce((a,b)=>dist(a)<dist(b)?a:b)
    add(p,'boss',ru[mobs[b.mob]?.name]||b.mob,[ru[zone.name], 'Возможная зона появления',Number.isFinite(b.spawnChance)?'Шанс на локации '+Math.round(b.spawnChance*100)+'%':''].filter(Boolean).join(' · '))
   }
  }
  for(const t of tasks)for(const o of t.objectives){
   const mark=p=>add(p,'quest',tr[t.name]||t.normalizedName,(o.optional?'Доп. · ':'')+(tr[o.description]||'Цель задания'),[],t.id)
   for(const z of o.zones||[])if(z.map===m.id)mark(z.position)
   for(const l of o.possibleLocations||[])if(l.map===m.id)for(const pos of l.positions)mark(pos)
  }
  for(const l of m.locks)add(l.position,'lock','Заперто',l.needsPower?'Требуется питание':'',l.key?[l.key]:[])
  for(const e of m.transits)add(e.position,'route','Переход · '+(ru[maps[e.map]?.name]||'другая локация'),ru[e.description])
  for(const s of m.switches)add(s.position,'power',ru[s.name]||'Переключатель','Точка взаимодействия')
  for(const s of m.btrStops)add(s,'route',ru[s.name]||'Остановка','Маршрут БТР')
  for(const h of m.hazards)add(h.position,'danger',ru[h.name]||h.hazardType,'Ориентир внутри опасной зоны. Границы не показаны.')
  for(const l of m.lootContainers)add(l.position,'box',ru[lootContainers[l.lootContainer]?.name]||'Контейнер','Возможное место контейнера. Содержимое меняется от рейда к рейду.')
  for(const l of m.lootLoose)add(l.position,'loot','Свободный лут','Возможные предметы, появление не гарантировано.',l.items)
  await writeFile(out+'/'+mode+'-'+m.normalizedName+'-pins.json',JSON.stringify(pins))
 }
}
