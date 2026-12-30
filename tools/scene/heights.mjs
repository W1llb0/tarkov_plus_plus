// Rebuild the static survey with node tools/scene/heights.mjs [regular-maps.json].
import {readFile,writeFile} from 'node:fs/promises'
const source=process.argv[2]?JSON.parse(await readFile(process.argv[2])):await (await fetch('https://json.tarkov.dev/regular/maps')).json()
const bounds=JSON.parse(await readFile(new URL('../map-bounds.json',import.meta.url)))
const files={woods:'Woods',reserve:'Reserve',shoreline:'Shoreline',lighthouse:'Lighthouse',customs:'Customs'}
const survey={}
for(const m of Object.values(source.data.maps)){
 const name=files[m.normalizedName]
 if(!name)continue
 const [[x1,z1],[x2,z2]]=bounds[m.normalizedName].bounds
 const cells=new Map()
 for(const {position:{x,y,z},categories} of m.spawns){
  if(!categories.includes('player'))continue
  const u=Math.round(1000*(x1-x)/(x1-x2)),v=Math.round(1000*(z-z1)/(z2-z1))
  if(u<0||v<0||u>1000||v>1000)continue
  const key=Math.round(u/8)+'/'+Math.round(v/8)
  const [min,max]={Woods:[-21,55],Shoreline:[-65,1],Lighthouse:[0,40],Customs:[-6,13],Reserve:[-9,24]}[name]
  if(y<min||y>max)continue
  const prev=cells.get(key)
  if(!prev||prev[2]>y)cells.set(key,[u,v,Math.round(y*10)/10])
 }
 survey[name]=[...cells.values()]
}
await writeFile(new URL('../../mini/plans/heights.json',import.meta.url),JSON.stringify(survey)+'\n')
