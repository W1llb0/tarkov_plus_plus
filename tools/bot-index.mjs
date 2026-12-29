export const normalize=s=>s.toLowerCase().replaceAll('ё','е').replace(/[^a-zа-я0-9]/g,'')
export function buildIndex({rows,prices},mode){
 return rows.map(i=>{
  const q=prices[i.id]?.[mode==='pvp-season'?'EUR':'RUB']
  return [normalize(i.name),normalize(i.aliases),...i.aliases.split(' ').map(normalize)].join(' ')+'\t'+JSON.stringify({
   id:i.id,name:i.name,ammo:i.ammo,seller:i.offers[0],slots:i.w*i.h,banned:i.types.includes('noFlea'),price:q?.lastLowPrice,time:q?.lastScan
  })
 }).join('\n')
}
