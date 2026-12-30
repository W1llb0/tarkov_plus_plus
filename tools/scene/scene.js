import * as T from 'three'
import {makeRelief,noiseMap,finish,woodland,infrastructure} from './landscape.js'
import survey from '../../mini/plans/heights.json'
import {OrbitControls} from 'three/addons/controls/OrbitControls.js'
import {SVGLoader} from 'three/addons/loaders/SVGLoader.js'
const levels={
 Basement:[-1,'Подвал'],Underground_Level:[-1,'Подземелье'],Technical_Level:[-1,'Техэтаж'],Bunkers:[-1,'Бункеры'],
 Ground_Level:[0,'Земля'],Ground_Floor:[0,'1 этаж'],First_Level:[0,'1 этаж'],Second_Level:[1,'2 этаж'],
 First_Floor:[1,'1 этаж'],Second_Floor:[2,'2 этаж'],Third_Floor:[3,'3 этаж'],Fourth_Floor:[4,'4 этаж'],Fifth_Floor:[5,'5 этаж']
}
function geometry(paths,group,step,lab,storey,file,w,h){
 const buckets=new Map()
 function add(key,shape){
  if(!buckets.has(key))buckets.set(key,[])
  buckets.get(key).push(shape)
 }
 for(const path of paths){
  const node=path.userData.node
  if(node.closest('.wall')){
   for(const line of path.subPaths){
    const pts=line.getPoints(3)
    for(let n=1;n<pts.length;n++){
     const a=pts[n-1],b=pts[n],v=b.clone().sub(a).normalize().rotateAround(new T.Vector2(),Math.PI/2).multiplyScalar(.16)
     add('wall',new T.Shape([a.clone().add(v),b.clone().add(v),b.clone().sub(v),a.clone().sub(v)]))
    }
   }
   continue
  }
  const key=node.closest('[id^="3s-"]')&&node.closest('.floor')&&!node.closest('.locked')?'dorm3':
   node.closest('[id^="2s-"]')&&node.closest('.floor')&&!node.closest('.locked')?'dorm2':
   node.closest('[id^=Structure-]')?'slab':lab?(node.closest('[id^="Rooms"]')?'room':null):
   ['stairs','locked','building','floor','rock','trees','structure'].find(k=>node.closest('.'+k))
  if(!key||path.userData.style.fill==='none')continue
  for(const s of SVGLoader.createShapes(path))add(key,s)
 }
 const palette={
  dorm3:[.15,0xc48557],dorm2:[.15,0x88afba],slab:[.055,0x715b46],building:[.93,0xd6c6a9],structure:[.68,0xb0a38c],rock:[.29,0x858277],trees:[.17,0x405e4e],
  stairs:[.24,0xff9633],locked:[.22,0xe98e5d],floor:[.12,0xd2cabb],room:[.38,0xc0ad94],wall:[.72,0xf5d2a3]
 }
 for(const [key,shapes] of buckets){
  const [ratio,color]=palette[key]
  const height=step*ratio
  const mesh=new T.ExtrudeGeometry(shapes,{depth:height,bevelEnabled:false,curveSegments:3})
  mesh.rotateX(Math.PI/2).translate(0,height,0)
  // Keep the floor plan legible in isolation. In overview extend upper slabs to the storey beneath.
  const stacked=storey>0&&!lab&&(key==='floor'||key==='slab'||key.startsWith('dorm'))
  const solid=['building','wall','structure','room','floor','slab','dorm2','dorm3'].includes(key)
  // Single draw call per material family, with separate roof and facade tones.
  const positions=mesh.getAttribute('position'),normals=mesh.getAttribute('normal')
  const colors=new Float32Array(positions.count*3)
  const roof=new T.Color(color),side=new T.Color(solid?0x897e70:color)
  const tiles=[0x9b9b8b,0x697771,0x92877a,0x998e7c,0x7d8380,0x8b7b68,0xacaca4]
  const masonry=[0x9a806d,0xb0a690,0x9d8a76,0xbfb5a6,0x938271,0x996c54]
  const exterior=storey===0&&key==='building'&&!lab&&file!=='Factory'
  for(let j=0;j<mesh.groups.length;j++){
   const {start,count}=mesh.groups[j]
   if(exterior&&j%2===0&&count){
    const x=positions.getX(start),z=positions.getZ(start)
    const seed=Math.abs(Math.round(x*157+z*79))
    const red=file==='Customs'&&Math.hypot(x/w-.853,z/h-.346)<.061
    roof.set(red?0x9a4734:tiles[seed%tiles.length])
    side.set(red?0xb14830:masonry[seed%masonry.length])
   }
   for(let i=start;i<start+count;i++)(Math.abs(normals.getY(i))>.9?roof:side).toArray(colors,i*3)
  }
  mesh.setAttribute('color',new T.BufferAttribute(colors,3));mesh.clearGroups()
  const obj=new T.Mesh(mesh,new T.MeshLambertMaterial({vertexColors:true,flatShading:true,side:T.DoubleSide}))
  obj.castShadow=true;obj.receiveShadow=false;obj.userData.kind=key
  if(stacked)obj.userData.stack=height
  group.add(obj)
  if(key!=='trees'&&key!=='rock')obj.add(new T.LineSegments(new T.EdgesGeometry(mesh,35),new T.LineBasicMaterial({color:0x292a28,transparent:true,opacity:.46})))
 }
}
async function terrain(svg,w,h,id,height=0,thumbnail=false){
 const size=thumbnail?252:Math.min(3072,Math.max(1536,Math.round(Math.max(w,h)*2)))
 const unit=size/Math.max(w,h)
 svg.setAttribute('width',Math.round(w*unit));svg.setAttribute('height',Math.round(h*unit))
 for(const el of svg.querySelectorAll('svg > g'))if(el.id!==id)el.remove()
 if(id==='Ground_Level'){
  for(const road of svg.querySelectorAll('g.road_tarmac')){
   const stripe=road.cloneNode(true)
   stripe.removeAttribute('id')
   stripe.setAttribute('style','stroke:#ded6bc;stroke-width:0.35;stroke-dasharray:3 4;opacity:.76;fill:none')
   road.after(stripe)
  }
  const style=svg.querySelector('style')
  style.textContent+=`
   .trees{fill:#385344}.land{fill:#566252}.cement{fill:#96988b}.water{fill:#285569}
   .rock{fill:#86857a}.tarmac{fill:#596064}.road_tarmac{stroke:#76766f}
   .gravel{fill:#8c7658}.road_gravel{stroke:#aa916f}.fence{stroke:#c0bba4}
   .map_border{stroke:#172324}.powerline{stroke:#deb270}.danger{fill-opacity:.28}`
 }
 const url=URL.createObjectURL(new Blob([new XMLSerializer().serializeToString(svg)],{type:'image/svg+xml'}))
 try{
  const img=new Image()
  img.src=url
  await img.decode()
  if(thumbnail)return img
  const map=new T.Texture(img)
  map.colorSpace=T.SRGBColorSpace;map.needsUpdate=true
  const surface=id==='Ground_Level'?new T.MeshLambertMaterial({map,alphaTest:.1}):new T.MeshBasicMaterial({map,alphaTest:.1})
  const segments=id==='Ground_Level'?144:1
  const plane=new T.Mesh(new T.PlaneGeometry(w,h,segments,segments),surface)
  plane.userData.kind=id==='Ground_Level'?'terrain':'indoor'
  plane.receiveShadow=true
  plane.rotation.x=-Math.PI/2;plane.position.set(w/2,height,h/2)
  return plane
 }finally{URL.revokeObjectURL(url)}
}
export async function mount(view,file,signal,changed){
 const res=await fetch('plans/'+file+'.svg',{signal})
 if(!res.ok)throw Error('plan')
 const svg=await res.text()
 signal.throwIfAborted()
 const {paths,xml}=new SVGLoader().parse(svg)
 const [,,w,h]=xml.getAttribute('viewBox').split(/\s+/).map(Number)
 const span=Math.max(w,h),step=file==='Factory'?3.6:file==='Labs'?22:Math.max(5,span*.009)
 const scene=new T.Scene(),camera=new T.OrthographicCamera(-1,1,1,-1,.1,span*10)
 const layers=[]
 const groundAt=makeRelief(file,w,h,survey)
 const noise=noiseMap()
 const outside=file!=='Factory'&&file!=='Labs'
 let natural=true
 const additions=new T.Group()
 for(const layer of xml.children){
  if(!levels[layer.id])continue
  const [index,label]=levels[layer.id]
  const group=new T.Group()
  group.position.set(-w/2,(file==='Factory'&&index>0?index-1:index)*step,-h/2)
  geometry(paths.filter(p=>layer.contains(p.userData.node)),group,step,file==='Labs',index,file,w,h)
  if(layer.id==='Ground_Level'||file==='Labs'){
   group.add(await terrain(xml.cloneNode(true),w,h,layer.id,file==='Labs'?step*.385:0))
  }
  if(layer.id==='Ground_Level'){
   const ground=group.children.find(mesh=>mesh.userData.kind==='terrain')
   const source=ground.material.map.image
   additions.add(woodland(file,w,h,source,groundAt))
   additions.add(infrastructure(file,paths.filter(p=>layer.contains(p.userData.node)),w,h,groundAt,step))
   group.add(additions)
  }
  signal.throwIfAborted()
  layers.push({index,label,group,id:layer.id})
  scene.add(group)
 }
 layers.sort((a,b)=>a.index-b.index)
 // The data view reuses the same meshes. Elevation is applied once per mode
 // switch to positions and outlines, never on a camera frame.
 for(const {group,index} of layers)for(const obj of group.children){
  const k=obj.userData.kind
  if(!k||k==='indoor')continue
  if(['terrain','building','structure','floor','dorm2','dorm3','wall','room','slab'].includes(k)){
   obj.userData.simple=obj.material
   obj.userData.detailed=finish(obj.material.clone(),k==='terrain'?'ground':'architecture',noise)
  }
  for(const part of [obj,...obj.children]){
   const arr=part.geometry.attributes.position
   if(survey[file]&&index>=0)part.userData.initial=arr.array.slice()
  }
 }
 function updateDetail(){
  const lifted=natural&&(selected==='all'||selected==='0')
  additions.visible=lifted
  for(const {group,index} of layers)for(const obj of group.children){
   const k=obj.userData.kind
   if(!k||k==='indoor')continue
   const isGround=k==='terrain'
   obj.visible=k!=='trees'||!lifted
   if(obj.userData.simple)obj.material=natural?obj.userData.detailed:obj.userData.simple
   for(const part of [obj,...obj.children]){
    const arr=part.geometry.attributes.position
    if(!part.userData.initial)continue
    const changed=lifted
    if(part.userData.lifted===changed)continue
    part.userData.lifted=changed
    arr.array.set(part.userData.initial)
    if(changed)for(let i=0;i<arr.count;i++){
     if(isGround)arr.setZ(i,groundAt(arr.getX(i)+w/2,h/2-arr.getY(i)))
     else arr.setY(i,arr.getY(i)+groundAt(arr.getX(i),arr.getZ(i))/obj.scale.y)
    }
    arr.needsUpdate=true
    if(isGround)part.geometry.computeVertexNormals()
    part.geometry.computeBoundingBox();part.geometry.computeBoundingSphere()
   }
  }
  renderer.shadowMap.needsUpdate=true
 }
 function landscape(enabled){
  if(natural===enabled)return
  stopTravel()
  const delta=(enabled?1:-1)*groundAt(orbit.target.x+w/2,orbit.target.z+h/2)
  if(selected==='all'||selected==='0'){
   camera.position.y+=delta
   orbit.target.y+=delta
  }
  natural=enabled;updateDetail();orbit.update();draw()
 }
 function sunset(on){
  light.position.set(-span,span*(on ? .43 : .95),span*(on ? -.6 : .48))
  light.color.set(on?0xffba79:0xffeddb);light.intensity=on?3.15:2.45
  sky.intensity=on?1.12:1.42
  sky.color.set(on?0xbdd5f6:0xeaf5ff)
  renderer.shadowMap.needsUpdate=true
  draw()
 }
 const light=new T.DirectionalLight(0xffeddb,2.45)
 light.position.set(-span,span*.95,span*.48)
 light.castShadow=true
 const edge=span*.74
 Object.assign(light.shadow.camera,{left:-edge,right:edge,top:edge,bottom:-edge,near:span*.3,far:span*3})
 light.shadow.camera.updateProjectionMatrix()
 light.shadow.mapSize.set(2048,2048)
 light.shadow.bias=-.00015;light.shadow.normalBias=step*.018
 const sky=new T.HemisphereLight(0xeaf5ff,0x939fa9,1.42)
 scene.add(light,sky)
 const grid=new T.GridHelper(span*3,66,0x414844,0x303b37)
 grid.material.transparent=true;grid.material.opacity=.29
 grid.position.y=-step*1.12
 scene.add(grid)
 const renderer=new T.WebGLRenderer({antialias:true,alpha:true})
 renderer.shadowMap.enabled=true
 renderer.shadowMap.type=T.PCFShadowMap
 renderer.shadowMap.autoUpdate=false
 const canvas=renderer.domElement
 canvas.setAttribute('aria-label','Объёмная схема. Сдвиг одним пальцем, масштаб двумя. Для наклона включите вращение.')
 view.prepend(canvas)
 renderer.setPixelRatio(Math.min(devicePixelRatio,2))
 const orbit=new OrbitControls(camera,canvas)
 orbit.minPolarAngle=.01;orbit.maxPolarAngle=1.42;orbit.screenSpacePanning=true
 orbit.minZoom=.5;orbit.maxZoom=60;orbit.zoomToCursor=true
 const center=new T.Vector3(),size=new T.Vector3()
 let frame,unit=1,selected='all',paintPins,onTap
 function turn(enabled){
  orbit.touches.ONE=enabled?T.TOUCH.ROTATE:T.TOUCH.PAN
  orbit.rotateSpeed=.64
 }
 turn(false)
 const vec=new T.Vector3()
 const aerial=new T.PerspectiveCamera(36,1,.4,span*14)
 let display=camera
 const look=new T.Vector3(),axis=new T.Vector3()
 // Keep the orthographic controls as a stable reference. At close zoom a
 // perspective lens follows the point under the centre of the viewport.
 function updateLens(){
  const ratio=camera.zoom/unit
  const factor=T.MathUtils.smoothstep(ratio,1,2.4)
  if(!natural||!outside||selected!=='all'||factor<.04||orbit.getPolarAngle()<.06){
   display=camera;return
  }
  display=aerial
  camera.getWorldDirection(axis)
  look.copy(orbit.target)
  for(let i=0;i<3;i++){
   const altitude=groundAt(look.x+w/2,look.z+h/2)+step*.35
   look.addScaledVector(axis,(altitude-look.y)/axis.y)
  }
  const visibleHeight=(camera.top-camera.bottom)/camera.zoom
  const spread=Math.min(.35*factor,visibleHeight/(step*9),-axis.y*.81)
  const distance=visibleHeight/(2*spread)
  aerial.fov=2*Math.atan(spread)*180/Math.PI
  aerial.aspect=camera.right/camera.top
  aerial.near=Math.max(.15,distance*.001);aerial.far=distance+span*4
  aerial.position.copy(look).addScaledVector(axis,-distance)
  aerial.quaternion.copy(camera.quaternion)
  aerial.updateProjectionMatrix();aerial.updateMatrixWorld()
 }
 function world(pin){
  const [u,v,level]=pin
  const y=level<0&&selected==='all'?0:level
  const offset=file==='Factory'&&y>0?y-1:y
  const alt=natural&&(selected==='all'||selected==='0')?groundAt(u*w/100000,v*h/100000):0
  return vec.set((u/100000-.5)*w,alt+step*(offset+.35),(v/100000-.5)*h)
 }
 function project(pin){
  const pt=world(pin).project(display)
  if(pt.z>1||pt.z< -1)pt.x=100
  return pt
 }
 const thumbnails=new Map()
 async function thumbnail(index){
  const layer=layers.find(l=>l.index===index)
  if(!layer)return
  if(!thumbnails.has(index))thumbnails.set(index,terrain(xml.cloneNode(true),w,h,layer.id,0,true))
  return thumbnails.get(index)
 }
 function footprint(){
  const direction=display.getWorldDirection(new T.Vector3())
  const ground=layers.find(l=>l.index===Number(selected))?.group.position.y||0
  return [[-1,1],[1,1],[1,-1],[-1,-1]].map(([x,y])=>{
   const point=new T.Vector3(x,y,0).unproject(display)
   if(display===aerial)direction.subVectors(point,aerial.position).normalize()
   for(let i=0;i<2;i++){
    const alt=natural&&(selected==='all'||selected==='0')?groundAt(point.x+w/2,point.z+h/2):0
    point.addScaledVector(direction,(ground+alt-point.y)/direction.y)
   }
   return [.5+point.x/w,.5+point.z/h]
  })
 }
 function markers(paint,tap){
  paintPins=paint;onTap=tap;draw()
 }
 let travel
 function stopTravel(){cancelAnimationFrame(travel)}
 orbit.addEventListener('start',stopTravel)
 function visit(pin,scale){
  stopTravel()
  const origin=orbit.target.clone(),from=camera.zoom,begin=performance.now()
  const dest=world(pin).clone()
  const end=Math.min(orbit.maxZoom,unit*scale)
  const duration=matchMedia('(prefers-reduced-motion: reduce)').matches?0:480
  function move(now){
   if(signal.aborted)return
   const t=duration?Math.min(1,(now-begin)/duration):1
   const ease=t*t*(3-2*t)
   camera.position.sub(orbit.target)
   orbit.target.lerpVectors(origin,dest,ease)
   camera.position.add(orbit.target)
   camera.zoom=from*(end/from)**ease
   camera.updateProjectionMatrix();orbit.update();draw()
   if(t<1)travel=requestAnimationFrame(move)
  }
  move(begin)
 }
 function focus(pin){
  stopTravel()
  const move=world(pin).sub(orbit.target)
  orbit.target.add(move);camera.position.add(move);orbit.update();zoom(2)
 }
 function draw(){
  if(frame||signal.aborted)return
  frame=requestAnimationFrame(()=>{
   frame=0
   updateLens()
   renderer.render(scene,display)
   paintPins?.(project,selected,camera.zoom/unit)
   changed(Math.round(camera.zoom/unit*100),orbit.getAzimuthalAngle())
  })
 }
 function reset(top=false){
  stopTravel()
  orbit.target.copy(center)
  const sideways=!top&&size.x>size.z*1.35&&view.clientHeight>view.clientWidth*1.2
  const offset=top?new T.Vector3(0,1,.01):sideways?new T.Vector3(.82,1,.055):new T.Vector3(.10,1,.76)
  camera.position.copy(center).add(offset.normalize().multiplyScalar(span*3))
  measure()
  camera.zoom=unit;camera.updateProjectionMatrix();orbit.update();draw()
 }
 function measure(){
  const {clientWidth:w,clientHeight:h}=view
  camera.lookAt(orbit.target)
  camera.updateMatrixWorld()
  const projected=new T.Box3().setFromCenterAndSize(center,size).applyMatrix4(camera.matrixWorldInverse).getSize(new T.Vector3())
  unit=Math.min(w/projected.x,Math.max(h*.55,h-130)/projected.y)*.94
  orbit.minZoom=unit*.45;orbit.maxZoom=unit*60
 }
 function resize(){
  const width=view.clientWidth,height=view.clientHeight
  if(!width||!height)return
  renderer.setSize(width,height,false)
  const ratio=camera.zoom/unit
  if(camera.position.length())measure()
  camera.left=-width/2;camera.right=width/2;camera.top=height/2;camera.bottom=-height/2
  orbit.minZoom=unit*.45;orbit.maxZoom=unit*60
  camera.zoom=unit*ratio;camera.updateProjectionMatrix();draw()
 }
 function select(id){
  selected=id
  const box=new T.Box3()
  for(const {group,index} of layers){
   group.visible=id==='all'?index>=0:String(index)===id
   for(const mesh of group.children){
    const thickness=mesh.userData.stack
    if(!thickness)continue
    const depth=id==='all'?step*.98:0
    mesh.scale.y=1+depth/thickness
    mesh.position.y=-depth
   }
  }
  updateDetail()
  for(const {group} of layers)if(group.visible)box.expandByObject(group)
  box.getCenter(center);box.getSize(size)
  reset();resize()
 }
 function zoom(factor){
  stopTravel()
  camera.zoom=T.MathUtils.clamp(camera.zoom*factor,orbit.minZoom,orbit.maxZoom)
  camera.updateProjectionMatrix();draw()
 }
 function rotate(angle){
  camera.position.sub(orbit.target).applyAxisAngle(new T.Vector3(0,1,0),angle).add(orbit.target)
  orbit.update()
 }
 orbit.addEventListener('change',draw)
 let tap,start
 canvas.addEventListener('pointerdown',e=>{start=e.isPrimary?[e.clientX,e.clientY]:null},{signal})
 canvas.addEventListener('click',e=>{
  if(!start||Math.hypot(start[0]-e.clientX,start[1]-e.clientY)>6)return
  start=null
  const rect=canvas.getBoundingClientRect()
  if(onTap?.(e.clientX-rect.left,e.clientY-rect.top)){tap=null;return}
  const t=performance.now()
  if(tap&&t-tap.t<330&&Math.hypot(tap.x-e.clientX,tap.y-e.clientY)<25){
   const r=canvas.getBoundingClientRect()
   const point=new T.Vector3(2*(e.clientX-r.left)/r.width-1,1-2*(e.clientY-r.top)/r.height,0)
   if(display===aerial){
    point.unproject(aerial)
    const ray=point.clone().sub(aerial.position).normalize()
    for(let i=0;i<3;i++){
     const y=groundAt(point.x+w/2,point.z+h/2)+step*.35
     point.addScaledVector(ray,(y-point.y)/ray.y)
    }
   }else{
    point.z=orbit.target.clone().project(camera).z
    point.unproject(camera)
   }
   const move=point.sub(orbit.target)
   orbit.target.add(move);camera.position.add(move);orbit.update();zoom(2);tap=null
  }else tap={x:e.clientX,y:e.clientY,t}
 },{signal})
 const observer=new ResizeObserver(resize);observer.observe(view)
 signal.addEventListener('abort',()=>{
  noise.dispose();stopTravel();light.shadow.dispose();cancelAnimationFrame(frame);observer.disconnect();orbit.dispose()
  scene.traverse(o=>{if(o.isInstancedMesh)o.dispose();o.userData.simple?.dispose();o.userData.detailed?.dispose();o.geometry?.dispose();o.material?.map?.dispose();if(Array.isArray(o.material))o.material.forEach(m=>m.dispose());else o.material?.dispose()})
  renderer.dispose();renderer.forceContextLoss();canvas.remove()
 },{once:true})
 select('all')
 return {outside,sunset,landscape,footprint,thumbnail,visit,select,reset,zoom,rotate,turn,markers,draw,focus,layers:layers.map(({index,label})=>[String(index),label])}
}
