import {answer,commands,telegram,catalog} from './worker.mjs'
import {readFile} from 'node:fs/promises'
const api=(method,data)=>telegram(process.env.BOT_TOKEN,method,data)
if(!process.env.BOT_TOKEN)throw Error('BOT_TOKEN required')
if((await api('getWebhookInfo',{})).url)throw Error('Webhook active')
await api('setMyCommands',{commands})
console.log('Polling', (await api('getMe',{})).username)
let offset=0
while(true){
 try{
  for(const u of await api('getUpdates',{offset,timeout:25,allowed_updates:['message']})){
   offset=u.update_id+1
   const response=await answer(u.message,m=>catalog(m).catch(()=>readFile(new URL('../dist/mobile/'+m+'.txt',import.meta.url),'utf8')))
   if(response)await api('sendMessage',response)
  }
 }catch(e){
  if(e.message==='409'||e.message==='401')break
  console.log('Retry',new Date().toISOString())
  await new Promise(r=>setTimeout(r,3000))
 }
}
