// Original approximate regional sketches. Positions in percent of the calibrated plane.
// Generate with playwright-core and installed Chrome after building the mobile pin data.
const {chromium}=require('playwright-core'),fs=require('fs')
const bounds=require('./map-bounds.json'),places=require('../mini/plans/places.json')
// Main water outlines, principal road axes and landmark blocks (cx cy w h angle).
const plots={
woods:[
'0 0 100 0 100 27 81 28 76 25 72 19 64 16 58 13 55 9 44 8 39 5 31 8 20 9 0 10;28 100 31 92 32 84 35 81 36 76 40 72 45 73 49 76 51 84 49 92 53 100;41 25 45 24 46 28 44 31 42 30;47 30 49 29 51 32 49 35 46 33;51 15 53 16 52 21 50 19',
'20 98 21 87 18 80 20 71 29 63 35 63 45 60 51 64 56 75 58 85 63 94 79 92 86 87 86 76 84 69 86 61;29 63 30 55 27 46 23 37 25 30 33 23 39 16 51 17 64 23 74 34 80 40 83 52 86 61;80 29 79 40 69 47 67 56;36 63 42 68 48 69 52 65;25 32 32 35 42 36 49 42 58 42 69 47;56 99 59 92 63 94',
'44 67 4 2 -12;46 64 2 3 12;48 66 2 2 0;59 85 5 4 14;24 32 3 2 -22;27 30 2 2 15;81 40 4 2 5;82 52 4 2 21;52 17 3 2 0;30 15 3 2 0'],
'streets-of-tarkov':['',
'52 5 52 26 52 48 52 73 52 97;7 35 33 37 52 38 71 39 96 40;20 64 35 66 52 64 74 61 87 60;52 81 72 79 87 78;52 90 70 89 92 87;87 44 87 71 87 89;25 63 25 88 52 90;15 35 15 48 16 64;15 52 30 54 52 53;32 37 30 54 34 66;66 39 66 61 65 80;25 75 37 74;43 37 43 53',
'43 73 12 11 0;30 81 7 11 0;35 83 5 8 0;59 44 10 6 2;56 48 3 6 2;76 31 17 11 3;38 26 12 8 0;39 33 8 4 0;47 47 6 8 0;62 29 9 9 3;14 28 12 10 0;82 84 8 6 0;73 70 11 10 -6;90 52 6 10 0;20 51 6 8 0;15 71 10 9 0;42 84 10 7 0;58 68 7 9 -5;61 76 6 5 0;41 60 9 7 0;29 71 6 5 0;81 63 8 4 0;36 47 7 7 0;60 56 10 5 0'],
customs:['65 0 68 0 69 19 72 36 71 48 74 57 74 74 70 83 69 100 65 100 66 82 70 72 70 58 67 47 68 34',
'3 55 12 56 22 58 28 62 37 61 44 60 54 61 62 59 73 58 82 55 97 55;44 60 46 71 47 84;33 61 34 44 34 25;15 55 16 38 28 35 35 36 49 41 61 46 63 59;80 56 80 34 87 17',
'85 35 7 11 1;48 86 6 3 4;43 84 2 6 0;46 33 6 8 0;57 28 4 5 0;55 40 5 6 0;34 44 6 9 0;34 25 3 3 0;12 44 5 8 0;29 39 4 10 0;21 44 6 12 0;13 35 5 6 0;27 62 4 3 0;61 46 4 6 0;47 54 5 6 0;58 55 6 4 0'],
reserve:['','11 42 23 39 41 40 57 40 80 40 91 45;30 20 30 48 33 61 49 66 66 62 82 64;56 21 55 39 53 52 53 68 49 79;30 52 46 54 69 55 82 55;60 39 66 54 65 70',
'22 23 7 12 0;50 82 6 5 0;57 53 7 6 0;72 48 9 6 0;46 48 9 7 0;77 61 6 10 0;66 67 11 5 0;60 45 8 5 0;35 45 7 7 0;21 10 12 4 0;33 56 7 4 0;39 61 6 4 0;49 37 8 3 0;38 34 8 3 0;50 33 8 3 0;39 30 8 3 0;51 29 8 3 0;40 26 8 3 0'],
shoreline:['0 75 13 77 19 76 30 79 43 85 50 86 60 81 70 83 78 90 100 87 100 100 0 100;46 37 48 38 48 56 50 70 52 75 52 90 48 88 48 76 45 65 45 49',
'0 70 13 72 28 74 43 81 50 82 60 78 69 79 85 85 100 80;15 72 15 54 24 49 39 41 49 40 66 33 72 21;39 41 42 56 47 57 55 58 63 65;49 40 49 32;47 57 44 81;51 82 54 91',
'43 32 8 4 2;53 32 8 4 -2;48 26 6 4 0;46 57 4 5 0;64 65 3 4 0;44 81 3 3 0;54 91 4 5 0;18 81 4 3 0;72 21 6 4 0;24 49 5 4 0'],
lighthouse:['0 0 31 0 32 30 38 43 35 50 42 62 36 70 40 85 46 100 0 100;38 34 56 34 67 32 81 28 80 30 63 36 41 36',
'48 2 47 16 46 31 51 39 51 49 48 60 45 72 46 87 53 99;39 49 51 49 61 44 75 39;48 60 56 55 62 64;45 72 39 81 29 83 13 87;44 29 66 29 66 13 45 13 44 29',
'13 87 13 8 -12;45 22 5 9 0;58 15 12 4 0;66 19 6 6 0;61 64 6 4 0;59 55 7 4 0;51 7 6 6 0;37 49 7 4 0;60 9 6 3 0'],
interchange:['','24 0 26 33 28 51 28 94;27 16 53 14 76 14 80 22 80 72 69 80 41 80 28 73;28 48 45 48;38 17 38 74 28 75','61 24 24 12 0;69 46 10 31 0;61 67 24 13 0;76 14 6 5 0;52 87 9 4 0'],
'ground-zero':['','51 0 48 34 50 56 54 72 61 100;12 42 48 40 86 46;52 71 75 65 97 47','86 25 15 21 0;68 67 12 21 0;71 92 12 10 0;39 32 10 13 0;28 26 9 19 0;39 84 14 17 0;31 55 16 15 0;39 47 8 8 0;59 56 10 12 0;44 71 11 7 0'],
factory:['','','22 39 8 22 0;59 25 12 7 0;73 67 10 7 0;58 33 10 5 0;31 69 10 8 0;43 51 7 8 0'],
'the-lab':['','','18 31 18 25 0;60 85 15 9 0;78 65 12 16 0;44 36 17 11 0;44 16 18 7 0;19 73 10 8 0;19 82 10 8 0'],
terminal:['0 0 8 0 10 30 21 37 15 55 18 80 15 100 0 100','44 2 44 41 34 72','34 72 12 8 0;44 41 10 6 0;12 27 9 4 0']}
;(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true})
 const page=await browser.newPage()
 fs.mkdirSync('Atlas/Field',{recursive:true})
 for(const [key,paths] of Object.entries(plots)){
 const [[x,z],[a,b]]=bounds[key].bounds
 const ratio=key==='factory'?Math.abs((b-z)/(a-x)):key==='the-lab'?720/586:Math.abs((a-x)/(b-z))
 const pins=require('../dist/mobile/regular-'+key+'-pins.json').filter(p=>['box','loot','lock'].includes(p[3])).map(p=>p.slice(0,2))
 const heights=require('../mini/plans/heights.json')[key[0].toUpperCase()+key.slice(1)]||[]
 const img=await page.evaluate(({ratio,paths,pins,heights,key,places})=>{
 const can=document.createElement('canvas'),g=can.getContext('2d')
 const W=can.width=Math.round(1820*Math.min(1,ratio)),H=can.height=Math.round(1820*Math.min(1,1/ratio))
 const outdoor=heights.length>0,indoor=['factory','the-lab'].includes(key)
 g.fillStyle=outdoor?'#34483e':'#333e41';g.fillRect(0,0,W,H)
 if(outdoor){
 // Sampled elevation, with a five-metre contour interval.
 const step=5,field=[]
 for(let y=0;y<H;y+=step){
 let row=[]
 for(let x=0;x<W;x+=step){
 let u=x/W*1000,v=y/H*1000,total=0,n=0
 for(const [i,j,h] of heights){
 const d=1/((u-i)**2+(v-j)**2+150)
 total+=h*d*d;n+=d*d
 }
 const h=total/n
 const delta=Math.min(1,Math.abs(h%5)/5)
 g.fillStyle=delta<.04?'#92ac8533':h>(row[row.length-1]??h)?'#b1cc8912':'#15231e18'
 g.fillRect(x,y,step,step);row.push(h)
 }
 field.push(row)
 }
 }
 let seed=8736
 const rand=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296)
 for(let i=0;i<8000&&outdoor;i++){
 const x=rand()*W,y=rand()*H
 if(Math.sin(x*.025)+Math.cos(y*.029)+Math.sin((x+y)*.043)>.4)continue
 g.fillStyle=i%2?'#20372f5e':'#72917335';g.beginPath();g.arc(x,y,rand()*8+2,0,Math.PI*2);g.fill()
 }
 const sets=paths.map(s=>s?s.split(';').map(l=>l.split(' ').map(Number)):[])
 for(let t=0;t<2;t++)for(const p of sets[t]){
 g.beginPath();for(let i=0;i<p.length;i+=2)g.lineTo(p[i]*W/100,p[i+1]*H/100)
 g.lineJoin='round';g.lineCap='round'
 if(!t){g.closePath();g.strokeStyle='#7a8a74';g.lineWidth=7;g.stroke();g.fillStyle='#214959';g.fill()}
 else{g.strokeStyle='#273131';g.lineWidth=key==='streets-of-tarkov'?29:15;g.stroke();g.strokeStyle='#818278';g.lineWidth-=5;g.stroke()
 g.setLineDash([9,11]);g.lineWidth=1.5;g.strokeStyle='#d2ccb1';g.stroke();g.setLineDash([])}
 }
 function block(x,y,w,h,ang){
 g.save();g.translate(x,y);g.rotate(ang*Math.PI/180)
 g.fillStyle='#182626';g.fillRect(-w/2-2,-h/2-2,w+5,h+7)
 g.fillStyle='#998f73';g.fillRect(-w/2,-h/2,w,h)
 g.fillStyle='#b9ac89';g.fillRect(-w/2,-h/2,w,Math.min(5,h*.25))
 g.strokeStyle='#6b6858';g.strokeRect(-w/2+4,-h/2+4,w-8,h-8);g.restore()
 }
 for(let [x,y,w,h,a] of sets[2])block(x*W/100,y*H/100,w*W/100,h*H/100,a)
 if(indoor||key==='interchange')for(const [x,y,f] of places)if(f===0)block(x*W/1e5,y*H/1e5,W*.018,H*.016,0)
 // Mark actual static item/lock locations as fine survey dots, never as walls.
 for(let [x,y] of pins){
 g.fillStyle='#e7d4a654';g.beginPath();g.arc(x*W/1e5,y*H/1e5,indoor?5:3,0,Math.PI*2);g.fill()
 }
 g.strokeStyle='#dce2c214';g.lineWidth=1
 for(let i=0;i<100;i+=5)g.strokeRect(i*W/100,i*H/100,W,H)
 return can.toDataURL('image/jpeg',.91).split(',')[1]
 },{ratio,paths,pins,heights,key,places:places[key]})
 fs.writeFileSync('Atlas/Field/'+key+'.jpg',Buffer.from(img,'base64'))
 }
 await browser.close()
})().catch(err=>{console.error(err);process.exit(1)})
