// Rasterise manual reference layers at build time. Source + attribution in mini/plans/credits.txt.
const {chromium}=require('playwright-core'),fs=require('fs'),z=require('zlib')
const files={
 factory:['Factory',7,{"-1":'Basement',0:'Ground_Floor',2:'Second_Floor',3:'Third_Floor'}],
 'streets-of-tarkov':['StreetsOfTarkov',3.5,{"-1":'Underground_Level',0:'Ground_Level First_Floor',2:'Second_Floor',3:'Third_Floor',4:'Fourth_Floor',5:'Fifth_Floor'}],
 customs:['Customs',3.2,{"-1":'Underground_Level',0:'Ground_Level First_Floor',2:'Second_Floor',3:'Third_Floor'}],
 shoreline:['Shoreline',2.4,{"-1":'Underground_Level',0:'Ground_Level First_Floor',2:'Second_Floor',3:'Third_Floor'}],
 'ground-zero':['GroundZero',4,{"-1":'Underground_Level',0:'Ground_Level First_Floor',2:'Second_Floor',3:'Third_Floor'}],
 reserve:['Reserve',3,{"-1":'Bunkers',0:'Ground_Level'}],
 interchange:['Interchange',2.3,{0:'Ground_Level',1:'First_Floor',2:'Second_Floor'}],
 'the-lab':['Labs',2,{"-1":'Technical_Level',0:'First_Level',1:'Second_Level'}],
 terminal:['Terminal',1.8,{0:'Ground_Level First_Floor'}],woods:['Woods',1.5,{0:'Ground_Level'}],lighthouse:['Lighthouse',1.6,{0:'Ground_Level'}]
}
;(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true})
 const page=await browser.newPage()
 for(const [key,[file,scale,levels]] of Object.entries(files)){
  if(process.argv[2]&&process.argv[2]!==key)continue
  const svg=fs.readFileSync('mini/plans/'+file+'.svg','utf8')
  let chunks=[]
  for(const [floor,groups] of Object.entries(levels).sort(([a],[b])=>a-b)){
   const {w,h,data,counts}=await page.evaluate(async({svg,scale,groups,key})=>{
    const xml=new DOMParser().parseFromString(svg,'image/svg+xml'),root=xml.documentElement
    const [,,mw,mh]=root.getAttribute('viewBox').split(/ +/).map(Number)
    const w=Math.round(mw*scale),h=Math.round(mh*scale)
    root.setAttribute('width',w);root.setAttribute('height',h)
    for(const g of [...root.children])if(g.localName==='g'&&!groups.split(' ').includes(g.id))g.remove()
    const style=xml.createElementNS(root.namespaceURI,'style')
    style.textContent=`
     * {filter:none!important;opacity:1!important;fill-opacity:1!important;stroke-opacity:1!important}
     .land,.gravel,.cement,.tarmac,.wood,.trees,.misc,.structure{fill:#fff!important}
     .road_tarmac,.road_gravel{stroke:white!important}
     .building,.locked,.rock,.water,.danger,.danger_small {fill:#000!important}
     .fence,.map_border,.danger,.danger_small{stroke:#000!important;stroke-dasharray:none!important}
     .floor{fill:#00ff00!important}
     .stairs{fill:#00ffff!important}
     .locked{fill:#ff0000!important}
     .wall{stroke:#000!important;stroke-width:0.32!important;fill:none!important}
     .powerline,.railroad{display:none!important}
    `
    root.appendChild(style)
    // Keep stair landings visible where the floor plate covers them.
    for(const s of root.querySelectorAll('.stairs'))s.parentNode.appendChild(s)
    const canvas=document.createElement('canvas');canvas.width=w;canvas.height=h
    const ctx=canvas.getContext('2d')
    const pic=new Image()
    pic.src=URL.createObjectURL(new Blob([new XMLSerializer().serializeToString(root)],{type:'image/svg+xml'}))
    await pic.decode();ctx.drawImage(pic,0,0);URL.revokeObjectURL(pic.src)
    if(key==='the-lab')return {w,h,data:canvas.toDataURL('image/png').split(',')[1],counts:[]}
    const pixels=ctx.getImageData(0,0,w,h).data,nav=new Uint8Array(w*h),counts=[0,0,0,0,0]
    for(let i=0;i<nav.length;i++){
     const r=pixels[i*4],g=pixels[i*4+1],b=pixels[i*4+2],a=pixels[i*4+3]
     let cell=0
     if(a>155){
      if(g>158)cell=r>155?1:b>150?3:2
      else if(r>175&&g<70)cell=4
     }
     nav[i]=cell;counts[cell]++
    }
    const zipped=await new Response(new Blob([nav]).stream().pipeThrough(new CompressionStream('gzip'))).arrayBuffer()
    let data=''
    for(let i=0;i<zipped.byteLength;i+=8192)data+=String.fromCharCode(...new Uint8Array(zipped.slice(i,i+8192)))
    return {w,h,data:btoa(data),counts}
   },{svg,scale,groups,key})
   console.log(key,floor,w,h,counts.join(','))
   if(key==='the-lab'){fs.writeFileSync('Atlas/Levels/'+key+'_'+floor+'.png',Buffer.from(data,'base64'));continue}
   const head=Buffer.alloc(12);head.writeInt32LE(+floor);head.writeInt32LE(w,4);head.writeInt32LE(h,8)
   chunks.push(head,z.gunzipSync(Buffer.from(data,'base64')))
  }
  if(chunks.length)fs.writeFileSync('Atlas/Levels/'+key+'.nav',z.gzipSync(Buffer.concat(chunks),{level:9}))
 }
 await browser.close()
})().catch(e=>{console.error(e);process.exit(1)})
