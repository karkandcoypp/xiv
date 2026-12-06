"""Rasterize the native ImGui test draw lists without third-party packages."""
import json, math, struct, zlib, pathlib, sys
folder=pathlib.Path(sys.argv[1])
for tab in sys.argv[2:] or ['home','collection','shopping','materials']:
 d=json.loads((folder/f'relicplanner-{tab}.json').read_text(encoding='utf-8-sig'))
 w,h=d['Width'],d['Height'];fw,fh=d['TextureWidth'],d['TextureHeight']
 font=(folder/f"font-{d['Font']}.rgba").read_bytes();out=bytearray(w*h*3)
 for dl in d['Lists']:
  vs=dl['Vertices'];ix=dl['Indices']
  for cmd in dl['Commands']:
   cx,cy,cw,ch=cmd['Clip']
   for off in range(cmd['Offset'],cmd['Offset']+cmd['Count'],3):
    a,b,c=[vs[ix[k]+cmd['VertexOffset']] for k in range(off,off+3)]
    left=max(0,int(cx),math.floor(min(a[0],b[0],c[0])));right=min(w,int(cw),math.ceil(max(a[0],b[0],c[0])))
    top=max(0,int(cy),math.floor(min(a[1],b[1],c[1])));bottom=min(h,int(ch),math.ceil(max(a[1],b[1],c[1])))
    den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
    if abs(den)<1e-8:continue
    colors=[[(int(v[4])>>s)&255 for s in (0,8,16,24)] for v in (a,b,c)]
    for y in range(top,bottom):
     for x in range(left,right):
      u=((b[1]-c[1])*(x+.5-c[0])+(c[0]-b[0])*(y+.5-c[1]))/den
      v=((c[1]-a[1])*(x+.5-c[0])+(a[0]-c[0])*(y+.5-c[1]))/den
      t=1-u-v
      if min(u,v,t)<-1e-7:continue
      tx=max(0,min(fw-1,int((u*a[2]+v*b[2]+t*c[2])*fw)));ty=max(0,min(fh-1,int((u*a[3]+v*b[3]+t*c[3])*fh)))
      fp=(ty*fw+tx)*4;alpha=(u*colors[0][3]+v*colors[1][3]+t*colors[2][3])*font[fp+3]/65025
      if alpha<=0:continue
      pos=(y*w+x)*3
      for k in range(3):
       color=(u*colors[0][k]+v*colors[1][k]+t*colors[2][k])*font[fp+k]/255
       out[pos+k]=max(0,min(255,round(color*alpha+out[pos+k]*(1-alpha))))
 def chunk(kind,data):return struct.pack('!I',len(data))+kind+data+struct.pack('!I',zlib.crc32(kind+data)&0xffffffff)
 scan=b''.join(b'\0'+out[y*w*3:(y+1)*w*3] for y in range(h))
 png=b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('!IIBBBBB',w,h,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(scan))+chunk(b'IEND',b'')
 path=folder/f'relicplanner-{tab}.png';path.write_bytes(png);print(path,flush=True)
