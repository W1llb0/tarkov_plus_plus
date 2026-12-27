"""Read-only grayscale measurements for testing Vision on real reference icons."""
from PIL import Image
import sys,pathlib,random,struct
files=sorted(pathlib.Path(sys.argv[1]).glob('*.webp'))
random.Random(42).shuffle(files)
with open(sys.argv[2],'wb') as out:
    for f in files[:500]:
        im=Image.open(f).convert('L')
        out.write(bytes.fromhex(f.stem)+struct.pack('<ii',*im.size)+im.tobytes())
