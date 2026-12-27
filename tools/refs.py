"""Generate compact gradient references from a cached Tarkov.dev item feed. Requires Pillow."""
from PIL import Image
import sys, pathlib, json, concurrent.futures, threading, http.client, time, io, re
feed, cache, out = sys.argv[1:4]
cache=pathlib.Path(cache)
cache.mkdir(exist_ok=True)
local=threading.local()
def get(item):
    key=item["id"]
    if not re.fullmatch('[a-f0-9]{24}',key):return
    file=cache/(key+'.webp')
    for _ in range(2):
        try:
            if not file.exists() and "--offline" in sys.argv:return
            if not file.exists():
                if not getattr(local,'conn',None):
                    local.conn=http.client.HTTPSConnection('assets.tarkov.dev',timeout=12)
                local.conn.request('GET','/'+key+'-grid-image.webp')
                res=local.conn.getresponse()
                data=res.read()
                if res.status==429:time.sleep(30);continue
                if res.status!=200:return
                Image.open(io.BytesIO(data)).verify()
                file.write_bytes(data)
                time.sleep(.18)
            im=Image.open(file).convert('L')
            w,h=im.size
            if min(w,h)<30:return
            # 16x16 horizontal difference hash, stripped of the label and counter bands.
            pixels=list(im.crop((2,int(h*.19),w-2,int(h*.83))).resize((17,16),Image.Resampling.BOX).getdata())
            bits=mask=0
            for y in range(16):
                for x in range(16):
                    j=y*17+x
                    diff=pixels[j+1]-pixels[j]
                    bits=(bits<<1)|int(diff>0)
                    mask=(mask<<1)|int(abs(diff)>=4)
            return bytes.fromhex(key)+bits.to_bytes(32,'little')+mask.to_bytes(32,'little')+bytes(pixels)
        except Exception as e:
            local.conn=None
            time.sleep(.8)
with concurrent.futures.ThreadPoolExecutor(6) as pool, open(out,'wb') as dest:
    for row in pool.map(get,json.load(open(feed))['data']['items'].values()):
        if row:dest.write(row)
