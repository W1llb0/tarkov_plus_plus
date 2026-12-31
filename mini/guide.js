// Functions are invoked by app.js once the mode's catalog has arrived.
const art=id=>'https://assets.tarkov.dev/'+id+'-image.webp'
const atlas=['Локации','Боссы','Оружие','Боеприпасы','Броня','Ключи','Задания','Убежище','Крафты','Каппа','Медицина','Контейнеры']
const categories=[null,null,'gun','ammo','armor','keys',null,null,null,null,'meds','container']
const covers=['covers/customs.jpg','https://assets.tarkov.dev/killa-portrait.png',art('5447a9cd4bdc2dbd208b4567'),art('54527a984bdc2d4e668b4567'),art('64afc71497cf3a403c01ff38'),art('5448ba0b4bdc2d02308b456c'),'https://assets.tarkov.dev/657315ddab5a49b71f098853.webp',art('5d1b327086f7742525194449'),art('5d1b376e86f774252519444e'),art('5c093ca986f7740a1867ab12'),art('544fb45d4bdc2dee738b4568'),art('590c60fc86f77412b13fddcf')]
function matches(i,j){
 if(j===3)return !!i.ammo
 if(j===4)return i.types.some(t=>['armor','helmet','armorPlate'].includes(t))
 return i.types.includes(categories[j])
}
const photo=src=>src&&(/^https:\/\/assets\.tarkov\.dev\/[a-z\d_.-]+$/i.test(src)||src==='field.jpg'||/^covers\/[a-z0-9-]+\.(jpg|svg)$/.test(src))?'<img loading="lazy" alt="" src="'+esc(src)+'">':''
function directory(){
 const counts=[wiki.maps.length,wiki.bosses.length,0,0,0,0,wiki.tasks.length,wiki.rooms.length,wiki.crafts.length,wiki.Goals.filter(g=>g.Kind==='Каппа').length]
 return atlas.map((title,j)=>'<button data-guide="'+j+'" class="cover c'+j+'">'+photo(covers[j])+'<span><small>'+String(j+1).padStart(2,'0')+' / '+(counts[j]||rows.filter(i=>matches(i,j)).length)+'</small>'+title+'</span></button>').join('')
}
function section(title,html){return html?'<h3>'+esc(title)+'</h3>'+html:''}
function entry(name,caption,img,content){
 return '<details class="entry"><summary>'+photo(img)+'<span>'+esc(name)+'<small>'+esc(caption)+'</small></span></summary><article>'+content+'</article></details>'
}
function related(ids){return ids.filter(id=>items.has(id)).map(id=>part(id,1)).join('')}
function mapBase(m){return ({'night-factory':'factory','the-lab':'labs','streets-of-tarkov':'streets','the-labyrinth':'labyrinth','ground-zero-21':'ground-zero','ground-zero-tutorial':'ground-zero','the-lab-dark':'labs'})[m.slug]||m.slug}
function coverForMap(m){
 const base=mapBase(m)
 const night=['night-factory','the-lab-dark'].includes(m.slug)
 return 'covers/'+base+(night?'-night':'')+(modelFiles[base]?'.jpg':'.svg')
}
function mapButton(m){
 const base=mapBase(m)
 const map=base==='end-of-the-line'?'':'<button class="map" data-slug="'+esc(m.slug)+'" data-map="'+esc(base)+'" data-place="'+esc(m.name)+'">Открыть карту  ⤢</button>'
 return modelFiles[base]?'<div class="mapChoice">'+map+'<button class="map" data-map="'+esc(base)+'" data-place="'+esc(m.name)+'" data-model="1" data-slug="'+esc(m.slug)+'">◇  3D-модель</button></div>':map
}
function mapEntry(m){
 const map=mapButton(m)
 const enemies=wiki.bosses.filter(b=>m.bosses.includes(b.id))
 const faces=enemies.map(b=>'<button class="face" data-boss="'+esc(b.id)+'">'+photo(b.img)+esc(b.name)+'</button>').join('')
 return entry(m.name,[m.minutes&&m.minutes+' мин',m.players&&m.players+' игроков','Выходы · '+m.exits.length].filter(Boolean).join('   /   '),coverForMap(m),
 map+'<p>'+esc(m.text)+'</p>'+section('Выходы',m.exits.map(x=>'<div class="exit">'+esc(x)+'</div>').join(''))+section('Боссы и свита',faces)+section('Ключи',related(m.keys)))
}
function bossEntry(b){
 const parts={Head:'Голова',Chest:'Грудь',Stomach:'Живот',LeftArm:'Левая рука',RightArm:'Правая рука',LeftLeg:'Левая нога',RightLeg:'Правая нога'}
 const maps=wiki.maps.filter(m=>m.bosses.includes(b.id)).map(m=>m.name)
 const hp=b.hp.reduce((sum,h)=>sum+h[1],0)
 return entry(b.name,maps.join(' · ')||'Досье',b.img,
 section('Здоровье · '+hp,b.hp.map(([id,n])=>meter(parts[id]||id,n,Math.max(...b.hp.map(h=>h[1])))).join(''))+section('Варианты экипировки',related(b.gear)))
}
function meter(label,n,max){
 return '<div class="meter"><span>'+esc(label)+'</span><i style="--n:'+Math.min(100,n*100/max)+'%"></i><b>'+esc(n)+'</b></div>'
}
function records(q){
 const contains=s=>key(s||'').includes(q)
 const needed=id=>items.get(id)?.search.includes(q)
 if(filter===0)return wiki.maps.filter(m=>contains(m.name)||m.exits.some(contains)||m.keys.some(needed)).map(m=>()=>mapEntry(m))
 if(filter===1)return wiki.bosses.filter(b=>contains(b.name)||contains(b.id)||wiki.maps.some(m=>m.bosses.includes(b.id)&&contains(m.name))).map(b=>()=>bossEntry(b))
 if(filter===6)return wiki.tasks.filter(t=>[t.name,t.npc,t.map,...t.steps].some(contains)||wiki.Goals.some(g=>g.Code.startsWith(t.id)&&g.Ids.some(needed))).map(t=>()=>entry(t.name,[t.npc,t.map,t.level&&'Ур. '+t.level,t.kappa&&'Каппа'].filter(Boolean).join(' · '),t.img,
 pinTask(t.id)+(t.xp?pair('Опыт','+ '+t.xp.toLocaleString('ru-RU')):'')+'<ol>'+t.steps.map(s=>'<li>'+esc(s)+'</li>').join('')+'</ol>'+section('Ключи',related(t.keys))+section('Предметы',wiki.Goals.filter(g=>g.Code.startsWith(t.id+':')).map(requirements).join(''))))
 if(filter===7)return wiki.rooms.filter(r=>contains(r.name)||r.levels.some(l=>l.parts.some(([id])=>needed(id)))).map(r=>()=>entry(r.name,'Уровней · '+r.levels.length,r.img,r.levels.map(l=>section('Ур. '+l.n+(l.seconds?'   /   '+Math.ceil(l.seconds/60)+' мин':''),'<p>'+esc(l.text)+'</p>'+l.parts.map(([id,n,fir])=>(fir?'<small>Найти в рейде</small>':'')+part(id,n)).join(''))).join('')))
 if(filter===8)return wiki.crafts.filter(c=>items.has(c.product)&&(contains(c.station)||needed(c.product)||c.parts.some(r=>needed(r[0])))).map(c=>()=>entry(items.get(c.product).name+' × '+c.count,c.station+' · '+Math.ceil(c.duration/60)+' мин',art(c.product),part(c.product,c.count)+craftEstimate(c)+section('Компоненты',c.parts.map(r=>part(...r)).join(''))))
 return wiki.Goals.filter(g=>g.Kind==='Каппа'&&g.Ids.some(needed)).map(g=>()=>kappaGoal(g))
}
