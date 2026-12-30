import * as T from 'three'
import {SVGLoader} from 'three/addons/loaders/SVGLoader.js'

// Height measurements have gaps and may include elevated spawns. Smooth in
// horizontal space and cap gradients so isolated points never become spikes.
export function makeRelief(file,w,h,survey){
 const samples=survey[file]
 if(!samples?.length)return ()=>0
 const n=66,stride=n+1,grid=new Float32Array(stride*stride)
 const datum={Shoreline:-62,Woods:-18,Reserve:-7,Customs:1,Lighthouse:0}[file]
 const meters={Reserve:1.39,Woods:1.05}[file]||1
 const blur=file==='Customs'?26:40
 for(let j=0;j<=n;j++)for(let i=0;i<=n;i++){
  let sum=0,total=0
  for(const [a,b,y] of samples){
   const dx=(i/n-a*.001)*w,dz=(j/n-b*.001)*h
   const d=dx*dx+dz*dz+blur*blur
   const weight=1/(d*d)
   sum+=(y-datum)*weight;total+=weight
  }
  grid[j*stride+i]=sum/total*meters
 }
 return (x,z)=>{
  const u=T.MathUtils.clamp(x/w*n,0,n-.001),v=T.MathUtils.clamp(z/h*n,0,n-.001)
  const i=Math.floor(u),j=Math.floor(v),a=u-i,b=v-j,o=j*stride+i
  return (grid[o]*(1-a)+grid[o+1]*a)*(1-b)+(grid[o+stride]*(1-a)+grid[o+stride+1]*a)*b
 }
}
function random(seed){
 return ()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296}
}
export function noiseMap(){
 const next=random(931),size=256
 const pixels=Uint8Array.from({length:size*size},()=>next()*256)
 const map=new T.DataTexture(pixels,size,size,T.RedFormat)
 map.wrapS=map.wrapT=T.RepeatWrapping
 map.generateMipmaps=true;map.magFilter=T.LinearFilter;map.minFilter=T.LinearMipmapLinearFilter
 map.needsUpdate=true
 return map
}

// World-aligned materials keep their physical scale when the map is rotated.
export function finish(material,kind,noise){
 material.customProgramCacheKey=()=>kind
 material.onBeforeCompile=shader=>{
  shader.uniforms.uNoise={value:noise}
  shader.vertexShader='varying vec3 vPlan;\n'+shader.vertexShader.replace('#include <project_vertex>',`
   vPlan=(modelMatrix*vec4(transformed,1.)).xyz;
   #include <project_vertex>`)
  shader.fragmentShader='varying vec3 vPlan;\nuniform sampler2D uNoise;\n'+shader.fragmentShader.replace('#include <color_fragment>',`
   #include <color_fragment>
   vec2 world=vPlan.xz;
   float fine=texture2D(uNoise,world*.071).r-.5;
   float weather=texture2D(uNoise,world*.0011).r-.5;
   float mottling=texture2D(uNoise,world*.00018).r-.5;
   `+(kind==='ground'?`
   vec3 base=diffuseColor.rgb;
   float grass=smoothstep(.002,.021,base.g-base.r)*step(base.b,base.g);
   float water=step(base.g+.018,base.b);
   float detail=texture2D(uNoise,world*.009).r-.5;
   base*=1.+.39*fine+.21*detail+.30*weather+.12*mottling;
   base+=grass*(vec3(.051,.035,.008)*mottling+vec3(.023,.017,.004)*weather);
   base+=water*vec3(.016,.043,.045)*(texture2D(uNoise,world*vec2(.002,.033)).r-.3);
   diffuseColor.rgb=max(base,vec3(.004));`:`
   vec3 n=normalize(cross(dFdx(vPlan),dFdy(vPlan)));
   float side=1.-step(.58,abs(n.y));
   vec2 wall=vec2(dot(world,normalize(vec2(n.z,-n.x)+.0001)),vPlan.y);
   vec2 cell=wall/vec2(3.35,3.55);
   vec2 f=fract(cell);
   float wear=texture2D(uNoise,wall*.015).r-.5;
   float distanceFade=1.-smoothstep(.2,.82,length(fwidth(cell)));
   float opening=step(.24,f.x)*step(f.x,.74)*step(.26,f.y)*step(f.y,.73);
   float glass=texture2D(uNoise,(floor(cell)+.5)/256.).r;
   float frame=step(abs(f.x-.49),.021)+step(abs(f.y-.58),.025);
   vec3 facade=mix(diffuseColor.rgb*(1.+wear*.36),vec3(.032,.056,.067)*(glass+.5),opening*max(0.,1.-frame)*distanceFade);
   facade*=1.-.26*step(f.y,.065)*distanceFade;
   float seam=1.-smoothstep(.017,.046,abs(fract(world.x*.66)-.5));
   float roofFade=1.-smoothstep(.08,.55,length(fwidth(world)));
   vec2 panel=fract(world/vec2(4.,8.));
   float joint=1.-smoothstep(.007,.03,min(panel.x,panel.y));
   float sheet=texture2D(uNoise,(floor(world/vec2(4.,8.))+.5)/256.).r-.5;
   vec3 roof=diffuseColor.rgb*(1.+weather*.21+fine*.28+sheet*.13-(seam*.23+joint*.34)*roofFade);
   diffuseColor.rgb=mix(roof,facade,side);`))
 }
 return material
}

function pine(){
 const vertices=[],colors=[]
 const put=(p,k)=>{vertices.push(...p);colors.push(k,k,k)}
 const rnd=random(27)
 for(const [y,r,top] of [[.12,.235,.63],[.34,.19,.81],[.56,.14,1]]){
  const ring=[]
  for(let i=0;i<10;i++){
   const a=i*Math.PI/5,rad=r*(.76+.34*rnd())
   ring.push([rad*Math.cos(a),y+.08*rnd(),rad*Math.sin(a)])
  }
  for(let i=0;i<10;i++){
   const k=.74+.24*rnd()
   put(ring[(i+1)%10],k*.66);put(ring[i],k*.66);put([0,top,0],k*1.35)
  }
 }
 const g=new T.BufferGeometry()
 g.setAttribute('position',new T.Float32BufferAttribute(vertices,3))
 g.setAttribute('color',new T.Float32BufferAttribute(colors,3));g.computeVertexNormals()
 return g
}
export function woodland(file,w,h,img,alt){
 const group=new T.Group(),sample=document.createElement('canvas')
 const unit=Math.min(1,1400/Math.max(w,h))
 sample.width=Math.ceil(w*unit);sample.height=Math.ceil(h*unit)
 const ctx=sample.getContext('2d')
 ctx.drawImage(img,0,0,sample.width,sample.height)
 const {data}=ctx.getImageData(0,0,sample.width,sample.height)
 function soil(x,z){
  const k=4*(Math.floor(z*unit)*sample.width+Math.floor(x*unit))
  if(data[k+3]!==255)return 0
  const c=data[k]*65536+data[k+1]*256+data[k+2]
  return c===0x385344?2:c===0x566252?1:0
 }
 const next=random(Math.round(w*471)),city=['GroundZero','StreetsOfTarkov'].includes(file)
 const density={Woods:.75,Shoreline:.21,Lighthouse:.24,Customs:.075,Interchange:.155,Terminal:.12,Reserve:.065}[file]??.66
 const spacing=Math.max(city?3:6.4,Math.sqrt(w*h/16000))
 const stone=[]
 for(let a=1;a<sample.width-1;a+=3)for(let b=1;b<sample.height-1;b+=3){
  const k=4*(b*sample.width+a)
  if(data[k]!==134||data[k+1]!==133||data[k+2]!==122||data[k+3]!==255)continue
  if(next()>.56)continue
  const x=(a+next())/unit,z=(b+next())/unit
  const s=(1.8+next()*3.8)/unit
  stone.push([x,alt(x,z)+.16*s,z,s,next()>.5?0x827f72:0x777871])
 }
 if(stone.length){
  const boulders=new T.InstancedMesh(new T.DodecahedronGeometry(1,0),new T.MeshLambertMaterial({flatShading:true}),stone.length)
  const obj=new T.Object3D(),color=new T.Color()
  stone.forEach(([x,y,z,s,c],i)=>{
   obj.position.set(x,y,z);obj.rotation.set(next()*.6,next()*6,next()*.45)
   obj.scale.set(s,s*(.42+.47*next()),s*.85)
   obj.updateMatrix();boulders.setMatrixAt(i,obj.matrix);boulders.setColorAt(i,color.set(c))
  })
  boulders.castShadow=true;group.add(boulders)
 }
 const fir=[],broad=[]
 for(let a=3;a<w-2;a+=spacing)for(let b=3;b<h-2;b+=spacing){
  const x=a+(next()-.5)*spacing,z=b+(next()-.5)*spacing
  if(x<2||z<2||x>w-2||z>h-2)continue
  const patch=soil(x,z)
  if(!patch||!city&&(!soil(x+1.6,z)||!soil(x-1.6,z)||!soil(x,z+1.6)||!soil(x,z-1.6)))continue
  const grove=(Math.sin(x*.057+Math.cos(z*.051)*1.7)+Math.cos(z*.077+x*.022)+Math.cos(x*.023-z*.016))*.26+.58
  if(next()>(patch===2 ? .99 : density*grove))continue
  const conifer=next()>(city ? .76 : .26)
  const height=(city?5:7)+next()*(city?5:10)
  const colors=conifer?[0x29473c,0x354e3c,0x39553c,0x485a3c]:[0x71804b,0x566b42,0x8b8141,0x677748]
  ;(conifer?fir:broad).push([x,alt(x,z),z,height,colors[Math.floor(next()*4)]])
 }
 function batch(geometry,points,isPine,trunk=false){
  if(!points.length){geometry.dispose();return}
  const tree=new T.InstancedMesh(geometry,new T.MeshLambertMaterial({vertexColors:isPine,flatShading:true,side:T.DoubleSide}),points.length)
  const obj=new T.Object3D(),color=new T.Color()
  points.forEach(([x,y,z,s,c],i)=>{
   obj.position.set(x,y+(isPine?0:trunk ? .25 : .63)*s,z)
   obj.rotation.y=next()*6.28
   if(trunk)obj.scale.set(.27,s*.6,.27)
   else if(isPine)obj.scale.setScalar(s)
   else obj.scale.set(s*.3,s*.39,s*.31)
   obj.updateMatrix();tree.setMatrixAt(i,obj.matrix);tree.setColorAt(i,color.set(trunk?0x594532:c))
  })
  tree.castShadow=!trunk;group.add(tree)
 }
 batch(pine(),fir,true)
 batch(new T.IcosahedronGeometry(1,0),broad,false)
 batch(new T.CylinderGeometry(.6,1,1,4,1,true),[...fir,...broad],false,true)
 return group
}

// Long lines are sampled along the plan so rails and barriers follow slopes.
export function infrastructure(file,paths,w,h,alt,step){
 const group=new T.Group(),bars=[]
 const rnd=random(187)
 const box=(x,y,z,a,b,c,rot,color)=>bars.push([x,y,z,a,b,c,rot,color])
 for(const path of paths){
  const node=path.userData.node
  const rail=node.closest('.railroad'),fence=node.closest('.fence'),line=node.closest('.powerline')
  if(!(rail||fence||line))continue
  for(const pathLine of path.subPaths){
   const pts=pathLine.getPoints(4)
   for(let j=1;j<pts.length;j++){
    const a=pts[j-1],b=pts[j],len=a.distanceTo(b)
    if(len<.5)continue
    const dx=(b.x-a.x)/len,dz=(b.y-a.y)/len,rot=-Math.atan2(dz,dx)
    const n=Math.ceil(len/(line?38:9)),d=len/n
    for(let i=0;i<n;i++){
     const x=a.x+(i+.5)*d*dx,z=a.y+(i+.5)*d*dz
     if(x<0||x>w||z<0||z>h)continue
     const y=alt(x,z)
     if(fence){
      box(x,y+.84,z,d+.12,2.1,.24,rot,0x67675f)
      box(x-d*dx/2,y+1,z-d*dz/2,.38,2.52,.38,rot,0x4d5049)
     }else if(rail){
      box(x,y+.07,z,d,.28,3.3,rot,0x675342)
      for(const side of [-.83,.83])box(x+side*dz,y+.27,z-side*dx,d+.08,.16,.18,rot,0x333333)
      for(let t=-d/2;t<d/2;t+=1.55)box(x+t*dx,y+.22,z+t*dz,.32,.14,2.8,rot,0x413830)
     }else{
      const px=x-d*dx/2,pz=z-d*dz/2
      box(px,alt(px,pz)+5,pz,.45,10,.45,rot,0x4d4640)
      box(px,alt(px,pz)+9,pz,.33,.32,4,rot,0x524f49)
      for(const off of [-1.6,1.6])box(x+dz*off,y+9.2,z-dx*off,d,.08,.08,rot,0x313533)
     }
    }
   }
  }
 }
 // Small roof services are decorative. Keep them inside actual closed footprints.
 for(const path of paths){
  const node=path.userData.node
  if(!node.closest('.building')||node.closest('.wall')||node.nodeName==='circle')continue
  for(const shape of SVGLoader.createShapes(path)){
   const pts=shape.getPoints(3),area=Math.abs(T.ShapeUtils.area(pts))
   if(area<185||area>5700||shape.holes.length)continue
   const middle=new T.Box2().setFromPoints(pts).getCenter(new T.Vector2())
   const x=middle.x,z=middle.y
   const inside=(X,Z)=>{
    let hit=false
    for(let i=0,k=pts.length-1;i<pts.length;k=i++){
     const a=pts[i],b=pts[k]
     if((a.y>Z)!==(b.y>Z)&&X<(b.x-a.x)*(Z-a.y)/(b.y-a.y)+a.x)hit=!hit
    }
    return hit
   }
   if(!inside(x-2,z-2)||!inside(x+2,z+2))continue
   const y=alt(x,z)+step*.93
   box(x,y+.38,z,3.6,1.2,2.5,0,0x76776e)
   box(x,y+1,z,3.8,.15,2.7,0,0xb7b6ab)
   for(const off of [-.85,.85])box(x+off,y+1.11,z,1.25,.1,1.3,0x0,0x373c3b)
   if(rnd()>.55)box(x-1.6,y+1.65,z+1,.31,3.35,.31,0,0x665d4f)
  }
 }
 if(file==='Reserve'){
  const x=.50253*w,z=.82234*h,y=alt(x,z)
  const dome=new T.Mesh(new T.IcosahedronGeometry(11,2),new T.MeshLambertMaterial({color:0xe3e1d3,flatShading:true}))
  dome.position.set(x,y+13,z);dome.castShadow=true
  dome.add(new T.LineSegments(new T.WireframeGeometry(dome.geometry),new T.LineBasicMaterial({color:0x85877d,transparent:true,opacity:.42})))
  group.add(dome)
  const base=new T.Mesh(new T.CylinderGeometry(11,12,11,24),new T.MeshLambertMaterial({color:0x8c877f}))
  base.position.set(x,y+5.4,z);base.castShadow=true;group.add(base)
 }
 if(bars.length){
  const mesh=new T.InstancedMesh(new T.BoxGeometry(),new T.MeshLambertMaterial(),bars.length)
  const obj=new T.Object3D(),color=new T.Color()
  bars.forEach(([x,y,z,a,b,c,r,tint],i)=>{
   obj.position.set(x,y,z);obj.rotation.y=r;obj.scale.set(a,b,c);obj.updateMatrix()
   mesh.setMatrixAt(i,obj.matrix);mesh.setColorAt(i,color.set(tint))
  })
  mesh.castShadow=true;group.add(mesh)
 }
 return group
}
