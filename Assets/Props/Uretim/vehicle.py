from kit import *

import bmesh
from mathutils import Euler
B='2444C6'
W='FFF7E7'
A='ff8609'
K='28272F'
D='393840'
G='565560'
T='95939B'
H='1a1a22'
S=(-1,1)
C=box

def place(fn,loc,*args,rot=(0,0,0),prefix='',scale=1):
    coll=bpy.context.collection
    start=len(coll.objects)
    fn(*args)
    R=Euler(rot).to_matrix()
    for o in list(coll.objects)[start:]:
        o.location=R@(o.location*scale)+Vector(loc)
        o.scale*=scale
        o.rotation_euler=(R@o.rotation_euler.to_matrix()).to_euler()
        o.name=prefix+o.name

def link(a,b,r,c=D,n=8):
    return rod('Brace',a,b,r,c,n)
def chain(arr,r,c=D,n=8):
    for a,b in zip(arr,arr[1:]):link(a,b,r,c,n)
def tube(label,rows,col,loop=False,paint=None):
    N=len(rows[0]); F=[]; colors=[]
    for j in range(len(rows)-1+loop):
        for i in range(N):
            a=(i+1)%N
            m=N*j;k=N*((j+1)%len(rows))
            F.append((m+i,m+a,k+a,k+i))
            colors.append((paint(i,j) if paint else None) or col)
    if not loop:
        k=(len(rows)-1)*N
        F.extend((list(reversed(range(N))),list(range(k,k+N))))
    obj=mesh(label,[pt for row in rows for pt in row],F,col)
    ids={col:0}
    for face,color in zip(obj.data.polygons,colors):
        if color not in ids:
            if color not in bpy.data.materials:
                tmp=mesh('Swatch',[],[],color)
                bpy.data.objects.remove(tmp,do_unlink=True)
            ids[color]=len(ids)
            obj.data.materials.append(bpy.data.materials[color])
        face.material_index=ids[color]
    return obj

def loopangles(n):
    return [2*pi*(i-.5)/n for i in range(n)]
def shell(label,rows,col,n=8,paint=None,loop=False):
    return tube(label,[[(x+rx*sin(a),y-ry*cos(a),z) for a in loopangles(n)] for z,x,y,rx,ry in rows],col,loop,paint)

def plate(label,x,w,pts,color):
    return tube(label,[[(a,y,z) for y,z in pts] for a in (x-w/2,x+w/2)],color)
def wheelspin(label,profile,col,n=12,off=(0,0,0),fill=None):
    X,Y,Z=off
    return tube(label,[[(X+x,Y+r*sin(a),Z-r*cos(a)) for a in loopangles(n)] for x,r in profile],col,True,fill)
def bush(x,w,r,h,c=D,n=12,y=0,z=0):
    return wheelspin('Sleeve',[(x-w/2,h),(x-w/2,r),(x+w/2,r),(x+w/2,h)],c,n,(0,y,z))
def bolts(x,cnt,r,rad,y=0,z=0,col=SILVER):
    for i in range(cnt):
        a=2*pi*i/cnt
        cyl('Stud',(x,y+r*sin(a),z+r*cos(a)),rad,rad*.85,col,'X',6)
def helmet(col,stripe=W):
    rows=[(0,0,-.025,.087,.122),(.052,0,-.021,.118,.151),(.098,0,-.01,.131,.155),(.182,0,0,.135,.15),(.24,0,.003,.105,.111),(.274,0,0,.054,.058)]
    shell('Helmet',rows,col,12,lambda i,j:stripe if i in (0,6) and (j>2 or i==6) else None)
    C('Crown',(0,0,.274),(.029,.112,.002),stripe,.0006)
    cyl('Neck seal',(0,0,0),.086,.034,K)
    # Wide wraparound visor curves away from the projecting chin guard.
    def visor_row(h,r,offset):
        pts=[]
        for a in [-1.42,-1.08,-.57,-.22,.22,.57,1.08,1.42]:
            pts.append((r*sin(a),offset-1.22*r*cos(a),h+.042*abs(sin(a))**2 if h<.1 else h))
        return pts
    tube('Visor',[visor_row(.058,.132,-.018),visor_row(.18,.14,-.003)],'14151E',paint=lambda i,j:K if i==1 else None)
    for s in S:cyl('Visor pivot',(.134*s,-.027,.138),.025,.014,D,'X',8)
def headphones():
    pts=[(.163*sin(i*pi/8),0,.117+.18*cos(i*pi/8)) for i in range(-4,5)]
    chain(pts,.015,D)
    for s in S:
        for x,r,d,c in [(.139,.061,.026,K),(.165,.065,.031,D),(.186,.046,.014,G)]:
            cyl('Earcup',(s*x,0,.12),r,d,c,'X',10)
        bush(.124*s,.012,.058,.036,H,10,z=.12)
    chain([(.19,0,.113),(.184,-.084,.04),(.135,-.161,.024),(.07,-.196,.025)],.006,D)
    C('Microphone',(.058,-.196,.025),(.056,.032,.032),K,.012)
def glove(s=1,out=True):
    cyl('Gauntlet',(0,0,.047),.043,.104,D,n=8,r2=.044)
    cyl('Wrist',(0,0,.002),.048,.034,K,n=8)
    C('Palm',(0,0,-.055),(.065,.108,.123),D,.023)
    C('Palm pad',(-s*.03,0,-.05),(.016,.087,.064),G,.008)
    for i,l in enumerate((.083,.093,.084,.066)):
        y=(i-1.5)*.025
        p=(0,y,-.091);m=(-.007*s,y*1.14,-.09-l*.58)
        tip=((-0.012 if out else -.043)*s,y*(1.5 if out else 1.06),-.09-l)
        link(p,m,.014,D);link(m,tip,.013,D)
        ball('Finger',tip,(.024,.024,.028),D,8)
    chain([(0,-.024,-.021),(-s*.035,-.058,-.055),(-s*.048,-.074,-.098)],.019,D)
def boot():
    shell('Boot',[(.024,0,-.05,.09,.15),(.076,0,-.052,.087,.153),(.098,0,-.041,.083,.136),(.132,0,-.005,.072,.095),(.162,0,0,.065,.077),(.232,0,0,.071,.077)],D)
    shell('Sole',[(.009,0,-.052,.093,.157),(.043,0,-.052,.094,.156)],K)
    for i in range(6):
        y=-.176+i*.046
        for s in S:
            C('Grip',(s*.032,y,.009),(.052,.039,.018),D,.004,(0,0,s*.18))
def pad():
    for z in (-.046,.046):cyl('Knee band',(0,0,z),.102,.04,K,n=10)
    C('Knee pad',(0,-.074,0),(.165,.103,.219),D,.046)
    C('Knee guard',(0,-.122,0),(.125,.045,.156),G,.022)
def belt(c=K):
    shell('Belt',[(z,0,0,a,b) for z,a,b in [(-.033,.165,.116),(-.033,.183,.136),(.034,.183,.136),(.034,.165,.116)]],c,16,loop=True)
    C('Buckle',(0,-.134,0),(.124,.025,.077),G,.005)
    for s in S:C('Loop',(.127*s,-.094,0),(.026,.035,.071),D,.003,(0,0,s*.64))

def crew(name,full):
    tech=name=='Mekaniker'; pilot=name=='Pilot'
    col='1955BD' if tech else RED if pilot else '78348F'
    shell('Suit',[(.846,0,0,.134,.101),(.925,0,0,.193,.135),(1.039,0,0,.17,.132),(1.14,0,0,.161,.126),(1.272,0,-.007,.213,.149),(1.392,0,0,.224,.139),(1.454,0,0,.103,.093)],col)
    shell('Collar',[(1.434,0,0,.093,.092),(1.498,0,0,.091,.089),(1.498,0,0,.074,.073),(1.437,0,0,.074,.073)],col,10,lambda i,j:H if j==2 else None,True)
    if full:
        place(helmet,(0,0,1.503),col)
        if not tech and not pilot:place(headphones,(0,0,1.503))
    if full or not tech: place(belt,(0,0,1.061),W if pilot else K)
    for s in S:
        shell('Trouser',[(z,s*x,y,rx,ry) for z,x,y,rx,ry in [
            (.18,.209,0,.052,.052),(.24,.205,0,.062,.064),(.27,.203,0,.093,.086),
            (.364,.198,.005,.102,.102),(.519,.175,-.017,.084,.087),(.578,.166,-.021,.088,.091),
            (.71,.141,-.006,.101,.109),(.841,.109,0,.114,.128),(.94,.087,0,.11,.12)]],col)
        shell('Sleeve',[(z,s*x,y,r,r*1.1) for z,x,y,r in [
            (.917,.322,-.049,.052),(.984,.316,-.04,.062),(1.084,.29,-.025,.077),
            (1.145,.27,0,.065),(1.205,.257,.006,.077),(1.341,.218,0,.084),(1.39,.196,0,.04)]],col)
        C('Epaulette',(.18*s,-.006,1.382),(.068,.195,.057),W,.012,(0,s*.407,0))
        if full:
            place(boot,(s*.212,0,0),rot=(0,0,s*.115))
            place(glove,(s*.329,-.049,.887),s,False,rot=(0,-.108*s,0),scale=.89)
            cyl('Glove cuff',(s*.321,-.047,.913),.069,.046,K,n=8)
        if tech:
            place(pad,(.174*s,-.016,.543))
            if full:
                C('Cargo pouch',(.211*s,-.013,.779),(.052,.113,.137),D,.008)
                C('Chest pocket',(.102*s,-.128,1.301),(.091,.035,.108),D,.009,(0,0,s*.35))
        elif pilot:
            C('Harness',(.105*s,-.138,1.235),(.045,.028,.319),W,.005,(0,s*.13,0))
            C('Shoulder',(.129*s,-.096,1.396),(.045,.13,.03),W,.003,(.53,0,0))
            C('Lap belt',(.085*s,-.118,.932),(.043,.032,.252),W,.006,(0,s*.49,0))
            for z in (1.259,1.328,1.005):C('Clip',(.116*s,-.151,z),(.06,.029,.037),G,.004)
    if not pilot and not tech:
        C('Radio',(.138,-.121,1.066),(.097,.056,.176),D,.01)
        link((.16,-.121,1.133),(.16,-.105,1.31),.006)
        for i in range(5):C('Grille',(.138,-.152,1.019+i*.014),(.061,.009,.007),G)

def wish(lower=False):
    w=.225 if lower else .188
    for s in S:
        y=s*w
        bush(0,.074,.042,.018,D,10,y)
        for t in S:bush(t*.039,.007,.029,.017,T,10,y)
        link((0,y,0),(.387,0,0),.026,K,6)
    link((.082,-.177,0),(.082,.177,0),.023,K)
    cyl('Joint',(.387,0,0),.041,.051,D,n=10)
    cyl('Eye',(.387,0,-.019),.042,.015,T,n=10)
    cyl('Pin',(.387,0,.045),.018,.048,T,n=8,r2=.01)
    ball('Ball joint',(.387,0,.076),(.042,)*3,SILVER,8)

def upright():
    bush(.012,.08,.075,.043,T,8)
    bush(.061,.023,.055,.043,SILVER,10)
    for s in S:
        bush(0,.075,.029,.012,T,8,0,s*.129)
        for t in S:
            link((.004,.046*t,.031*s),(0,0,s*.129),.023,T)
            bush(.042,.029,.018,.009,G,8,.049*t,.049*s)
        link((0,-.116,0),(0,-.006,s*.126),.02,T)
    bush(0,.064,.029,.014,T,8,-.115)

def hub():
    bush(0,.136,.043,.031,G)
    bush(.01,.018,.084,.038,D)
    bolts(.023,8,.066,.013)
    for i in range(20):
        a=i*pi/10
        C('Spline',(0,.044*cos(a),.044*sin(a)),(.13,.007,.009),T,.001,(a,0,0))

def brake():
    bush(0,.026,.154,.046,K,24)
    for s in S:
        bush(s*.015,.007,.158,.05,G,24)
        bush(s*.023,.017,.094,.043,D)
        bush(s*.034,.011,.054,.043,G)
        bolts(s*.034,6,.077,.012)
        for i in range(12):
            a=i*pi/6
            C('Disc vent',(0,.15*cos(a),.15*sin(a)),(.026,.015,.013),G,0,(a,0,0)) if s>0 else None
            for k in (0,1):
                r=.119+k*.022
                cyl('Perforation',(s*.0186,r*cos(a+k*.15),r*sin(a+k*.15)),.004,.001,H,'X',7)
    plate('Caliper',0,.093,[(.09,.088),(.121,.107),(.157,.075),(.172,.037),(.172,-.037),(.157,-.075),(.121,-.107),(.09,-.088),(.116,-.043),(.12,0),(.116,.043)],A)
    for s in S:
        C('Caliper face',(s*.045,.144,0),(.012,.046,.128),ORANGE,.005)
        for t in S:cyl('Stud',(.047*s,.124,t*.08),.01,.011,SILVER,'X',6)

def suspension():
    x=.59
    wheelspin('Slick',[(-.16,.219),(-.16,.299),(-.107,.3727),(.107,.3727),(.16,.299),(.16,.219)],K,12,(x,0,0),lambda i,j:D if j==2 else None)
    bush(x,.309,.22,.186,G)
    for s in S:bush(x+s*.151,.025,.222,.188,SILVER)
    bush(x+.068,.159,.072,.035,T)
    for i in range(6):
        a=i*pi/3
        C('Spoke',(x+.116,.125*sin(a),.125*cos(a)),(.054,.042,.142),T,.006,(-a,0,0))
    cyl('Nut',(x+.152,0,0),.048,.047,D,'X',8)
    place(hub,(x+.015,0,0))
    place(brake,(x-.064,0,0))
    place(upright,(.39,0,0))
    place(wish,(0,0,.09))
    place(wish,(0,0,-.146),True)

def bracket():
    C('Plate',(0,0,.012),(.238,.083,.024),D,.008)
    for s in S:
        bush(.035*s,.025,.043,.02,K,10,0,.05)
        cyl('Socket',(.09*s,0,.024),.012,.002,H,n=6)
def nosecap():
    def profile(y,w,h):
        return [(i*w,y,z*h) for i,z in [(-1,.27),(-.93,.82),(-.69,1),(-.36,1),(-.1,1),(.1,1),(.36,1),(.69,1),(.93,.82),(1,.27),(.85,0),(.56,0),(.51,.34),(-.51,.34),(-.56,0),(-.85,0)]]
    tube('Nose cone',[profile(y,w,h) for y,w,h in [(-.254,.146,.091),(-.223,.15,.113),(-.024,.178,.193),(.164,.231,.24),(.219,.214,.215)]],B,paint=lambda i,j:W if i in (3,5) else None)
def endplate():
    plate('Endplate',0,.062,[(-.24,.023),(-.213,.176),(-.082,.259),(.154,.284),(.217,.253),(.217,.011),(.18,-.016),(-.21,-.016)],B)
def front():
    place(nosecap,(0,0,.016))
    place(bracket,(0,.183,.061))
    for s in S:
        place(endplate,(.887*s,0,0))
        for i in range(3):
            rows=[]
            for x,h in [(.105,0),(.467,.009),(.731,.023),(.897,.046)]:
                rows.append([(s*x,y+i*.102,.017+z+h+i*.051) for y,z in [(-.229,.016),(-.209,.032),(-.053,.054),(-.022,.048),(-.041,.022),(-.204,0)]])
            tube('Foil',rows,B)
        C('Skid',(s*.26,.064,0),(.13,.144,.047),D,.005)
        C('Fastener',(.093*s,-.126,.163),(.053,.083,.025),A,.006,(.42,0,0))
def rear():
    for s in S:
        C('Mount',(.296*s,0,0),(.17,.231,.066),D,.011)
        C('Pylon',(.346*s,.03,.203),(.081,.142,.442),D,.013,(-.17,s*.266,0))
        plate('Endplate',.603*s,.073,[(-.217,.279),(-.207,.504),(-.172,.535),(.154,.551),(.209,.509),(.209,.322),(.165,.267),(-.165,.243)],B)
    for y,z in [(-.058,.335),(.076,.444)]:
        C('Foil',(0,y,z),(1.19,.241,.067),B,.011,(.129,0,0))
        for s in S:C('Stripe',(.065*s,y,z),(.072,.244,.07),W,.004,(.129,0,0))

def foot():
    shell('Foot',[(0,0,0,.118,.133),(.024,0,0,.121,.139),(.117,0,0,.102,.11),(.117,0,0,.072,.074),(.022,0,0,.072,.074)],D,4,lambda i,j:H if j==3 else None,True)
def post():
    foot()
    C('Upright',(0,0,.933),(.131,.154,1.796),T,.024)
    for i in range(3):cyl('Bolt',(0,-.085,.323+i*.572),.049,.034,SILVER,'Y',6)
def fork():
    C('Clamp',(0,0,0),(.124,.078,.182),T,.011)
    for s in S:cyl('Pin',(.062,0,.052*s),.018,.019,SILVER,'X',6)
    C('Fork',(0,-.18,0),(.082,.411,.069),T,.008)
    C('Stop',(0,-.39,0),(.093,.056,.089),D,.008)
def rack():
    for s in S:place(post,(1.057*s,0,0))
    for i in range(3):
        z=.323+i*.572
        C('Beam',(0,0,z),(2.072,.099,.108),T,.009)
        for s in S:place(fork,(.579*s,-.064,z))
        place(front,(0,-.298,z+.072))

def steering():
    C('Wheel',(0,0,0),(.219,.043,.138),D,.014)
    C('Display',(0,-.023,0),(.151,.009,.103),H,.003)
    for s in S:
        chain([(s*x,0,z) for x,z in [(.083,.053),(.123,.08),(.152,.07),(.169,0),(.153,-.074),(.131,-.079),(.08,-.041)]],.023,D)
        for z,c in ((-.053,B),(.003,G),(.055,A)):
            cyl('Switch',(.093*s,-.026,z),.011,.013,c,'Y',6)
        C('Paddle',(.123*s,.016,0),(.059,.019,.037),K,.003,(0,s*.41,0))
        for k in S:C('Tyre status',(.04+.014*s,-.029,k*.021),(.009,.005,.015),A,.001)
    C('Telemetry',(.04,-.029,0),(.012,.005,.059),G,.002)
    for i,c in enumerate(('6DC938','ACD63B',A,RED)):
        C('RPM',(-.053+i*.017,-.029,.022),(.016,.004,.007),c)
        C('LED',(-.053+i*.017,-.029,-.014),(.012,.005,.019),c,.001)
    cyl('Column',(0,.052,0),.035,.091,K,'Y')
def mirror(s=1):
    C('Plate',(0,0,0),(.083,.068,.024),D,.005)
    link((0,0,0),(s*.078,0,.134),.026,D)
    for i in S:
        cyl('Bolt',(.028*i,-.019,.015),.008,.009,T,n=6)
    C('Mirror',(s*.105,0,.162),(.23,.104,.123),A,.022)
    C('Glass',(s*.105,.052,.162),(.188,.009,.089),SILVER,.004)
    C('Glint',(s*.083,.058,.162),(.034,.001,.094),W,0,(0,.65,0))

def halo():
    path=[(0,-.563,.83),(.237,-.492,.852),(.344,-.311,.866),(.351,.105,.832),(.297,.326,.761),(.174,.407,.751)]
    for s in S:
        pts=[(s*x,y,z) for x,y,z in path]
        chain(pts,.038,D,6)
        link(pts[-1],(s*.221,.415,.562),.046,D,6)
        for pt in pts[1:]:ball('Weld',pt,(.074,)*3,D,8)
    link((-.174,.407,.751),(.174,.407,.751),.038,D,6)
    rod('Halo strut',(0,-.642,.56),path[0],.041,D,6,.03)
    C('Pad',(0,-.642,.564),(.131,.097,.021),D,.004)
    for s in S:
        for t in S:cyl('Pin',(s*.052,-.642+t*.034,.578),.009,.011,T,n=6)
def seat():
    C('Seat',(0,-.082,.06),(.419,.439,.116),K,.04)
    C('Backrest',(0,.15,.257),(.421,.092,.538),K,.028,(-.269,0,0))
    for i in range(4):
        C('Padding',(0,.059+i*.031,.166+i*.106),(.309,.068,.101),D,.019,(-.269,0,0))
    for s in S:
        plate('Bucket',s*.196,.069,[(-.302,0),(-.298,.124),(-.24,.191),(-.076,.218),(-.016,.366),(.055,.406),(.136,.503),(.21,.49),(.23,.407),(.137,0)],D)
        C('Slider',(s*.211,-.055,.041),(.069,.34,.057),G,.011)
        for t in S:cyl('Bolt',(.246*s,-.054+t*.119,.041),.019,.009,T,'X',6)

def engine():
    C('Motor',(0,0,.139),(.377,.55,.244),G,.027)
    C('Sump',(0,0,.022),(.301,.502,.088),D,.03)
    C('Intake',(0,0,.376),(.263,.594,.142),D,.052)
    for s in S:
        C('Head',(s*.176,0,.268),(.143,.548,.157),T,.017,(0,s*.55,0))
        C('Seal',(s*.211,0,.326),(.138,.531,.061),K,.012,(0,s*.55,0))
        for i in range(4):
            y=-.19+.127*i
            link((s*.094,y,.366),(s*.182,y,.297),.038,K)
            C('Injector',(s*.22,y,.355),(.069,.071,.027),A,.004,(0,s*.55,0))
            chain([(s*.205,y,.244),(s*.292,y,.161),(s*.315,y+.081,.106),(s*.297,.336,.136)],.031,SILVER)
            for z in (.048,.142,.284):
                cyl('Screw',((.19 if z<.2 else .264)*s,y,z),.011,.032,SILVER,'X',6)
        cyl('Collector',(s*.297,.396,.136),.068,.149,T,'Y',10)
        cyl('Tailpipe',(s*.297,.542,.136),.082,.181,SILVER,'Y',10)
        cyl('Gas',(s*.297,.634,.136),.067,.006,H,'Y',10)
    for x,z,r in [(-.14,.119,.046),(.024,.124,.093),(.147,.272,.048),(-.119,.281,.062)]:
        cyl('Pulley',(x,-.289,z),r,.046,K,'Y')
        cyl('Fastener',(x,-.319,z),.022,.018,T,'Y',6)
    chain([(-.167,-.297,.315),(-.175,-.297,.099),(.042,-.297,.036),(.186,-.297,.256),(.134,-.297,.317),(-.167,-.297,.315)],.008,H)

def cockpit():
    place(seat,(0,.043,.186))
    C('Floor',(0,0,.146),(.684,1.248,.091),B,.04)
    for s in S:
        rows=[]
        for y,x,h in [(-.657,.189,.562),(-.497,.286,.551),(-.262,.364,.532),(.153,.376,.557),(.371,.32,.663),(.533,.249,.712)]:
            rows.append([(s*u,y,z) for u,z in [(x,.135),(x+.028,.429),(x,h-.021),(x-.038,h),(x-.094,h-.021),(x-.094,.158)]])
        tube('Monocoque',rows,B,paint=lambda i,j:D if i in (3,4) else None)
        place(mirror,(s*.332,-.282,.496),s)
    C('Bulkhead',(0,.461,.363),(.538,.153,.442),K,.052)
    place(steering,(0,-.43,.54),rot=(0,0,pi))
    C('Dash',(0,-.581,.411),(.436,.168,.298),B,.026)
def driver():
    C('Driver suit',(0,.017,.482),(.349,.214,.417),RED,.071,(-.32,0,0))
    cyl('Neck',(0,.091,.707),.091,.119,K)
    place(helmet,(0,.071,.743),RED,scale=1.055)
    for s in S:
        rod('Sleeve',(.157*s,.038,.617),(.201*s,-.181,.467),.08,RED,9,.063)
        link((.201*s,-.181,.47),(.154*s,-.365,.536),.055,RED)
        chain([(.193*s,.031,.676),(.244*s,-.186,.505),(.185*s,-.355,.574)],.016,W)
        C('Glove',(.159*s,-.404,.548),(.091,.121,.096),D,.028)
        for i in range(4):C('Knuckle',(.172*s,-.452,.521+i*.019),(.054,.045,.022),K,.007)
        C('Harness',(.101*s,-.089,.561),(.039,.035,.235),K,.008,(-.32,0,0))
        link((s*.086,-.016,.329),(s*.092,-.356,.385),.08,RED)
        link((s*.092,-.356,.385),(s*.091,-.568,.304),.061,RED)
    C('Latch',(0,-.053,.681),(.076,.042,.056),A,.007)

def racer():
    place(front,(0,-1.886,.075),prefix='FrontWing_')
    place(rear,(0,1.705,.47),prefix='RearWing_')
    place(engine,(0,1.264,.119),scale=.94,prefix='V8_')
    place(cockpit,(0,0,0),prefix='Cockpit_')
    place(halo,(0,0,0),prefix='Halo_')
    place(driver,(0,0,0),prefix='Driver_')
    C('Plank',(0,.038,.087),(1.406,1.876,.113),K,.043)
    for y in (-1.46,-1.01):
        for z in (.214,.45):
            if y< -1.1 and z>.3:
                for s in S:
                    link((s*.114,y,.313),(s*.239,y+.035,.449),.03,K)
            else:
                C('Mount beam',(0,y,z),(.515,.073,.064),K,.007)
    C('Diffuser',(0,1.31,.106),(1.12,.946,.119),K,.044,(-.033,0,0))
    for i in range(-2,3):C('Fin',(.214*i,1.617,.191),(.029,.417,.247),D,.007)
    C('Transaxle',(0,1.594,.326),(.48,.54,.27),D,.057)
    cyl('Outlet',(0,1.841,.351),.102,.164,T,'Y',10)
    cyl('Exhaust',(0,1.926,.351),.081,.011,H,'Y',10)
    for s in S:
        for y in (-1.235,1.286):
            place(suspension,(s*.245,y,.36),rot=(0,0,0 if s==1 else pi),prefix=('LF' if s<0 else 'RF').replace('F','R' if y>0 else 'F')+'_')
        C('Latch',(s*.71,.537,.145),(.039,.128,.114),A,.009)
        C('Aperture',(s*.731,.537,.15),(.009,.085,.051),D)
    rows=[]
    for y,w,h,b in [(-1.832,.155,.257,.149),(-1.535,.174,.361,.153),(-1.261,.194,.461,.173),(-.874,.238,.549,.129),(-.595,.264,.579,.092),(-.406,.288,.525,.117)]:
        rows.append([(x,y,z) for x,z in [(-w*.76,b),(-w,h*.78),(-w*.68,h),(-.081,h),(-.027,h),(.027,h),(.081,h),(w*.68,h),(w,h*.78),(w*.76,b)]])
    tube('Nose',rows,B,paint=lambda i,j: W if i in (3,5) else None)
    for s in S:
        rows=[]
        for y,x,h,w,t in [(-.92,.23,.523,.203,.505),(-.384,.546,.49,.293,.53),(-.069,.714,.493,.331,.548),(.203,.728,.517,.345,.588),(.35,.727,.54,.316,.652),(.446,.717,.537,.258,.706),(.499,.71,.533,.232,.74),(.598,.688,.532,.207,.742),(.684,.648,.524,.172,.728),(.961,.484,.454,.139,.658),(1.2,.368,.38,.113,.591),(1.635,.21,.351,.074,.487)]:
            yy=y+(.188 if .20<y<.90 else .05) if y<1 else y
            notch=.64 if y<.12 else (.78 if y<.3 else .97)
            rows.append([(s*u,v,z) for u,v,z in [(min(x*.5,.195),y,.126),(x*.96,y,.144),(notch*x,y,.187),(x*notch,y,h*.728),(x,y,h*.806),(x,yy,h),(x*.777,yy,h+.045),(w,y,t),(w*.58,y,t+.015),(min(.185,w*.7),y,.278)]])
        tube('Sidepod',rows,B,paint=lambda i,j: W if j in (4,6) else '122373' if i in (2,3) and j<4 else None)
    rows=[]
    for y,w,h in [(.339,.172,.684),(.439,.204,.739),(.47,.174,.918),(.652,.171,.9),(.996,.146,.693),(1.53,.091,.553),(1.652,.078,.485)]:
        rows.append([(u*w,y,z) for u,z in [(-1,.375),(-1,h-.052),(-.721,h),(-.432,h),(-.151,h),(.151,h),(.432,h),(.721,h),(1,h-.052),(1,.375)]])
    tube('Cowling',rows,B,paint=lambda i,j:W if i in (3,5) else None)
    C('Intake',(0,.456,.827),(.257,.089,.155),D,.028,(-.23,0,0))
    C('Ram air',(0,.41,.826),(.197,.023,.099),H,.011,(-.23,0,0))

parts={'V2':racer,'Aks-Tasiyici':upright,'Alt-Salincak':lambda:wish(True),'Ust-Salincak':wish,
       'Arka-Kanat':rear,'Direksiyon':steering,'Disli-Gobek':hub,'Fren-Diski-ve-Kaliper':brake,
       'Halo':halo,'Kanat-Baglanti-Aparati':bracket,'Kanat-Burun-Kapagi':nosecap,'Kanat-Raf-Ayagi':foot,
       'Kanat-Raf-Dikmesi':post,'Kanat-Raf-Kolu':fork,'Kanat-Rafi':rack,'Kanat-Uc-Plakasi':endplate,
       'Kokpit':cockpit,'Motor-ve-Egzoz':engine,'On-Kanat':front,'Pilot-Koltugu':seat,
       'Sag-Ayna':mirror,'Sol-Ayna':lambda:mirror(-1),'Suspansiyon-Grubu':suspension,
       'Beyaz-Kask':lambda:helmet(W,RED),'Mavi-Kask':lambda:helmet(B),'Sari-Kask':lambda:helmet(YELLOW,K),
       'Bot':boot,'Dizlik':lambda:[place(pad,(s*.114,0,0)) for s in S],'Eldiven':glove,
       'Kemer':belt,'Kulaklik':headphones}
def build(name):
    coll=bpy.context.collection
    start=len(coll.objects)
    if name in parts:parts[name]()
    else:
        who=name.split('-')[0]
        if who not in ('Mekaniker','Muhendis','Pilot'):raise KeyError(name)
        crew(who,who==name)
    for o in list(coll.objects)[start:]:
        bm=bmesh.new()
        bm.from_mesh(o.data)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(o.data)
        bm.free()
        o.data.update()
