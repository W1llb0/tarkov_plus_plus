export function dossiers(read,stations,loc,names) {
 const raw=read('maps'),ru=read('maps_ru')
 const mapName=id=>ru[raw.maps[id]?.name]||raw.maps[id]?.normalizedName
 const bosses=Object.values(raw.mobs).filter(b=>b.id.startsWith('boss')||['followerBigPipe','followerBirdEye'].includes(b.id)).map(b=>({
  id:b.id,name:ru[b.name]||b.normalizedName,img:b.imagePortraitLink,
  hp:(b.health||[]).map(h=>[h.id,h.max]),
  gear:[...new Set((b.equipment||[]).map(e=>e.item))].slice(0,12)
 }))
 const ids=new Set(bosses.map(b=>b.id))
 const maps=Object.values(raw.maps).map(m=>({
  name:mapName(m.id),slug:m.normalizedName,text:ru[m.description],minutes:m.raidDuration,players:m.players,
  bosses:[...new Set(m.bosses.map(b=>b.mob).filter(id=>ids.has(id)))],
  exits:[...new Set(m.extracts.map(e=>(ru[e.name]||e.name)+' · '+({pmc:'ЧВК',scav:'Дикие',shared:'Совместный'}[e.faction]||e.faction)))],
  keys:[...new Set(m.locks.map(l=>l.key).filter(Boolean))]
 }))
 const tr=read('tasks_ru'),tasks=Object.values(read('tasks').tasks).map(t=>({
  name:tr[t.name]||t.normalizedName,img:t.taskImageLink,npc:names[t.trader],map:mapName(t.map),xp:t.experience,level:t.minPlayerLevel,
  kappa:t.kappaRequired,steps:t.objectives.map(o=>tr[o.description]&&((o.optional?'Доп. · ':'')+tr[o.description])).filter(Boolean),
  keys:[...new Set((t.neededKeys||[]).flatMap(k=>k.keys))],id:t.id
 }))
 const rooms=Object.values(stations).map(s=>({name:loc[s.name]||s.normalizedName,img:s.imageLink,
  levels:s.levels.map(l=>({n:l.level,text:loc[l.description],seconds:l.constructionTime,
  parts:l.itemRequirements.map(p=>[p.item,p.count,!!p.attributes?.foundInRaid])}))}))
 return {maps,bosses,tasks,rooms}
}
export function stats(p){
 if(!p)return
 const fields={caliber:'Калибр',fireRate:'Выстрелов в минуту',defaultErgonomics:'Эргономика сборки',defaultRecoilVertical:'Отдача по вертикали',defaultRecoilHorizontal:'Отдача по горизонтали',effectiveDistance:'Дистанция, м',maxDurability:'Макс. прочность',class:'Класс защиты',durability:'Прочность',capacity:'Вместимость',useTime:'Использование, с',hitpoints:'Ресурс',energy:'Энергия',hydration:'Гидратация',fuse:'Запал, с',fragments:'Осколки'}
 const pairs=Object.entries(fields).filter(([k])=>['number','string'].includes(typeof p[k])).map(([k,label])=>[label,String(p[k]).replace(/^Caliber/,'')])
 return pairs.length?pairs:undefined
}
