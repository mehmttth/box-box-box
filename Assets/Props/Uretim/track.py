"""Garage fittings and coastal circuit modules. Metres, Z up."""
from kit import *

CEMENT='baab9d'; CREAM='efdbc2'; COBALT='284786'; ROAD='42424b'
STEEL='818492'; IRON='45454f'; GOLD='ffdb81'; TERRA='ee5624'
GRASS='909d2c'; PINE='657b17'; WATER='2486b0'; GLASS='24537d'
signs=(-1,1)

def B(x,y,z,w,d,h,c,b=0,a=0,label='Panel'):
    return box(label,(x,y,z),(w,d,h),c,b,(0,a,0))

def C(x,y,z,r,h,c,t=None,ax='Z',n=8):
    return cyl('Drum',(x,y,z),r,h,c,ax,n,t)

def R(p,q,r=.04,c=STEEL):
    return rod('Brace',p,q,r,c,8)

def tube(points,r,c,hole=0,n=8):
    # Sweep an octagonal profile along a line in the XZ plane.
    loops=[]
    for i,(x,y,z) in enumerate(points):
        u=Vector(points[max(0,i-1)])
        v=Vector(points[min(i+1,len(points)-1)])
        f=(v-u).normalized()
        loops.append([(x+f.z*r*cos(j*2*pi/n),y+r*sin(j*2*pi/n),z-f.x*r*cos(j*2*pi/n)) for j in range(n)])
    if hole:
        for (x,y,z),loop in reversed(list(zip(points,loops))):
            p=Vector((x,y,z))
            loops.append([p+(Vector(k)-p)*(hole/r) for k in loop])
    m=len(loops)*n
    faces=[] if hole else [tuple(range(n))[::-1],tuple(range(m-n,m))]
    for i in range(0,m if hole else m-n,n):
        for j in range(n):
            a=i+j;b=i+(j+1)%n
            faces.append((a,b,(b+n)%m,(a+n)%m))
    mesh('Profile',[v for lp in loops for v in lp],faces,c)

def screw(x,y,z,r=.008):
    C(x,y,z,r,r*.6,SILVER,ax='Y',n=12)
    for a in [0,pi/2]:
        B(x,y-r*.31,z,r*1.2,r*.1,r*.22,DARK,0,a)

def clip(x,y,z):
    B(x,y+.016,z+.013,.03,.008,.048,STEEL,.003)
    screw(x,y+.010,z+.027,.005)
    tube([(x-.014,y,z),(x+.014,y,z)],.015,STEEL,.01)

def utilities(name):
    if name=='Anahtar':
        B(0,0,.055,.086,.021,.11,IRON,.01)
        B(0,-.011,.055,.043,.009,.043,BLACK,.004)
        B(0,-.017,.055,.038,.014,.038,ORANGE,.005)
        for z in [.019,.091]: screw(0,-.012,z)
    elif name=='Baglanti-Kutusu':
        B(0,0,.09,.18,.072,.18,IRON,.013)
        B(0,-.037,.09,.169,.018,.169,'56545a',.007)
        for x in signs:
            for z in [.03,.15]: screw(.06*x,-.048,z,.011)
    elif name=='Armatur':
        B(0,0,.192,1.2,.20,.131,IRON,.04)
        B(0,-.008,.09,1.115,.183,.18,GOLD,.05)
        B(0,-.101,.09,1.037,.011,.073,'ffefbf',.005)
        for s in signs:
            B(.43*s,.075,.25,.135,.052,.219,IRON,.021)
            screw(.43*s,.043,.31,.024)
            B(.585*s,0,.13,.045,.18,.18,RUBBER,.016)
            C(.61*s,0,.14,.036,.04,STEEL,ax='X')
    elif name=='Priz':
        B(0,0,.043,.086,.03,.086,'e0bc8d',.012)
        C(0,-.016,.043,.023,.003,'c7a271',ax='Y',n=16)
        C(0,-.018,.043,.020,.002,'f6d6a8',ax='Y',n=16)
        for i in signs: C(.0095*i,-.019,.043,.0037,.002,BLACK,ax='Y')
    elif name=='Boru':
        tube([(0,0,0),(0,0,.25)],.025,STEEL,.018)
    elif name=='Dirsek':
        tube([(0,0,0),(0,0,.112),(.009,0,.143),(.034,0,.162),(.062,0,.165),(.14,0,.165)],.025,STEEL,.018)
    elif name=='Kablo-Klipsi': clip(0,0,0)
    elif name=='Fisli-Kablo':
        tube([(x,0,z) for x,z in [(-.126,0),(-.14,.031),(-.14,.14),(-.13,.175),(-.104,.192),(.025,.192),(.048,.18),(.062,.15),(.062,.078)]],.01,RUBBER)
        for x in [-.098,.013]: clip(x,0,.192)
        B(.062,0,.041,.083,.048,.026,RUBBER,.005)
        C(.062,0,.07,.036,.035,IRON,.018)
        for z in [.089,.101]: C(.062,0,z,.02,.009,RUBBER)
        for x in [.043,.081]: C(x,0,.016,.005,.032,SILVER)
    elif name in ('Duvar','Kolon'):
        post=name=='Kolon'
        w,d=(.5,.5) if post else (5,.25)
        a,b=(1.1,1.78) if post else (1.1,2.75)
        for low,top,col in [(0,a,COBALT),(a,b,CREAM),(b,3.25,RED)]:
            B(0,0,(low+top)/2,w,d,top-low,col,.018)
    elif name=='Kiris': B(0,0,.25,5,.5,.5,RED,.035)
    elif name=='Zemin':
        for x in signs:
            for y in signs: B(x*1.25,y*1.75,.075,2.5,3.5,.15,CEMENT,.013)
    elif name=='Kepenk':
        for i in range(12): B(0,0,(i+.5)*.27,4.99,.157,.27,'9997a5',.055)
    elif name=='Kepenk-Kasasi':
        for i in range(3): B(0,0,.145+i*.235,4.45,.42,.235,STEEL,.088)
        for x in signs:
            B(2.235*x,0,.385,.51,.55,.77,IRON,.087)
            for z in [.206,.565]: C(2.235*x,-.29,z,.087,.085,STEEL,ax='Y',n=6)
    else: return False
    return True

def build(name):
    if utilities(name) or barriers(name): return
    if name in ('S-Viraji','Viraj','Duz-Asfalt','Start-Cizgisi','Start-Isiklari'): road(name)
    elif name in ('Pit-Cikisi','Pit-Girisi'): merge(1 if name=='Pit-Girisi' else -1)
    elif name in ('Park-Alani','Pit-Kutusu'):
        pit=name=='Pit-Kutusu'
        B(0,0,.077,7,3.6,.154,ROAD,.03)
        if pit:
            for i in range(7): B(i-3,1.51,.176,1,.58,.067,CEMENT,.018)
        else: B(0,1.49,.158,7,.61,.012,RED)
        B(0,1.206,.16,7,.08,.018,WHITE)
        for s in signs:
            if pit:B(3.16*s,-.3,.16,.149,2.7,.016,YELLOW)
            B(2.18*s,-.29,.159,.183,2.1,.015,WHITE)
            for i in signs:B(1.87*s,-.29+i*.96,.159,.44,.18,.015,WHITE)
    elif name=='Agaclar':
        C(0,0,.094,4,.188,GRASS,n=8)
        for i in [-1,0,1]: tree(i*2.53,.77-abs(i),.188,5 if i else 6.9)
        for x in [-2,-1,.2,1.6,2.7]: rock(x,-1.88,.57,.81,PINE if x in [-1,.2,2.7] else CEMENT)
    elif name=='Bayraklar':
        B(0,0,.071,5.5,1.44,.142,GRASS,.035)
        B(0,0,.253,5.15,1,.222,CEMENT,.024)
        for i,col in enumerate([WHITE,YELLOW,RED,PINE]): flag(-2.3+i*1.29,0,.36,3.72 if i==0 else 2.33,col)
    elif name=='Projektor':
        B(0,0,.077,2,1.4,.154,GRASS,.03)
        C(0,0,.393,.706,.5,CEMENT,.577,n=4)
        C(0,0,2.31,.153,3.337,GREY)
        for h in [.657,.79,2.73,3.93]: C(0,0,h,.217,.147,IRON)
        B(.137,-.168,1.41,.31,.28,.52,STEEL,.04)
        R((-.79,0,3.77),(.79,0,3.77),.067)
        for i in signs:R((0,0,3.32),(.632*i,0,3.76),.071)
        for i in [-1,0,1]:
            for j in [0,1]:
                z=4.116+.555*j
                B(i*.607,0,z,.607,.472,.555,IRON,.055)
                B(i*.607,-.234,z,.391,.08,.373,GOLD,.027)
    elif name=='Reklam-Panosu': advert()
    elif name=='Tribun': grandstand()
    elif name=='Garaj-Binasi': garage()
    elif name=='Kontrol-Kulesi': tower()
    elif name=='Vinc': crane()
    elif name in ('Deniz-Feneri','Evler'): island(name=='Evler')
    else: raise KeyError(name)

def gantry():
    for s in signs:
        x=6.17*s
        B(x,0,1.016,1.52,1.51,1.31,CEMENT,.091)
        for i in signs:
            for j in signs:
                B(x+i*.39,j*.32,4.26,.206,.19,5.2,IRON,.027)
            for k in range(5):
                t=(-1)**k
                R((x-.39*t,.32*i,1.65+k),(x+.39*t,.32*i,2.65+k),.086,GREY)
        B(x-s*.49,-.266,2.37,.661,.793,.997,IRON,.051)
        for i in range(4):
            for j in range(3):
                B(s*(4.68+.407*i),-.47,5.89+j*.402,.407,.08,.402,WHITE if (i+j)%2 else BLACK)
        R((x,0,4.4),(s*4,0,6.9),.111,GREY)
    B(0,0,6.25,13.37,.874,1.47,IRON,.105)
    B(0,0,6.25,7.1,1.37,2.25,GREY,.26)
    B(0,-.711,6.25,6.66,.23,1.861,BLACK,.092)
    for i in range(-2,3):
        C(i*1.251,-.82,6.25,.567,.32,RUBBER,ax='Y')
        C(i*1.251,-1.005,6.25,.457,.177,'ff361e',ax='Y')

def flag(x,y,z,h,c):
    C(x,y,z+.082,.18,.164,GREY,.14)
    C(x,y,z+h/2,.066,h,STEEL)
    rock(x,y,z+h,.143,SILVER,1)
    nx,ny=(5,4) if c==WHITE else ((2,5) if c==ORANGE else (3,3))
    d=.253 if c in [ORANGE,WHITE] else .316
    def f(i,j,depth):
        return (x+i*d,y+.111*sin(i*1.33+j*.22)+depth,z+h-.118-j*d-.087*cos(i*1.51))
    for i in range(nx):
        for j in range(ny):
            col=(BLACK if c==WHITE else WHITE) if (i+j)%2 and c in [WHITE,ORANGE] else c
            mesh('Pennant',[f(k,l,m) for m in [.011,-.011] for k,l in [(i,j),(i,j+1),(i+1,j+1),(i+1,j)]],
                 [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],col)

def lamp(x,y,z):
    B(x,y,z,1.287,.725,.32,IRON,.085)
    B(x,y-.137,z-.164,1.023,.443,.11,GOLD,.045)

def advert():
    B(0,0,.087,9.6,2,.174,GRASS,.038)
    for s in signs:
        B(s*3,0,.434,1.4,1.24,.56,CEMENT,.074)
        B(s*3,0,1.334,.66,.67,1.6,IRON,.045)
        B(s*3,0,.754,.96,.93,.15,GREY,.035)
    B(0,0,4,9,.76,4.45,IRON,.203)
    B(0,-.386,4,8.35,.042,3.661,COBALT,.014)
    for x in [-2.93,0,2.93]:
        R((x,.17,6.15),(x,-.6,6.81),.156,IRON)
        lamp(x,-.873,6.81)
    def patch(v,c,offset=0):
        # Printed fascia.
        p=[(x,y,z) for y in [-.405,-.421-offset] for x,z in v]
        mesh('Graphic',p,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],c)
    patch([(-4.16,2.54),(1.01,5.12),(3.94,5.74),(-4.16,3.95)],CREAM)
    for j in range(3):
        for i in range(4):
            x=-1.09+i*.838+j*.594;z=2.19+j*.971
            patch([(x,z),(x+.838,z),(x+1.432,z+.971),(x+.594,z+.971)],ORANGE if (i+j)%2 else CREAM,.008)

def garage():
    B(0,0,.124,17,12,.248,ROAD,.044)
    for s in signs: B(8.681*s,0,.145,.39,12,.29,GRASS)
    for low,top,col in [(0,1.6,COBALT),(1.6,3.84,CREAM),(3.84,4.9,RED)]:
        h=top-low
        B(0,2.365,low+h/2,17,7.27,h,col)
        for i in [-1.5,-.5,.5,1.5]: B(i*5.37,-1.565,low+h/2,.872,.72,h,col,.02)
    for i in [-1.5,-.5,.5,1.5]:
        x=5.37*i
        C(x,-2.3,.833,.218,1.173,YELLOW)
        C(x,-2.3,1.06,.228,.211,IRON)
        C(x,-2.3,1.47,.219,.105,YELLOW,.127)
        B(x,-4.373,.256,.167,3.25,.018,WHITE)
    B(0,2,5.146,17.32,8.23,.61,STEEL,.067)
    for x in [-5.37,0,5.37]:
        for j in range(12): B(x,-1.46,.4+.291*j,4.5,.361,.291,STEEL,.035)
        B(x,-1.562,4.357,4.542,.717,1.054,RED,.021)
        lamp(x,-2.118,4.415)
        B(x,-2.483,4.355,1.039,.041,.132,GOLD,.018)
        B(x,2,5.79,1.71,1.69,.73,IRON,.04)
        B(x,2,6.174,1.931,1.851,.193,STEEL,.04)
        for j in range(3): B(x,1.135,5.6+j*.16,1.384,.059,.075,GREY)

def tower():
    B(0,0,.123,11,11,.246,GRASS,.053)
    B(0,0,.675,8,8,.916,COBALT)
    B(0,0,2.02,8,8,1.82,CREAM)
    B(0,0,3.004,9.77,9.77,.42,CEMENT,.042)
    B(2,-4.025,1.381,1.355,.146,2.29,IRON,.047)
    B(1.53,-4.147,1.34,.059,.102,.367,SILVER)
    for x in [-3,-1.875,-.75]: B(x,-4.011,1.975,.91,.133,.841,GLASS,.066)
    for s in signs:
        for i in range(11):
            R((4.76*s,i*.95-4.75,3.14),(4.76*s,i*.95-4.75,4.045),.058)
            R((i*.95-4.75,4.76*s,3.14),(i*.95-4.75,4.76*s,4.045),.058)
        for h in [3.62,4.045]:
            R((-4.8,4.76*s,h),(4.8,4.76*s,h),.071)
            R((4.76*s,-4.8,h),(4.76*s,4.8,h),.071)
        for i in range(7):
            t=i/3-1
            R((3.41*t,3.41*s,3.17),(4.4*t,4.4*s,5.91),.099,DARK)
            R((3.41*s,3.41*t,3.17),(4.4*s,4.4*t,5.91),.099,DARK)
    for r,t,z,h,col in [(4.8,6.23,4.555,2.729,GLASS),(6.73,6.32,6.17,.579,TERRA)]:
        C(0,0,z,r,h,col,t,n=4).rotation_euler.z=pi/4
    for i in range(3):
        C(-2+i*.55,.83,7,.129,1.15+i*.267,IRON)
        rock(-2+i*.55,.83,7.6+i*.13,.165,STEEL,1)
    C(2,0,6.74,.204,.63,IRON)
    rod('Dish',(2,0,6.94),(2.31,-.354,7.397),.288,SILVER,12,1.164)
    R((2,0,6.96),(2.81,-.916,8.14),.098)
    rock(2.81,-.916,8.14,.197,IRON,1)

def grandstand():
    B(0,0,.112,13.4,7,.224,GRASS,.033)
    for j in range(4):
        y=-1.83+1.187*j; z=1.085+j*.589
        B(0,y,z/2,9.8,1.187,z,CEMENT,.021)
        for k in range(2):
            B(-5.37,y-.297+k*.594,z/2-.139+.147*k,.94,.594,z-.278+.294*k,CEMENT,.019)
        for i in range(8):
            x=(i-3.5)*1.11
            c=[BLUE,ORANGE,COBALT,YELLOW,'25519e'][(j*3+i*i+i*2)%5]
            skin=['c57e4f','955135','e0a367'][(i+j*2)%3]
            B(x,y,z+.385,.885,.822,.644,COBALT,.086)
            B(x,y+.32,z+.868,.885,.196,.82,COBALT,.083)
            B(x,y,z+.926,.64,.477,.706,c,.112)
            B(x,y-.308,z+.598,.549,.532,.311,NAVY,.048)
            rock(x,y-.042,z+1.423,.311,skin,1.084)
            C(x,y-.056,z+1.603,.347,.214,[IRON,YELLOW,BLUE,ORANGE][(i+j)%4],.247)
            B(x,y-.343,z+1.522,.599,.272,.048,c,.017)
    for s in signs:
        flag(6.123*s-.24,-1,.224,4.912,ORANGE)
        R((4.79*s,-2.43,1.95),(4.79*s,2.177,4.23),.058)
        for y,h in [(-2.43,1.95),(2.177,4.23)]: R((4.79*s,y,h-1),(4.79*s,y,h),.064)
    for x in [-4.72,0,4.72]:
        B(x,2.488,3.143,.235,.268,5.911,IRON)
        B(x,-.09,5.984,.235,5.618,.245,IRON)
        R((x,2.488,4.72),(x,1.06,6),.113,IRON)
    B(0,0,6.255,10.82,6.071,.367,CEMENT,.056)
    for j in range(9): R((-4.76+1.19*j,-2.455,1),(-4.76+1.19*j,-2.455,1.912),.054)
    for h in [1.45,1.912]: R((-4.8,-2.455,h),(4.8,-2.455,h),.045)

def island(village):
    C(0,0,.277,9,.554,WATER,n=12)
    for i in range(11):
        t=i*2*pi/11
        x,y=5.81*sin(t),5.81*cos(t)
        if village and y<-2: continue
        rock(x,y,.646,2.17,'dae6e1',.25)
        rock(x,y,1.01,2.074,['92807b','73686a','ab9688'][i%3],.883+sin(i)*.23)
        rock(x*.796,y*.796,2.624,1.094,PINE)
    def villa(x,y,z,w,h,c):
        B(x,y,z+h/2,w,w,h,c,.056)
        for s in signs:
            B(x+.272*w*s,y,z+h+.103*w,.619*w,1.133*w,.079*w,TERRA,.029,.439*s)
            B(x+.223*w*s,y-w*.507,z+h*.659,.171*w,.113,.266*h,'295956',.028)
            B(x+w*.507,y+.217*w*s,z+h*.659,.107,.157*w,.265*h,'295956',.024)
        B(x,y-.5*w,z+h*.209,.223*w,.144,.417*h,IRON,.021)
        B(x+.25*w,y+.32*w,z+h+.173*w,.136*w,.14*w,.327*w,c)
        B(x+.25*w,y+.32*w,z+h+.355*w,.183*w,.177*w,.071*w,TERRA,.024)
        mesh('Gable',[(x+t*w,y+o*w,z+h+k*w) for o in [-.5,.5] for t,k in [(-.5,0),(.5,0),(0,.228)]],
             [(0,1,2),(5,4,3),(0,3,4,1),(1,4,5,2),(2,5,3,0)],c)
        for i in signs:
            B(x+.222*w*i,y-.564*w,z+h*.512,.225*w,.137*w,.067*w,'864f34',.03)
            for j in range(-1,2): rock(x+w*(.222*i+.061*j),y-.573*w,z+h*.56,.056*w,'e95375')
    if village:
        B(0,.28,1.587,12.73,9.146,2.073,CEMENT,.043)
        B(0,-5.11,.964,12.74,2.25,.874,CEMENT,.032)
        for i in range(5): B(-2.64,-5.947+i*.373,1.521+i*.241,1.773,.383,.265+i*.01,CEMENT)
        for x in [-5.22,.34,2.88,5.45]:
            C(x,-5.65,1.623,.145,.515,IRON)
            C(x,-5.65,1.867,.203,.13,IRON)
        villa(-3.79,-.984,2.624,4.031,4.45,CREAM)
        villa(3.73,-1.355,2.624,4.24,4.94,CREAM)
        villa(0,-1.567,2.624,2.864,2.607,'df8668')
        villa(-.34,2.811,2.624,3.67,6.63,CREAM)
        for s in signs: rock(3.462*s,3,5,2.31,PINE,1.374)
    else:
        C(0,0,2.014,6.58,3.278,'756967',4.316,n=10)
        C(0,0,3.732,4.345,.32,GRASS,n=10)
        villa(1.841,.257,3.89,3.25,2.54,CREAM)
        for lo,hi,col in [(0,3,CREAM),(3,4.5,RED),(4.5,6,CREAM)]:
            C(-1.261,0,3.89+(lo+hi)*.5,1.913-lo*.096,hi-lo,col,1.913-hi*.096,n=12)
        C(-1.261,0,10,1.909,.427,IRON,n=12)
        C(-1.261,0,11.09,1.18,1.951,GOLD,n=8)
        ring('Balcony',(-1.261,0,10.981),1.776,.068,IRON,n=12)
        for i in range(12):
            a=i*pi/6
            C(-1.261+1.776*cos(a),1.776*sin(a),10.561,.071,.902,IRON)
        for i in range(8):
            a=i*pi/4
            C(-1.261+1.169*cos(a),1.169*sin(a),11.109,.08,1.921,IRON)
        C(-1.261,0,12.48,1.638,1.118,TERRA,.315,n=8)
        rock(-1.261,0,13.288,.383,RED,1)

def crane():
    B(0,0,.128,9.49,5,.256,GRASS,.046)
    B(0,0,1.398,7.907,2.413,.668,IRON,.093)
    B(.171,0,1.816,7.571,2.594,.375,STEEL,.062)
    for s in signs:
        for x in [-2.656,1.512,2.988]:
            C(x,s*1.181,.962,.698,.532,RUBBER,ax='Y',n=12)
            C(x,s*1.472,.962,.379,.123,STEEL,ax='Y',n=12)
            C(x,s*1.554,.962,.2,.066,GREY,ax='Y')
        for x in [-3.531,3.506]:
            B(x,1.467*s,.984,.273,1.276,.247,IRON)
            C(x,2.038*s,.35,.381,.188,RUBBER)
            C(x,2.038*s,.886,.173,.889,WHITE)
            for j in range(3): C(x,2.038*s,.546+j*.31,.18,.159,TERRA)
        B(-2.852,s*1.202,2.827,1.716,.101,1.038,GLASS,.09)
        B(-2.886,.617*s,3.739,.421,.364,.215,TERRA,.054)
        B(-4.083,.83*s,1.872,.113,.517,.253,GOLD,.036)
        B(2.506,s*1.234,3.04,1.239,.071,1.324,GLASS,.083)
    B(-2.877,0,2.486,2.336,2.418,2.302,YELLOW,.219)
    B(-4.021,0,2.811,.101,2.044,1.121,GLASS,.04)
    B(-4.05,0,1.863,.053,1.045,.363,RUBBER,.023)
    C(1.498,0,2.194,1.177,.411,IRON)
    B(1.568,0,2.585,3.669,2.107,.555,YELLOW,.064)
    B(2.5,-.493,3.124,1.626,1.484,1.794,YELLOW,.134)
    B(.766,.421,4.52,7.717,.839,.821,YELLOW,.089,.449)
    R((-.19,.417,2.772),(-1.223,.417,5.572),.203,IRON)
    R((-.19,.417,2.772),(-.914,.417,4.718),.265,STEEL)
    C(-2.75,.421,6.225,.483,1,IRON,ax='Y')
    B(-3.331,.421,6.439,1.589,.676,.642,YELLOW,.066,.449)
    C(-4.011,.421,6.81,.391,.792,IRON,ax='Y')
    for x in [-4.23,-3.82]: R((x,.421,6.796),(x,.421,5.324),.051,DARK)
    B(-4.016,.421,5.143,.721,.556,.684,YELLOW,.106)
    B(-4.016,.421,5.143,.709,.569,.153,IRON,.023,-.473)
    tube([(-4.016,.421,4.881),(-4.016,.421,4.594),(-4.238,.421,4.441),(-4.253,.421,4.229),(-4.052,.421,4.103),(-3.832,.421,4.167),(-3.751,.421,4.422)],.084,STEEL)

def rock(x,y,z,r,c=CEMENT,ratio=.75):
    import bmesh
    o=mesh('Facet',[],[],c)
    bm=bmesh.new()
    bmesh.ops.create_icosphere(bm,subdivisions=1,radius=r)
    for p in bm.verts:
        p.co.z*=ratio
        p.co.x+=p.co.z*.11
    bm.to_mesh(o.data);bm.free()
    o.location=(x,y,z);o.rotation_euler.z=x*y

def tree(x,y,z,h):
    C(x,y,z+h*.24,h*.055,h*.48,'8a562e',h*.036)
    for i in range(4):
        C(x,y,z+h*(.42+i*.142),h*(.256-i*.047),h*.31,[PINE,'80951f','93aa26','a8bb2c'][i],h*.006,n=7)

def bloom(x,y,z,c):
    for i in range(5):
        a=2*pi*i/5
        C(x+.135*cos(a),y+.135*sin(a),z+.03,.097,.061,c,n=5)
    C(x,y,z+.057,.09,.079,ORANGE if c==YELLOW else YELLOW,n=6)

def road(name):
    # Left/right offsets from the path. Deck, paint, shoulders meet exactly at each endpoint.
    def P(q,t,z):
        x,y,a=q
        return (x+t*cos(a),y-t*sin(a),z)
    def band(q,u,l,r,z,h,c):
        v=[P(p,t,k) for k in [z,z+h] for p,t in [(q,l),(q,r),(u,r),(u,l)]]
        mesh('Sweep',v,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],c)
    curve=name in ('Viraj','S-Viraji')
    start=name in ('Start-Cizgisi','Start-Isiklari')
    if curve:
        pts=[(11*(1-cos(a)),11*sin(a),a) for a in [i*pi/24 for i in range(13)]]
        if name=='S-Viraji':
            pts.extend([(22-x,22-y,a) for x,y,a in reversed(pts[:-1])])
    else:
        d=4 if name=='Start-Isiklari' else 6
        pts=[(0,-d,0),(0,d,0)]
    for i,(q,u) in enumerate(zip(pts,pts[1:])):
        band(q,u,-7,7,0,.32,'795942')
        band(q,u,-5,5,.32,.08,ROAD)
        inner=1 if i<12 else -1
        for s in signs:
            band(q,u,min(5*s,7*s),max(5*s,7*s),.32,.07,GRASS)
            if (curve and s==inner):
                band(q,u,min(5*s,6*s),max(5*s,6*s),.39,.105,RED if i%2 else WHITE)
            elif name!='Start-Isiklari':
                band(q,u,min(5*s,5.2*s),max(5*s,5.2*s),.39,.011,WHITE)
            if curve and s!=inner:
                if i%3==1: bloom(*P(q,s*6,.39),WHITE if i%2 else YELLOW)
                if i%12==6: rock(*P(q,s*6.11,.49),.83)
    if not curve:
        for s in signs:
            if name=='Start-Isiklari':
                for k in range(8): B(s*5.32,k-3.5,.427,.64,1,.074,RED if k%2 else WHITE)
            else:
                for k in range(5): bloom(6*s,(k-2)*2.2,.39,WHITE if k%3==1 else YELLOW)
    if start:
        for i in range(16):
            for j in range(2):
                B(-5+(i+.5)*.625,(j-.5)*.625,.406,.625,.625,.012,WHITE if (i+j)%2 else RUBBER)
        if name=='Start-Isiklari': gantry()

def merge(s):
    # Long pit tile, mirrored for the exit.
    def pane(x1,x2,a,b,c,d,z,col):
        mesh('Lane',[(s*x,y,h) for h in (z-.035,z) for x,y in [(x1,a),(x2,b),(x2,d),(x1,c)]],
          [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)] if s==1 else [(0,1,2,3),(7,6,5,4),(4,5,1,0),(5,6,2,1),(6,7,3,2),(7,4,0,3)],col)
    B(0,0,.152,32,22,.304,'795942')
    B(0,0,.33,32,22,.06,GRASS)
    B(0,0,.38,32,10,.04,ROAD)
    B(0,5.1,.39,32,.2,.02,WHITE)
    B(-6*s,-5.1,.39,20,.2,.02,WHITE)
    B(13*s,-7.35,.405,6,4.5,.004,RED)
    B(13*s,-9.52,.401,6,.19,.016,WHITE)
    def lane(x):
        return -.1-9.5*(1-cos(pi*max(0,min(1,(x+3)/13))))/2
    for k in range(-3,16):
        a,b=lane(k),lane(k+1)
        pane(k,k+1,a,b,a+4.5,b+4.5,.403,ROAD)
        if k<10 and k%2: pane(k,k+1,a+1.95,b+1.95,a+2.19,b+2.19,.412,WHITE)
        if k>=4: pane(k,k+1,a,b,a+.2,b+.2,.411,WHITE)
        if k>=10: pane(k,k+1,-5.2,-5.2,-5,-5,.411,WHITE)
    B(0,9.45,.368,32,3.1,.017,WATER)
    for i in range(8): guard(-14+4*i,6,.36)
    for x in [-14,-11,-9,9,11,14]:
        tree(x,7.7,.36,2+cos(x)*.58)
    for x in [-6,-2,3,6]: rock(x,8,.56,1+sin(x)*.26)
    for x in [-14,-10,-6,-3,1]:
        if x<-9: tree(s*x,-8,.36,3)
        else: rock(s*x,-8.2,.45,abs(cos(x))+.36)
        bloom(s*(x+1),-9.5,.36,WHITE if x%2 else YELLOW)

def guard(x,y,z):
    for i in [-1.6,0,1.6]:
        B(x+i,y+.14,z+.51,.21,.19,1.02,STEEL,.025)
        B(x+i,y+.14,z+.044,.39,.37,.088,STEEL,.014)
        C(x+i,y-.09,z+.609,.082,.08,SILVER,ax='Y',n=6)
    B(x,y,z+.61,4,.108,.49,GREY)
    for k in [.431,.791]: B(x,y-.056,z+k,4,.19,.221,STEEL,.061)

def foot(x,y,z):
    B(x,y,z+.037,.355,.216,.074,GREY,.024)
    for i in signs: C(x+i*.104,y,z+.09,.041,.048,SILVER,n=6)

def rail(x,y,z,w):
    tube([(x+t,y,z+h) for t,h in [(-w/2,0),(-w/2,.194),(-w/2+.102,.288),(w/2-.102,.288),(w/2,.194),(w/2,0)]],.049,GREY)

def barrier(x,w):
    B(x,0,.467,w,.62,.805,CEMENT,.045)
    for i in signs: B(x+i*(w/2-.142),0,.054,.284,.60,.108,CEMENT,.012)
    B(x,0,.054,w-1.06,.60,.108,CEMENT,.012)

def barriers(name):
    if name=='Metal-Bariyer': guard(0,0,0)
    elif name=='Korkuluk': rail(0,0,0,3.21)
    elif name=='Korkuluk-Tabani': foot(0,0,0)
    elif name=='Beton-Bariyer': barrier(0,4)
    elif name=='Yaya-Gecisi':
        B(0,0,.06,1,.62,.12,STEEL,.01)
        for s in signs:
            B(.435*s,0,.123,.13,.62,.015,YELLOW)
            barrier(1.5*s,2)
            rail(1.5*s,0,.929,1.4)
            for i in signs: foot(1.5*s+.7*i,0,.87)
    elif name=='Lastik-Bariyeri':
        for i in range(6):
            for layer in [0,1]:
                x=(i-2.5)*.724; z=.215+layer*.416
                ring('Slick',(x,0,z),.255,.102,RUBBER,n=12).scale.z=2.15
                tube([(x,0,z-.135),(x,0,z+.135)],.361,RUBBER,.16,12)
        for x in [-1.448,0,1.448]:
            B(x,0,.824,.15,.81,.06,YELLOW,.01)
            B(x,0,.029,.38,.925,.058,STEEL,.012)
            for s in signs:
                B(x,s*.375,.425,.15,.06,.823,YELLOW,.009)
                for z in [.22,.632]: C(x,.414*s,z,.061,.04,SILVER,ax='Y',n=6)
    elif name=='Kerb':
        B(0,0,.056,4,.59,.112,CEMENT)
        for i in range(8): B((i-3.5)*.5,0,.153,.5,.59,.091,RED if i%2 else WHITE,.015)
    elif name=='Tel-Orgu':
        for x in [-2,0,2]:
            B(x,0,.054,.39,.347,.108,STEEL,.02)
            C(x,0,.87,.102,1.52,STEEL)
            for z in [.2,1.585]: C(x,0,z,.135,.143,GREY)
            C(x,0,1.683,.135,.056,SILVER,.083)
        for z in [.257,1.497]: R((-2,0,z),(2,0,z),.048)
        for s in signs:
            for k in range(-3,13):
                a=k*.31
                l=max(0,-a);h=min(1.24,4-a)
                R((s*(a+l-2),.013*s,.257+l),(s*(a+h-2),.013*s,.257+h),.018,GREY)
    else: return False
    return True
