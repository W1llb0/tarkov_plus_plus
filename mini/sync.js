// Telegram CloudStorage is scoped to the current bot and Telegram account.
// Each mode uses a single value. Keep local edits until Telegram acknowledges them.
const cloud=window.Telegram?.WebApp
const account=cloud?.initDataUnsafe?.user?.id
const supported=!!(account&&cloud?.CloudStorage&&cloud.isVersionAtLeast('6.9'))
const pref='cloud-'+account
const enabled=()=>supported&&read(pref,false)
const favoriteKey=m=>enabled()?pref+'-'+m:m
let queue=Promise.resolve()
function callStorage(method,...args){
 return new Promise((resolve,reject)=>{
  const timer=setTimeout(()=>reject(Error('timeout')),8000)
  cloud.CloudStorage[method](...args,(err,data)=>{
   clearTimeout(timer)
   if(err||data===false)reject(Error('storage'))
   else resolve(data)
  })
 })
}
function renderCloud(){
 const el=$('#cloud')
 el.hidden=tab!==1||!supported
 el.textContent=enabled()?'Синхронизация Telegram включена · отключить':'Синхронизировать избранное в Telegram'
}
function remember(id){
 save(favoriteKey(mode),[...favorites])
 if(!enabled())return
 const k=favoriteKey(mode)+'-edits'
 save(k,{...read(k,{}),[id]:favorites.has(id)})
 synchronize(mode)
}
function synchronize(m){
 if(!enabled())return
 const k=favoriteKey(m),remote='favorites_'+m
 queue=queue.then(async()=>{
  if(!enabled())return
  const raw=await callStorage('getItem',remote)
  if(!enabled())return
  const ids=new Set(raw?raw.split(','):[])
  if([...ids].some(id=>!/^[0-9a-f]{24}$/.test(id)))throw Error('format')
  const edits=read(k+'-edits',{})
  for(const [id,on] of Object.entries(edits))on?ids.add(id):ids.delete(id)
  const value=[...ids].join(',')
  if(value.length>4096)throw Error('limit')
  if(value!==(raw||''))await callStorage('setItem',remote,value)
  if(!enabled())return
  const pending=read(k+'-edits',{})
  for(const [id,on] of Object.entries(pending)){
   if(edits[id]===on)delete pending[id]
   else on?ids.add(id):ids.delete(id)
  }
  save(k+'-edits',pending)
  save(k,[...ids])
  if(m===mode){
   favorites=ids
   if(!dialog.open&&tab!==2)render()
   $('#syncNote').textContent='Избранное в Telegram · '+modes[m]
  }
 }).catch(e=>{
  if(m===mode)$('#syncNote').textContent=e.message==='limit'?'В облаке помещается 163 предмета на режим. Остальные сохранены локально.':'Нет связи с Telegram. Изменения сохранены на устройстве.'
 })
}
function switchCloud(){
 if(enabled()){
  save(pref,false)
  for(const m of Object.keys(modes))save(m,read(pref+'-'+m,read(m,[])))
 }else{
  save(pref,true)
  for(const m of Object.keys(modes)){
   const pending=Object.fromEntries(read(m,[]).map(id=>[id,true]))
   save(favoriteKey(m)+'-edits',{...pending,...read(favoriteKey(m)+'-edits',{})})
   save(favoriteKey(m),read(m,[]))
   synchronize(m)
  }
 }
 $('#syncNote').textContent=''
 renderCloud()
}
