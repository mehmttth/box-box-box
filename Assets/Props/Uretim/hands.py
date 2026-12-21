from kit import *
cloth='2347c7'; dark='183285'; light='365feb'; white='f3f5ff'
base='282733'; leather='393642'; top='494550'; grip='191920'; trim='ff7328'
def node(label,par,p=(0,0,0),rot=(0,0,0)):
 o=bpy.data.objects.new(label,None);bpy.context.collection.objects.link(o)
 o.empty_display_size=.009;o.parent=par;o.location=p;o.rotation_euler=rot
 return o
def shell(parent,label,rows,col,n=10):
 v=[];f=[]
 for y,x,z,w,h in rows:
  for i in range(n):
   a=(i+.5)*2*pi/n;v.append((x+w*sin(a),y,z+h*cos(a)))
 for k in range(len(rows)-1):
  for i in range(n):
   a=k*n+i;b=k*n+(i+1)%n;f.append((a,a+n,b+n,b))
 f.extend([tuple(range(n)),tuple(reversed(range(len(v)-n,len(v))))])
 o=mesh(label,v,f,col);o.parent=parent
 return o
def pad(p,label,xyz,dim,col,b=.002,rot=(0,0,0)):
 o=box(label,xyz,dim,col,b,rot);o.parent=p;return o
def cap(p,label,xyz,dim,col):
 o=ball(label,xyz,dim,col,10);o.parent=p
def side(s,pair):
 t='R' if s==1 else 'L'
 root=node('Forearm_'+t,None,(s*.149 if pair else 0,0,0),(0,0,s*.12 if pair else 0))
 # wrist is the local origin
 rows=[(-.295,0,0,.066,.059),(-.26,0,.002,.069,.062),(-.164,0,0,.058,.052),(-.114,0,0,.051,.045),(-.102,0,0,.054,.047),(-.079,0,0,.045,.04),(-.031,0,0,.042,.037)]
 sleeve=shell(root,'RaceSuit_'+t,rows,cloth,12)
 for color in (white,dark,light):
  m=bpy.data.materials.get(color)
  if not m:
   tmp=box('sample',(0,0,0),(.001,)*3,color);m=tmp.data.materials[0];bpy.data.objects.remove(tmp,do_unlink=True)
  sleeve.data.materials.append(m)
 for k in range(len(rows)-1):
  for i in range(12):sleeve.data.polygons[12*k+i].material_index=1 if i==11 else 2 if i in (4,5,6,7) or k==3 else 3 if i==0 else 0
 def band(a,b,r,c,label):shell(root,label,[(a,0,0,r,r*.91),(b,0,0,r,r*.91)],c,12)
 band(-.079,-.026,.046,base,'Gauntlet')
 band(-.07,-.052,.049,grip,'Fastener')
 band(-.05,-.043,.047,top,'Binding')
 band(-.034,-.009,.04,grip,'InnerCuff')
 pad(root,'Strap',(.02*s,-.061,.038),(.03,.023,.009),leather,.003,(0,.47*s,0))
 pad(root,'Tab',(.025*s,-.061,.042),(.012,.013,.004),trim,.001,(0,.47*s,0))
 wrist=node('Wrist_'+t,root,(0,-.015,0),(0,s*(.84 if pair else .18),0))
 shell(wrist,'Glove_'+t,[(-.02,0,0,.033,.029),(.014,0,0,.037,.028),(.048,-.002*s,0,.048,.026),(.082,0,0,.05,.022),(.098,0,-.003,.045,.017)],base)
 pad(wrist,'BackGuard',(0,.055,.021),(.072,.061,.012),leather,.005,(-.07,0,0))
 for j in range(3):pad(wrist,'Flex',(.004*s,.039+j*.01,.028-j*.0007),(.045-j*.003,.003,.002),top,.0007,(-.07,0,.09*s))
 cap(wrist,'Heel',(-.016*s,.041,-.016),(.051,.067,.034),leather)
 pad(wrist,'Traction',(.006*s,.073,-.02),(.062,.028,.01),grip,.004)
 node('Grip_'+t,wrist,(0,.078,-.044))
 def segment(p,r,h,end=False):
  shell(p,'Finger',[(0,0,0,r,r),(.63*h,0,0,r*.98,r*.94),(.91*h,0,0,r*(.88 if end else .94),r*.87),(h,0,0,r*(.48 if end else .88),r*(.48 if end else .86))],leather if end else base,8)
  cap(p,'Joint',(0,0,0),(r*2.04,r*1.93,r*2.04),base)
  pad(p,'Tread',(0,h*.5,-r*.86),(r*1.42,h*.68,r*.39),grip,.0016)
  if not end:pad(p,'Guard',(0,h*.4,r*.89),(r*1.47,h*.58,r*.37),top,.0017)
 for n,x,y,r,a,lens in [('Index',-.034,.09,.012,-.13,[.042,.026,.024]),('Middle',-.011,.094,.012,0,[.044,.031,.025]),('Ring',.012,.092,.0115,.106,[.042,.028,.024]),('Little',.033,.083,.0102,.247,[.035,.022,.019])]:
  p=node(n+'Base_'+t,wrist,(s*x,y,0),(0,0,-s*a))
  for j,h in enumerate(lens):
   p=node(n+str(j+1)+'_'+t,p,(0,lens[j-1] if j else 0,0))
   segment(p,r*(1-.066*j),h,j==2)
 p=node('ThumbBase_'+t,wrist,(-.026*s,.034,-.008),(-.29,0,s*.88))
 for j,h in enumerate([.037,.031,.027]):
  p=node('Thumb'+str(j+1)+'_'+t,p,(0,[0,.037,.031][j],0))
  segment(p,[.018,.0155,.014][j],h,j==2)
def build(name):
 if name!='FPS-Sag':side(-1,name=='FPS-Cift')
 if name!='FPS-Sol':side(1,name=='FPS-Cift')

