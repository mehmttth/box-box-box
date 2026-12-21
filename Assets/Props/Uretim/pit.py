from kit import *
G='ef9e23';S='99959c';B='343033';N='374f97';O='fc6815';F='565058'
def line(pts,r,c,tag='Bend'):
 for a,b in zip(pts,pts[1:]):rod(tag,a,b,r,c,8)
 for a in pts[1:-1]:ball(tag,a,(2*r,)*3,c,8)
def tube(t,p,ro,ri,w,c,n=12,ax='Y',bev=.0):
 v=[];f=[]
 for r,h in [(ro-bev,-w/2),(ro,-w/2+bev),(ro,w/2-bev),(ro-bev,w/2),(ri,w/2),(ri,-w/2)] if bev else [(ro,-w/2),(ro,w/2),(ri,w/2),(ri,-w/2)]:
  v.extend((r*cos(2*pi*i/n),r*sin(2*pi*i/n),h) for i in range(n))
 for i in range(len(v)):
  j=i+1 if i%n<n-1 else i-n+1
  f.append((i,j,(j+n)%len(v),(i+n)%len(v)))
 o=mesh(t,v,f,c);o.location=p;return axisrot(o,ax)
def gauge(x,y,z,r=.042):
 for dy,d,m,c in [(0,.72,1,B),(-.36,.1,.8,'ffe9cd'),(-.45,.1,.11,F)]:cyl('Gauge',(x,y+dy*r,z),m*r,d*r,c,'Y')
 for i in range(-3,4):
  a=i*.72
  box('Tick',(x+.68*r*sin(a),y-.43*r,z+.68*r*cos(a)),(.043*r,.04*r,.21*r),B,rot=(0,a,0))
 rod('Needle',(x-r*.33,y-.47*r,z-r*.33),(x+r*.54,y-.47*r,z+r*.54),r*.045,RED)
def gauges(x=0,y=0,z=.1,s=1):
 box('Brass',(x,y,z),(.154*s,.06*s,.094*s),G,.014*s)
 for i in [-1,1]:
  gauge(x+.044*s*i,y-.031*s,z+.01*s,.042*s)
  cyl('Coupling',(x+i*.093*s,y,z),.024*s,.05*s,G,'X',8)
  cyl('Nut',(x+i*.086*s,y,z),.03*s,.018*s,'cf7815','X',6)
 cyl('Stem',(x,y,z),.02*s,.195*s,G)
 cyl('Valve',(x,y,z+.096*s),.036*s,.052*s,B,n=12)
 for i in range(12):
  a=pi*i/6
  cyl('Rib',(x+.034*s*sin(a),y+.034*s*cos(a),z+.096*s),.004*s,.046*s,F,n=6)
def motor(x=0,y=0,z=.175):
 cyl('Motor',(x,y,z),.134,.42,B,'X',10)
 cyl('Housing',(x,y,z),.147,.165,S,'X',10)
 for i in [-1,1]:
  cyl('End',(x+i*.217,y,z),.114,.028,F,'X',10)
  for j in range(-1,2):
   box('Slot',(x+i*.169,y-.126,z+j*.039),(.062,.014,.019),BLACK,.003)
   box('Vent',(x+i*.231,y,z+j*.04),(.145,.008,.016),BLACK,.003,rot=(0,0,pi/2))
  box('Foot',(x+i*.124,y,z-.142),(.072,.19,.065),B,.01)
  for k in [-1,1]:cyl('Bolt',(x+i*.058,y-.086,z+k*.112),.011,.021,GREY,'Y',6)
 for i in range(-1,2):box('Fin',(x,y-.14,z+i*.035),(.107,.022,.014),'c6c2c4',.003)
def coil(x=0,y=0,z=0):
 pts=[(x-.164,y,z+.32)]
 for i in range(101):
  t=i*2*pi/20
  pts.append((x-.175*(1-i/100)+.086*cos(t),y+.086*sin(t),z+.296-.278*i/100))
 pts.append((x+.15,y-.092,z+.018))
 line(pts,.016,O)
 for p in (pts[0],pts[-1]):cyl('Connector',p,.024,.063,G,'X',8)
def build(name):
 if name=='Cift-Manometre':gauges()
 elif name=='Ciplak-Lastik':tube('Slick',(0,0,.36),.36,.23,.32,B,16,'X',.045)
 elif name=='Hava-Basma-Tabancasi':
  gauge(.024,0,.23,.059)
  rod('Feed',(-.17,0,.147),(.056,0,.16),.017,B)
  rod('Grip',(0,0,.167),(.051,0,.033),.034,F,8)
  rod('Inlet',(.05,0,.038),(.067,0,0),.02,G,8)
  cyl('Coupler',(-.145,0,.146),.023,.044,G,'X',8)
  line([(-.042,-.02,.16),(-.044,-.02,.1),(-.032,-.02,.069),(-.04,-.02,.045)],.008,S)
  cyl('Pivot',(-.042,-.025,.159),.013,.024,S,'Y')
 elif name=='Isitici-Battaniye':
  box('Binding',(0,0,.49),(1.41,.061,.98),RED,.03)
  for i in range(6):
   for j in range(3):
    x=(i-2.5)*.23;z=.49+(j-1)*.304
    box('Pad',(x,-.037,z),(.23,.042,.304),NAVY,.012)
    mesh('Quilt',[(x+a,-.055,z+b) for a,b in [(-.112,-.149),(.112,-.149),(.112,.149),(-.112,.149)]]+[(x,-.098,z)],[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(3,2,1,0)],'343351')
  for z in [.19,.79]:box('Patch',(.574,-.095,z),(.094,.023,.142),BLACK,.007)
 elif name=='Isitici-Kablosu':
  ring('Lead',(0,0,.14),.139,.012,B,'Y')
  for i in [-1,1]:
   line([(0,0,0),(.16*i,-.02,.04),(.2*i,-.02,.094),(.2*i,-.02,.15)],.012,B)
   cyl('Socket',(.2*i,-.02,.163),.022,.064,B)
  plug((.2,-.02,.224),B)
 elif name=='Isitici-Kemeri':
  box('Band',(0,0,.15),(.14,.04,.3),RED,.017)
  for i in [-1,1]:
   box('Buckle',(0,-.029,.15+.028*i),(.19,.017,.013),F,.005)
   box('Edge',(.09*i,0,.15),(.014,.074,.062),F,.005)
 elif name=='Isitici-Kontrol-Kutusu':
  box('Case',(0,0,.094),(.19,.065,.15),B,.014)
  for i in [-1,1]:
   for j in [-1,1]:cyl('Bolt',(.074*i,-.034,.094+.054*j),.009,.012,S,'Y',6)
  box('Screen',(0,-.034,.115),(.102,.009,.04),'ff960a',.003)
  box('Switch',(0,-.039,.068),(.049,.018,.028),S,.004)
  cyl('Gland',(0,0,.015),.024,.029,B)
 elif name=='Jant':
  tube('Rim',(0,0,.234),.234,.21,.26,S,16,'X',.006)
  tube('Center',(.094,0,.234),.101,.052,.076,F,8,'X',.006)
  for i in range(8):
   a=i*pi/4
   box('Spoke',(.098,.152*sin(a),.234+.152*cos(a)),(.046,.066,.147),S,.006,(-a,0,0))
 elif name=='Kompresor-Motoru':motor()
 elif name=='Kompresor':
  cyl('Tank',(0,0,.301),.209,.665,O,'X',12)
  for i in [-1,1]:
   rod('Cap',(.33*i,0,.301),(.424*i,0,.301),.208,O,12,.111)
   cyl('Roller',(-.218,i*.184,.109),.109,.084,B,'Y',12)
   cyl('Hub',(-.218,i*.229,.109),.064,.019,S,'Y',12)
   box('Foot',(.245,i*.105,.079),(.094,.094,.154),B,.01,(0,.31,0))
   line([(-.267,i*.126,.41),(-.425,i*.126,.727),(-.393,i*.126,.791),(-.333,i*.126,.807)],.024,O)
  cyl('Grip',(-.333,0,.807),.033,.29,B,'Y')
  motor(-.091,0,.656);gauges(.248,0,.539,.66);coil(.529,0,.216);line([(.322,0,.539),(.364,0,.536),(.44,0,.512)],.016,O)
 elif name=='Lastik-Arabasi':
  for i in [-1,1]:
   for j in [-1,1]:
    x=.564*i;y=.314*j
    cyl('Caster',(x,y,.097),.097,.071,B,'Y',10)
    cyl('Axle',(x,y,.097),.032,.108,S,'Y',8)
    box('Mount',(x,y,.193),(.089,.096,.106),F,.015)
   for z in [.254,.417]:box('Rail',(0,i*.341,z),(1.27,.055,.071),S,.008)
   box('Brace',(.594*i,0,.254),(.069,.714,.068),S,.007)
   for x in [-.596,.596]:box('Post',(x,i*.341,.34),(.054,.052,.167),S,.005)
   line([(.594,.341*i,.39),(.594,.341*i,.977),(.754,.341*i,1.174),(.754,.281*i,1.208)],.032,S)
  cyl('Handle',(.754,0,1.208),.034,.577,F,'Y')
 elif name=='Merkezi-Bijon':tube('Nut',(0,0,.048),.051,.027,.051,B,6,'X',.005)
 elif name=='Raf-Braketi':
  box('Plate',(0,0,.085),(.12,.017,.17),S,.004)
  box('Lip',(-.054,-.034,.085),(.016,.07,.17),S,.004)
  for z in [.04,.13]:tube('Boss',(.021,-.013,z),.022,.011,.014,F,8)
 elif name=='Raf-Raylari':
  for y in [-.24,.24]:
   box('Rail',(0,y,.04),(1.81,.076,.081),S,.01)
   for x in [-.856,.856]:cyl('Fastener',(x,y-.041,.04),.024,.016,F,'Y',6)
 elif name=='Raf-Yan-Cercevesi':
  for i in [-1,1]:
   box('Foot',(i*.335,0,.043),(.164,.161,.086),F,.007)
   box('Post',(i*.335,0,.767),(.089,.095,1.47),S,.007)
   rod('Shoulder',(i*.335,0,1.487),(i*.217,0,1.608),.064,S,8)
   for z in [.246,1.025]:cyl('Bolt',(i*.335,-.052,z),.031,.023,SILVER,'Y',6)
  for z in [.246,1.025,1.608]:box('Rail',(0,0,z),(.632 if z<1.6 else .48,.078,.098),S,.009)
 elif name=='Spiral-Hortum':coil()
 elif name=='Tekerlek-Gobegi':
  tube('Flange',(0,0,.138),.138,.038,.03,S,16,'X',.005)
  tube('Hub',(.051,0,.138),.068,.038,.093,F,12,'X',.008)
  for i in range(6):cyl('Lug',(.023,.103*sin(i*pi/3),.138+.103*cos(i*pi/3)),.014,.024,S,'X',6)
 else:tools(name)
def plug(p,c):
 x,y,z=p
 cyl('Plug',p,.044,.068,c,n=10)
 for i in [-1,1]:cyl('Pin',(x+.019*i,y,z+.053),.007,.041,S)
def tools(name):
 if name=='Jantli-Lastik':
  build('Ciplak-Lastik')
  before=set(bpy.context.scene.objects)
  build('Jant')
  for ob in set(bpy.context.scene.objects)-before:ob.location.z+=.126
  cyl('Lock',(.131,0,.36),.054,.058,B,'X',6)
 elif name=='Circir-Anahtari':
  box('Bar',(.116,0,.044),(.211,.029,.034),S,.007)
  cyl('Head',(0,0,.044),.044,.042,S,'Y',10)
  cyl('Drive',(0,-.024,.044),.023,.023,B,'Y',12)
  box('Tang',(0,.034,.044),(.027,.027,.027),F,.003)
  for i in range(5):cyl('Grip',(.145+.023*i,0,.044),.031,.022,B,'X',10)
  box('Selector',(.025,-.028,.056),(.023,.017,.012),B,.003,(0,-.75,0))
 elif name=='Endustriyel-Fis':
  tube('Plug',(0,0,.06),.061,.047,.066,N,12,'Y',.006)
  cyl('Shell',(0,.043,.06),.056,.048,N,'Y',12)
  cyl('Back',(0,.078,.06),.036,.034,B,'Y')
  line([(0,.083,.06),(0,.13,.06),(-.062,.178,.032),(-.135,.17,.013)],.014,B)
  for i in range(3):cyl('Pin',(.024*sin(i*2*pi/3),0,.06+.024*cos(i*2*pi/3)),.007,.054,G,'Y')
 elif name in ('Hortum-Makarasi','Kablo-Makarasi'):
  c=O if name.startswith('H') else N
  box('Mount',(0,.133,.277),(.211,.048,.539),F,.013)
  for i in [-1,1]:
   cyl('Bolt',(0,.099,.276+i*.238),.02,.025,S,'Y',6)
   cyl('Flange',(0,.079*i,.271),.219,.062,c,'Y',12)
  cyl('Drum',(0,0,.271),.185,.135,B,'Y')
  rod('Cover',(0,-.104,.271),(0,-.153,.271),.212,c,12,.123)
  cyl('Cap',(0,-.162,.271),.072,.025,B,'Y',10)
  line([(.166,0,.371),(.253,0,.361),(.31,0,.235),(.32,0,.112)],.017,c if c==O else B)
  cyl('Socket',(.32,0,.081),.03,.083,B)
  if c==N:plug((.32,0,.025),N)
  else:cyl('Plug',(.32,0,.029),.024,.043,S,n=6)
 elif name=='Kombine-Anahtar':
  tube('Box',(.122,0,.054),.052,.029,.024,S,8,'Y',.004)
  box('Bar',(0,0,.054),(.19,.025,.044),S,.005)
  box('Inset',(0,-.013,.054),(.118,.003,.022),F,.001)
  for i in [-1,1]:
   box('Jaw',(-.145,0,.054+i*.039),(.064,.024,.024),S,.004)
   box('Fork',(-.106,0,.054+i*.021),(.042,.024,.033),S,.004,(0,i*.87,0))
 elif name=='Kriko-Kaldirma-Kolu':
  box('Arm',(0,0,.138),(.471,.12,.104),O,.029,(0,.44,0))
  for i in [-1,1]:
   cyl('End',(.188*i,0,.138-.089*i),.056,.119,O,'Y',12)
   cyl('Axle',(.188*i,0,.138-.089*i),.031,.151,S,'Y',6)
 elif name=='Kriko-Kolu':
  tube('Joint',(0,0,.05),.05,.025,.063,O,10,'Y',.007)
  cyl('Handle',(.377,0,.05),.024,.676,B,'X',10)
  cyl('Grip',(.629,0,.05),.037,.215,RUBBER,'X',10)
  cyl('Collar',(.073,0,.05),.035,.068,O,'X',10)
 elif name=='Kriko-Tablasi':
  for z,r,d,c in [(.018,.055,.036,O),(.051,.11,.035,O),(.083,.109,.029,B)]:cyl('Saddle',(0,0,z),r,d,c,n=10)
 elif name=='Kriko-Tekerlek-Mili':
  cyl('Axle',(0,0,.054),.012,.22,S,'X')
  for i in [-1,1]:tube('Roller',(.089*i,0,.054),.054,.012,.046,B,12,'X',.009)
 elif name=='Lokma':
  tube('Socket',(0,0,.047),.049,.033,.048,S,8,'Z',.003)
  tube('Collar',(0,0,.012),.039,.024,.024,F,8,'Z',.002)
 elif name=='Pense':
  cyl('Pivot',(0,0,.051),.032,.031,S,'Y')
  cyl('Pin',(0,0,.051),.013,.036,F,'Y',8)
  for i in [-1,1]:
   line([(.019,0,.051+i*.012),(.069,0,.051+i*.031),(.124,0,.051+i*.034),(.148,0,.051+i*.026)],.016,N)
   rod('Guard',(.022,0,.051+i*.012),(.041,0,.051+i*.019),.019,O,8)
   box('Jaw',(-.046,0,.051+i*.013),(.066,.027,.021),S,.005,(0,i*.11,0))
   for j in range(5):cyl('Tooth',(-.033-.008*j,0,.051+i*.006),.004,.024,F,'Y',6)
 elif name in ['Takim-Cantasi','Yedek-Parca-Kasasi']:
  case=name.startswith('Tak');c=F if case else '283d79';w=.418 if case else .772;d=w*.68;h=w*(.265 if case else .56)
  box('Base',(0,0,h*.317),(w,d,h*.634),c,.05*w)
  box('Lid',(0,0,h*.83),(w,d,h*.34),c,.042*w)
  box('Seal',(0,0,h*.638),(w*.964,d*.97,h*.05),B,.004)
  for j in [-1,0,1]:box('Ridge',(0,j*d*.23,h),(w*.66,w*.063,.024*w),GREY if case else N,.007)
  for i in [-1,1]:
   box('Hinge',(w*.25*i,d*.49,h*.634),(w*.102,w*.058,h*.241),B,.009)
   box('Latch',((0 if case else w*.27*i),-d*.5,h*.627),(.095*w,.058*w,h*.376),S if case else G,.008) if i==1 or not case else None
   if not case:
    for j in [-1,1]:box('Rib',(w*.41*i,d*.439*j,h*.48),(w*.074,d*.14,h*.89),N,.012)
 elif name=='Tornavida':
  cyl('Stem',(-.047,0,.037),.009,.122,S,'X',8)
  rod('Tip',(-.126,0,.037),(-.106,0,.037),.004,S,6,.013)
  cyl('Ferrule',(.008,0,.037),.026,.024,B,'X',8)
  cyl('Grip',(.083,0,.037),.036,.127,O,'X',10)
  for i in range(6):cyl('Rib',(.08,.033*sin(i*pi/3),.037+.033*cos(i*pi/3)),.006,.097,G,'X',6)
 else:raise ValueError(name)

