import bpy, bmesh, math
from math import sin,cos,pi,radians
from mathutils import Vector
NAVY='263653'; DARK='182132'; RUBBER='20232c'; GREY='657186'; SILVER='b7c4d1'; WHITE='f2f3f1'; ORANGE='ff6023'; RED='dd302b'; BLUE='2177da'; YELLOW='ffbd29'; BLACK='10141b'
def mesh(label,verts,faces,color):
 m=bpy.data.meshes.new(label)
 m.from_pydata(verts,[],faces)
 m.update()
 o=bpy.data.objects.new(label,m)
 bpy.context.collection.objects.link(o)
 color=color.strip('#')
 mat=bpy.data.materials.get(color)
 if mat is None:
  mat=bpy.data.materials.new(color)
  rgb=[(v/12.92 if v<.04045 else ((v+.055)/1.055)**2.4) for v in [x/255 for x in bytes.fromhex(color)]]
  mat.diffuse_color=(*rgb,1)
  mat.use_nodes=True
  bs=mat.node_tree.nodes.get('Principled BSDF')
  bs.inputs['Base Color'].default_value=mat.diffuse_color
  bs.inputs['Roughness'].default_value=.58
  bs.inputs['Metallic'].default_value=.48 if color in [SILVER,GREY] else .04
 m.materials.append(mat)
 return o
def box(label,xyz,dims,color,bevel=0,rot=(0,0,0)):
 x,y,z=[abs(d)/2 for d in dims]
 o=mesh(label,[(a,b,c) for c in [-z,z] for a,b in [(-x,-y),(x,-y),(x,y),(-x,y)]],[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],color)
 if bevel:
  mod=o.modifiers.new('Chamfer','BEVEL');mod.width=min(bevel,.85*min(x,y,z));mod.segments=1
 o.location=xyz;o.rotation_euler=rot
 return o
def axisrot(o,axis):
 o.rotation_euler={'Z':(0,0,0),'X':(0,pi/2,0),'Y':(-pi/2,0,0)}[axis]
 return o
def cyl(label,xyz,radius,depth,color,axis='Z',n=16,r2=None):
 r2=radius if r2==None else r2
 v=[(r*cos(i*2*pi/n),r*sin(i*2*pi/n),z) for z,r in [(-depth/2,radius),(depth/2,r2)] for i in range(n)]
 f=[list(reversed(range(n))),list(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
 o=mesh(label,v,f,color);o.location=xyz
 return axisrot(o,axis)
def rod(label,a,b,radius,color,n=12,r2=None):
 a,b=Vector(a),Vector(b)
 o=cyl(label,(a+b)/2,radius,(b-a).length,color,n=n,r2=r2)
 o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler()
 return o
def ball(label,xyz,dims,color,n=16):
 o=mesh(label,[],[],color);bm=bmesh.new()
 bmesh.ops.create_uvsphere(bm,u_segments=n,v_segments=max(n//2,4),radius=.5)
 for v in bm.verts:v.co=Vector([a*b for a,b in zip(v.co,dims)])
 bm.to_mesh(o.data);bm.free();o.location=xyz
 return o
def ring(label,xyz,major,minor,color,axis='Z',n=24):
 v=[];f=[]
 for i in range(n):
  a=i*2*pi/n
  for j in range(8):
   b=j*pi/4;r=major+minor*cos(b)
   v.append((r*cos(a),r*sin(a),minor*sin(b)))
   x=i*8;y=((i+1)%n)*8;k=(j+1)%8
   f.append((x+j,y+j,y+k,x+k))
 o=mesh(label,v,f,color);o.location=xyz
 return axisrot(o,axis)

