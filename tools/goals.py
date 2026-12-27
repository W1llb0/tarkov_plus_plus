"""Build the small offline task/key index from the six Tarkov.dev feeds per mode."""
import json,sys,pathlib,collections
output={}
for m in ['regular','pve','pvp-season']:
    def read(name):return json.load(open(pathlib.Path(sys.argv[1])/(m+'_'+name)))['data']
    items=json.load(open(pathlib.Path(sys.argv[2])/('tpp-'+m+'_items')))['data']['items']
    goals=[]
    keys=collections.defaultdict(list)
    def goal(code,category,dest,ids,count,fir=False):
        ids=[i for i in ids if i in items]
        if ids and count:goals.append(dict(Code=code,Kind=category,Target=dest,Ids=ids,Count=int(count),Fir=bool(fir)))
    loc=read('tasks_ru')
    for t in read('tasks')['tasks'].values():
        name=loc.get(t['name']) or t['normalizedName']
        for k in t.get('neededKeys') or []:
            for i in k['keys']:keys[i].append(name)
        kind='Каппа' if t['normalizedName']=='collector' else 'Задания'
        if t['kappaRequired'] and kind!='Каппа':name+=' • K'
        given={i for o in t['objectives'] if o['type'] in ['giveItem','plantItem','mark'] for i in o.get('items',[])}
        for o in t['objectives']:
            if o.get('optional'):continue
            ty=o['type']
            ids=o.get('items') or [o.get('item')]
            if ty=='findItem' and any(i in given for i in ids):continue
            if ty in ('giveItem','findItem','plantItem','mark','buildWeapon'):
                goal(t['id']+':'+o['id'],kind,name,ids,o.get('count',1),o.get('foundInRaid'))
    loc=read('hideout_ru')
    for s in read('hideout').values():
        for l in s['levels']:
            for req in l['itemRequirements']:
                goal(req['id'],'Убежище',(loc.get(s['name']) or s['normalizedName'])+' · ур. '+str(l['level']),[req['item']],req['count'],(req.get('attributes') or {}).get('foundInRaid'))
    loc=read('maps_ru')
    doors=collections.defaultdict(set)
    for a in read('maps')['maps'].values():
        for lock in a['locks']:
            if lock['key']:doors[lock['key']].add((loc.get(a['name']) or a['normalizedName'])+(' (питание)' if lock.get('needsPower') else ''))
    info={i:', '.join(sorted(doors[i]))+('  /  '+', '.join(dict.fromkeys(keys[i])) if keys[i] else '') for i in set(doors)|set(keys)}
    grouped={}
    for g in goals:
        key=(g['Code'].split(':')[0],g['Target'],tuple(sorted(g['Ids'])),g['Fir'])
        if key in grouped:grouped[key]['Count']+=g['Count']
        else:grouped[key]=g
    goals=list(grouped.values())
    output[m]=dict(Goals=goals,Doors=info)
    print(m,len(goals),len(set(g['Code'] for g in goals)),len(info))
json.dump(output,open('Goals.json','w'),ensure_ascii=False,separators=(',',':'))
