from kit import *
from mathutils import Matrix

# All local dimensions in mm. X across the desk, Z vertical.
K='36333c'; G='605b65'; P='93288f'; L='a6da25'; W='ffe2c5'
F='bab0b7'; A='f5a30c'; V='8e35b8'; S=(-1,1)
def u(pt):return tuple(t*.001 for t in pt)
def B(x,y,z,w,d,h,c=K,b=0,rx=0,ry=0,rz=0):
 return box('Panel',u((x,y,z)),u((w,d,h)),c,b*.001,tuple(map(radians,(rx,ry,rz))))
def C(x,y,z,r,h,c=K,a='Z',n=12,t=None):
 return cyl('Fitting',u((x,y,z)),r*.001,h*.001,c,a,n,None if t is None else t*.001)
def R(p,q,r,c=K,t=None,n=8):
 return rod('Bar',u(p),u(q),r*.001,c,n,None if t is None else t*.001)
def E(x,y,z,w,d,h,c=K,n=10):
 return ball('Pad',u((x,y,z)),u((w,d,h)),c,n)
def T(x,y,z,r,s,c=K,a='Z',n=16):
 return ring('Rim',u((x,y,z)),r*.001,s*.001,c,a,n)
def path(points,r,c=K,n=8):
 # Swept tube with mitred corners
 pts=list(map(Vector,points)); verts=[];faces=[]
 vs=[(q-p).normalized() for p,q in zip(pts,pts[1:])]
 side=vs[0].orthogonal().normalized()
 for i,p in enumerate(pts):
  t=(vs[max(0,i-1)]+vs[min(len(vs)-1,i)]).normalized()
  up=t.cross(side)
  if up.length < .0001:up=t.orthogonal()
  up.normalize(); side=up.cross(t)
  for j in range(n):
   a=j*2*pi/n
   verts.append(u(p+r*(cos(a)*side+sin(a)*up)))
   if i:
    k=i*n+j;l=i*n+(j+1)%n
    faces.append((k-n,l-n,l,k))
 faces+=[tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))]
 return mesh('Bend',verts,faces,c)
def flat(pts,y,d,c,top=False):
 # Extruded profile, winding standardized for concave polygons
 if sum(a*v-b*w for (a,b),(w,v) in zip(pts,pts[1:]+pts[:1]))<0:pts=pts[::-1]
 n=len(pts);verts=[u((x,z,y+s*d/2) if top else (x,y-s*d/2,z)) for s in S for x,z in pts]
 faces=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
 return mesh('Profile',verts,faces,c)
def vessel(x,y,profile,c,n=10):
 verts=[u((x+r*cos((i+.5)*2*pi/n),y+r*sin((i+.5)*2*pi/n),z)) for r,z in profile for i in range(n)]
 faces=[tuple(reversed(range(n))),tuple(range(len(verts)-n,len(verts)))]
 for j in range(0,len(verts)-n,n):
  for i in range(n):
   a=j+i;b=j+(i+1)%n;faces.append((a,b,b+n,a+n))
 return mesh('Shell',verts,faces,c)
def place(x,y,z,heading,fn,*args):
 old=set(bpy.context.collection.objects);fn(*args)
 m=Matrix.Translation(u((x,y,z)))@Matrix.Rotation(radians(heading),4,'Z')
 for o in set(bpy.context.collection.objects)-old:
  o.location=m@o.location
  o.rotation_euler=(m.to_3x3()@o.rotation_euler.to_matrix()).to_euler()
def caster(x=0,y=0):
 for s in S:
  C(x+s*10,y,27,26,17,K,'X');C(x+s*19,y,27,21,4,G,'X')
 C(x,y+4,32,29,13,K,'X',10);B(x,y+11,49,18,26,19,K,4);C(x,y+12,69,8,29,SILVER)
def chairbase():
 for i in range(5):
  a=i*2*pi/5;x,y=290*sin(a),-290*cos(a)
  caster(x,y)
  R((x,y+12,92),(0,0,138),27,K,43,6)
 C(0,0,154,61,65,K);C(0,0,221,48,91,K);C(0,0,300,29,92,SILVER)
def arm():
 B(0,0,40,58,63,80,K,6);B(0,0,115,68,88,133,K,6);B(0,0,202,90,244,78,K,24)
def seat():
 B(0,-5,419,498,464,135,P,50);B(0,0,455,434,399,84,'a931a1',40)
def back(padded=False):
 B(0,217,558,142,58,234,K,12,-7)
 B(0,254,805,474,109,537,K,52,-7)
 if padded:
  B(0,214,805,454,124,526,P,53,-7)
  E(0,165,795,422,86,475,P,12).rotation_euler.x=-.12
def keyboard():
 B(0,0,10,435,162,20,K,9)
 for j in range(5):
  for i in range(15):
   if (j==0 and 4<=i<=8) or (j==1 and i==11): continue
   w=6 if j==0 and i==3 else 2 if j==1 and i==10 else 1
   green=(j==4 and 2<=i<=10) or (i==11 and j==2) or (j==1 and i in (10,13))
   B((i-7+(w-1)/2)*27,(j-2)*28,24,w*27-3,23,12,L if green else G,3)
def mug():
 vessel(0,0,[(39,0),(45,7),(45,95),(43,98),(36,98),(36,12)],W)
 path([(39,74,73),(65,74,73),(77,74,60),(77,74,35),(66,74,22),(39,74,22)],7,W).location.y=-.074
def pens():
 vessel(0,0,[(41,0),(47,6),(47,90),(41,90),(41,9)],G)
 for i,c in enumerate([ORANGE,YELLOW,A,K]):
  x=(i-1.5)*18;y=i%2*19-9;p=(x*1.46,y*2,[141,164,170,146][i])
  R((x*.35,y,28),p,10,c)
  R(p,(x*1.61,y*2.1,p[2]+14),10,W if i in (1,2) else c,5)
  if i in (1,2):R((x*1.61,y*2.1,p[2]+14),(x*1.69,y*2.2,p[2]+23),5,K,1)
def vesa(x=0):
 B(x,0,330,120,30,112,K,9)
 for s in S:
  for t in S:C(x+43*s,0,330+36*t,10,41,GREY,'Y',6)
def stand():
 B(0,50,15,180,145,30,K,10);B(0,53,169,64,53,302,K,5);E(0,42,311,99,69,94,G)
def monitor(mode=0):
 stand();vesa()
 B(0,-54,330,574,90,332,K,37);B(0,-100,330,524,10,280,BLACK,3)
 B(0,-106,330,512,5,268,'28496e' if mode else DARK)
 if mode==1:
  path([(x,-110,z) for x,z in [(-180,242),(-215,275),(-180,338),(-82,396),(-13,375),(129,434),(192,408),(140,358),(68,325),(36,267),(-70,281),(-180,242)]],6,WHITE)
  C(36,-116,267,12,5,YELLOW,'Y')
 elif mode==2:
  B(0,-111,419,457,3,13,YELLOW)
  for i,w in enumerate([93,122,136]):
   for j in range(5):B(i*150-150,-111,380-j*34,w,3,23,A if i==0 else YELLOW)
 elif mode==3:
  B(0,-110,390,511,4,142,'80bbec');B(0,-110,258,511,4,122,'769d48')
  flat([(-242,198),(1,320),(77,320),(222,198)],-114,3,G)
  for s in S:
   R((38+s*34,-117,319),(s*228-10,-117,199),5,WHITE)
   B(s*101,-114,349,144,3,21,WHITE,1)
  B(-27,-120,244,80,6,24,YELLOW,2)
  for s in S:B(-27+s*41,-119,240,18,6,30,BLACK)
def desk():
 flat([(-1110,-14),(-683,421),(683,421),(1110,-14),(778,-351),(412,-15),(-412,-15),(-778,-351)],735,78,F,True)
def handle(x=0,y=0,z=0):
 B(x,y,z,655,32,39,F,9)
 for s in S:B(x+s*309,y+21,z,37,52,39,F,6)
def drawer():
 B(0,0,15,722,490,24,RED,5)
 for s in S:
  B(s*347,0,60,28,487,110,RED,4)
  B(0,s*245,60,740,24,120,RED,7)
 handle(0,-296,66)
def peg():
 B(0,0,190,753,48,365,G,20)
 for x in range(-5,6):
  for z in range(4):B(x*64,-24,70+z*76,18,6,18,BLACK,1,0,45)
 for s in S:
  B(s*262,0,378,58,55,91,K,9);C(s*262,-29,399,14,9,BLACK,'Y')
def dolapwheel():
 C(0,0,64,64,46,K,'X');C(0,0,64,41,49,RUBBER,'X')
 for s in S:
  B(s*29,12,98,11,58,89,F,4,-23);C(s*35,0,64,15,13,SILVER,'X',6)
 C(0,27,136,37,24,G);B(0,27,156,103,104,21,F,8)
 for s in S:
  for t in S:C(s*32,27+t*32,167,7,4,G)
def cabinet():
 B(0,0,475,864,562,639,RED,40)
 B(0,-280,475,731,16,525,'8d201e',5)
 for i in range(5):
  z=290+i*99
  B(0,-294,z,705,31,95,RED,8);handle(0,-345,z+22)
 C(0,-285,761,14,15,SILVER,'Y')
 for s in S:
  for t in S:place(320*s,t*194,0,s*22,dolapwheel)
 place(0,225,790,0,peg)
 for i in range(4):
  x=-265+i*80;z=923+i*12
  T(x,161,1073,22,8,SILVER,'Y',8)
  B(x,161,(z+1073)/2,25,21,1073-z,SILVER,5)
  path([(x-24,161,z-17),(x-20,161,z+9),(x,161,z+20),(x+20,161,z+9),(x+24,161,z-17)],11,SILVER)
 for x in [126,199,272]:
  C(x,163,1023,25,88,ORANGE);C(x,163,939,7,92,SILVER)
 B(-167,-16,802,296,222,20,K,6);B(211,-16,812,190,170,40,F,8);B(211,-16,833,158,138,5,G)
def hose():
 path([(-62,0,530),(-128,0,530),(-177,0,504),(-209,0,451),(-222,0,382),(-224,0,340)],20,K)
 C(-108,0,530,28,35,F,'X');C(-224,0,347,29,24,F);C(-224,0,298,46,78,K,t=27);C(-224,0,259,34,4,BLACK)
def extinguisher():
 vessel(0,0,[(95,0),(117,25),(117,412),(91,447),(53,463),(53,515)],RED,16)
 for z in (61,370):C(0,0,z,125,43,K,n=16)
 for dx in (-30,30):
  pts=[]
  for j in range(11):
   z=80+j*27;a=(z-214)*.00296+dx*.0067
   for side in S:pts.append(u((119*sin(a+side*.155),-119*cos(a+side*.155),z)))
  o=mesh('Decal',pts,[(i,i+1,i+3,i+2) for i in range(0,20,2)],W)
  o.modifiers.new('Film','SOLIDIFY').thickness=.001
 hose()
 C(0,0,514,62,70,GREY);C(0,-70,512,50,62,G,'Y');C(0,-103,512,38,8,W,'Y')
 for i,c in enumerate([L,YELLOW,RED]):
  a=(1-i)*.68;C(26*sin(a),-107,512+26*cos(a),10,5,c,'Y')
 R((0,-112,511),(7,-112,544),4,BLACK);C(0,-113,511,7,5,K,'Y')
 for j in S:path([(-27,0,541),(38,0,580),(126,0,581+j*26),(189,0,575+j*56)],17,RED)
 C(14,0,565,13,71,F,'Y');T(64,-40,555,24,5,SILVER,'Y',10)


def build(name):
 direct={'Klavye':keyboard,'Kalemlik':pens,'Kupa':mug,'Monitor':monitor,'Masa-Tablasi':desk,'Koltuk-Ayagi':chairbase,'Kolcak':arm,'Sirtlik':back,'Oturma-Minderi':seat,'Koltuk-Tekerlegi':caster,'Alet-Panosu':peg,'Cekmece':drawer,'Cekmece-Kulpu':handle,'Takim-Dolabi':cabinet,'Dolap-Tekerlegi':dolapwheel,'Tup-Hortumu':hose,'Yangin-Tupu':extinguisher}
 if name in direct:return direct[name]()
 if name=='Fare':
  E(0,0,15,74,119,44,K,12);B(0,0,7,64,101,16,RUBBER,7)
  B(0,22,32,1,41,6,BLACK,0,-11);C(0,23,34,11,14,L,'X')
 elif name=='Masa-Mikrofonu':
  B(0,0,17,155,109,33,K,9)
  for i in range(4):B(-35,-31+12*i,34,48,6,4,BLACK,1)
  for i in [19,49]:B(i,-28,37,24,17,8,F,2)
  B(33,2,38,37,24,11,ORANGE,3);B(33,2,44,14,7,2,W)
  C(-37,31,40,16,24,K,t=12)
  path([(-37,31,45),(-37,31,74),(-32,31,94),(-18,31,109),(2,31,116),(38,31,116)],7)
  C(33,31,116,11,22,K,'X');E(62,31,116,51,36,36);C(49,31,116,17,7,V,'X')
 elif name=='Telsiz':
  B(0,0,64,84,44,128,K,11)
  for i in range(3):B(0,-28,57+i*21,54,18,16,G,5)
  B(-42,-6,81,12,22,42,ORANGE,4)
  for s in S:C(s*21,0,133,13,19,K)
  C(-21,0,171,9,72);C(21,0,139,12,8,G,n=8)
 elif name=='Mikrofonlu-Kulaklik':
  for s in S:
   T(s*53,0,48,34,15,K,'X',12)
   C(s*70,0,48,46,16,V,'X')
   E(s*77,0,48,45,84,89,V)
   C(s*85,0,82,13,24,GREY,'X',8)
  for c,r,n in [(V,11,7),(K,18,4)]:
   path([(86*sin(i*.21),0,85+81*cos(i*.21)) for i in range(-n,n+1)],r,c)
  path([(91,-14,25),(83,-49,14),(54,-83,12),(10,-96,12)],5)
  E(10,-96,12,43,25,25);C(20,-96,12,12,6,V,'X')
 elif name=='Muhendis-Koltugu':
  chairbase();seat();back(True)
  B(0,0,351,471,420,55,K,24)
  for s in S:place(261*s,0,362,0,arm)
 elif name=='Monitor-Kolu':
  stand()
  for x in [-560,0,560]:vesa(x)
  for s in S:
   path([(0,30,305),(s*396,30,260),(s*560,30,327)],34)
   E(s*396,30,260,95,87,90,G)
 elif name=='Kontrol-Masasi':
  desk()
  B(0,318,351,1364,87,698,G,13)
  for s in S:
   B(s*800,10,350,268,637,700,G,18,0,0,s*41)
   place(s*631,126,774,-s*32,monitor,1 if s<0 else 2)
  place(0,290,774,0,monitor,3);place(0,89,774,0,keyboard)
  place(-684,-117,774,180,mug);place(731,-108,774,0,pens)
 elif name=='Tup-Askisi':
  B(0,115,0,131,32,327,K,12)
  T(0,0,0,118,16,K,'Z',12).scale.z=2
  for s in S:C(0,91,114*s,22,23,SILVER,'Y',6)
 elif name=='Yag-Bidonu':
  B(0,0,107,249,142,213,'40404e',27);B(0,0,26,251,145,52,K,13)
  path([(9,0,193),(16,0,237),(33,0,253),(85,0,253),(103,0,230),(112,0,190)],16,'40404e')
  C(-57,0,216,48,18,K);C(-57,0,233,44,29,ORANGE,n=16)
  B(0,-73,107,116,9,96,W,4);B(0,-78,107,102,5,83,'40404e',2)
  flat([(-21,100),(0,137),(21,100),(14,84),(0,80),(-14,84)],-82,5,W)
 elif name=='Yag-Lekesi':
  flat([(-300,37),(-210,107),(-132,197),(41,223),(151,162),(287,131),(327,63),(292,4),(151,-26),(112,-113),(43,-159),(-129,-141),(-244,-119),(-319,-61)],3,6,K,True)
  for x,y in [(187,-148),(269,-78)]:C(x,y,3,45,6,K,n=8)
 elif name=='Vantilator':
  C(0,0,330,250,201,YELLOW,'Y',16)
  for s in S:
   C(0,104*s,330,233,10,K,'Y',16)
   for r in [84,150,223]:T(0,151*s,330,r,5,G,'Y',16)
   for i in range(4):
    a=pi*i/4
    R((-235*cos(a),150*s,330-235*sin(a)),(235*cos(a),150*s,330+235*sin(a)),5,G)
   path([(s*256,0,330),(s*303,115,54),(s*278,128,24),(s*278,-128,24),(s*303,-115,54),(s*256,0,330)],20,G)
   C(s*260,0,330,51,67,K,'X',8)
   R((-281,s*128,24),(281,s*128,24),18,G)
  for i in range(3):
   a=i*2*pi/3
   flat([(x*cos(a)-z*sin(a),330+x*sin(a)+z*cos(a)) for x,z in [(-18,28),(-40,155),(-13,208),(72,189),(85,154),(26,33)]],-126,16,YELLOW)
  C(0,-133,330,63,74,G,'Y')
  path([(-113,0,559),(-105,0,615),(-75,0,635),(75,0,635),(105,0,615),(113,0,559)],20)
 elif name=='Trafik-Konileri':
  for x,y in [(0,-214),(-218,194),(218,194)]:
   B(x,y,29,354,354,57,K,23)
   for i,c in enumerate([ORANGE,WHITE,ORANGE]):C(x,y,108+i*106,147-35*i,106,c,n=8,t=112-35*i)
 elif name=='Sandalye':
  for s in S:
   path([(191*s,-202,21),(150*s,-95,338),(150*s,-50,370),(150*s,98,370),(158*s,130,335),(191*s,200,21)],30,G)
   for t in S:B(191*s,201*t,29,66,71,58,K,8)
   B(179*s,216,633,71,68,227,RED,24,-11)
  B(0,-4,428,457,456,85,RED,29);B(0,191,532,423,71,215,RED,25,-11);B(0,236,728,421,71,84,RED,26,-11)
 elif name=='Katlanir-Masa':
  B(0,0,716,1550,724,79,F,33)
  for s in S:
   for t in S:
    path([(660*s,273*t,34),(624*s,262*t,258),(624*s,262*t,684)],28,G)
    B(s*660,273*t,40,78,76,80,K,9)
    R((624*s,262*t,265),(196*s,262*t,679),19,G)
    C(624*s,282*t,259,18,32,SILVER,'Y')
   R((624*s,-264,249),(624*s,264,249),22,G)
 elif name=='Cop-Kutusu':
  B(0,0,167,524,340,334,'645b72',32);B(0,0,354,574,370,70,'9b8eaa',24);B(0,0,393,518,334,97,'8a809c',38)
  for s in S:
   B(149*s,-182,343,86,62,113,K,9)
   B(88*s,-170,133,39,18,259,'534c63',6)
 elif name=='Paspas-ve-Kova':
  for s in S:
   for t in S:C(s*156,t*126,47,46,55,K,'X')
   B(s*169,0,198,25,324,240,YELLOW,7,-0,s*5)
   B(0,s*151,198,349,22,240,YELLOW,7,-s*5)
   B(0,s*164,320,405,36,53,YELLOW,7);B(s*191,0,320,32,351,53,YELLOW,7)
   path([(187*s,-106,297),(200*s,-151,214),(200*s,-247,182)],15,K)
  R((-200,-247,182),(200,-247,182),16,K)
  B(0,0,93,334,277,38,A,12);B(56,11,338,175,181,152,G,6);B(56,11,414,138,144,9,K)
  for i in range(4):B(56,-81,323+i*23,121,6,8,BLACK)
  for i in range(14):
   a=2*pi*i/14
   R((-393+125*cos(a),-111+102*sin(a),21),(-351+29*cos(a),-111+29*sin(a),148),29,W,16,6)
  path([(-351,-111,141),(-92,-111,945)],21,YELLOW)
  R((-351,-111,141),(-319,-111,238),43,G,31);R((-92,-111,945),(-132,-111,821),31,K)
 elif name=='Pit-Dur-Tabelasi':
  C(0,0,0,217,48,K,'Y');C(0,0,0,197,52,RED,'Y')
  for s in S:B(0,28*s,0,302,7,86,W)
  R((156,0,-79),(738,0,-366),34,G);R((568,0,-282),(738,0,-366),44,K)
 elif name=='Kronometre':
  C(0,0,0,42,23,K,'Y',16);B(0,-10,4,54,9,33,YELLOW,4)
  B(0,-14,4,50,5,29,K,2);B(0,-17,4,45,3,23,'919880',1)
  for i in [-1,0,1]:
   a=i*.78;R((36*sin(a),0,36*cos(a)),(48*sin(a),0,48*cos(a)),8)
   R((47*sin(a),0,47*cos(a)),(54*sin(a),0,54*cos(a)),11,G if i else YELLOW)
  T(0,0,-42,6,2,SILVER,'Y')
  path([(0,0,-46),(6,0,-51),(59,0,-51),(80,0,-46),(86,0,-36),(79,0,-30),(63,0,-28),(32,0,-47),(6,0,-49)],3)
 elif name=='Guvenlik-Kamerasi':
  B(0,211,67,108,31,153,G,15)
  for s in S:
   for t in S:C(34*s,192,67+t*48,9,17,SILVER,'Y',6)
  R((0,214,68),(0,0,68),27,G);C(0,0,99,42,115,GREY)
  B(0,0,211,160,320,142,F,33);B(0,-29,267,194,388,60,'dfd5cd',22)
  C(0,-177,205,63,41,G,'Y');C(0,-199,205,54,17,BLACK,'Y');E(0,-211,205,81,44,81,'41435b')
 elif name=='Mantar-Pano':
  B(0,0,0,801,46,551,G,16);B(0,-23,0,717,18,465,'bf7042',7)
  for s in S:
   for t in S:C(355*s,-25,234*t,22,22,SILVER,'Y',8)
  for i,(x,z,c) in enumerate([(-211,-44,W),(-68,87,'598ee1'),(64,-90,'ec7387'),(217,59,YELLOW)]):
   B(x,-37-i*8,z,174,7,196,c,2,0,(-1)**i*5)
   E(x,-50-i*8,z+86,39,39,39,[BLUE,RED,W,ORANGE][i])
 elif name=='Odul-Kupasi':
  C(0,0,14,121,28,K,n=8);C(0,0,54,99,66,G,n=8,t=91);B(0,-92,53,96,16,44,YELLOW,6)
  vessel(0,0,[(68,83),(68,99),(31,123),(31,151),(77,204),(98,305),(82,305),(64,216),(31,182)],A)
  for s in S:path([(s*87,0,272),(s*137,0,286),(s*150,0,261),(s*142,0,225),(s*48,0,178)],14,YELLOW)
 elif name in ['Kirmizi-Flama','Beyaz-Flama']:
  c,d=(RED,W) if name.startswith('K') else (W,RED)
  flat([(-161,412),(161,412),(161,123),(0,0),(-161,123)],0,17,c)
  for s in S:
   flat([(x*s,z) for x,z in [(98,410),(129,410),(129,99),(98,75)]],0,19,d)
   C(202*s,0,404,26,18,G,'Y',8)
  R((-200,0,404),(200,0,404),12,'9a6244')
  path([(-168,0,404),(0,0,541),(168,0,404)],8,'8b5237');E(0,0,541,51,40,51)
 else:raise ValueError(name)


