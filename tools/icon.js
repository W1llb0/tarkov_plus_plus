// Compact T+ monogram. Generate a Windows BGRA icon without platform graphics dependencies.
const fs=require('fs'),sizes=[16,32,48,64,128,256];
const buf=Buffer.alloc(6+16*sizes.length);
buf.writeUInt16LE(1,2);buf.writeUInt16LE(sizes.length,4);
let offset=buf.length;
const parts=sizes.map((s,i)=>{
 const b=Buffer.alloc(40+s*s*4+Math.ceil(s/32)*4*s),n=6+i*16;
 buf[n]=buf[n+1]=s%256;buf.writeUInt16LE(1,n+4);buf.writeUInt16LE(32,n+6);buf.writeUInt32LE(b.length,n+8);buf.writeUInt32LE(offset,n+12);offset+=b.length;
 b.writeUInt32LE(40);b.writeUInt32LE(s,4);b.writeUInt32LE(s*2,8);b.writeUInt16LE(1,12);b.writeUInt16LE(32,14);
 for(let y=0;y<s;y++)for(let x=0;x<s;x++){
   const u=(x+.5)/s-.5,v=(y+.5)/s-.5;
   const letter=(u>-.40&&u<.07&&v>.18&&v<.35)||(Math.abs(u+.165)<.095&&v>-.35&&v<.28);
   const plus=(Math.abs(u-.22)<.055&&Math.abs(v+.04)<.18)||(Math.abs(u-.22)<.17&&Math.abs(v+.04)<.055);
   const rounded=Math.hypot(Math.max(0,Math.abs(u)-.32),Math.max(0,Math.abs(v)-.32))<.17;
   b.writeUInt32LE(letter||plus?0xfff6f3eb:rounded?0xff101111:0,40+4*(y*s+x));
 }
 return b;
});
fs.writeFileSync('TarkovPlus.ico',Buffer.concat([buf,...parts]));
