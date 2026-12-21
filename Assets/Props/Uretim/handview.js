import * as T from 'three'
import {GLTFLoader} from 'three/addons/loaders/GLTFLoader.js'
import {OrbitControls} from 'three/addons/controls/OrbitControls.js'
const $=s=>document.querySelector(s), models=window.library,c=$('canvas'), ctx=c.getContext('2d',{alpha:false}),cam=new T.OrthographicCamera(-1,1,1,-1,.001,2000)
const orbit=new OrbitControls(cam,c);orbit.zoomToCursor=true;orbit.minZoom=.35;orbit.maxZoom=10;orbit.screenSpacePanning=true
let mesh,cur,seq=0,size,frame,pressed=false,tiles=[],buffer,zbuf
const shadow=document.createElement('canvas');shadow.width=shadow.height=384
const sc=shadow.getContext('2d')
let floorY
function prepare(){
 mesh.updateMatrixWorld(true);tiles=[]
 mesh.traverseVisible(o=>{
 if(!o.isMesh)return
 const p=o.geometry.attributes.position,ix=o.geometry.index?.array||Array.from({length:p.count},(_,i)=>i)
 const col=o.material.color.clone().convertLinearToSRGB().multiplyScalar(255)
 tiles.push([p.array,ix,col,new Float32Array(p.count*3),o.matrixWorld])
 })
 sc.clearRect(0,0,384,384);sc.fillStyle='#66535c'
 for(const [v,ix,col,p,m] of tiles){
 const e=m.elements,scale=150/size
 for(let i=0;i<v.length;i+=3){
 const x=v[i],y=v[i+1],z=v[i+2],dy=(e[1]*x+e[5]*y+e[9]*z+e[13]-floorY)
 p[i]=192+scale*(e[0]*x+e[4]*y+e[8]*z+e[12]+.22*dy)
 p[i+1]=192+scale*(e[2]*x+e[6]*y+e[10]*z+e[14]-.18*dy)
 }
 for(let j=0;j<ix.length;j+=3){
 const a=ix[j]*3,b=ix[j+1]*3,d=ix[j+2]*3
 sc.beginPath();sc.moveTo(p[a],p[a+1]);sc.lineTo(p[b],p[b+1]);sc.lineTo(p[d],p[d+1]);sc.fill()
 }
 }
}
const overlay=document.createElement('canvas'),oc=overlay.getContext('2d')
const mat=new T.Matrix4()
function render(w,h){
 if(!mesh||!w||!h)return
 cam.left=-size*w/h;cam.right=-cam.left;cam.top=size;cam.bottom=-size;cam.updateProjectionMatrix();cam.updateMatrixWorld()
 if(c.width!==w||c.height!==h||!buffer){c.width=w;c.height=h;buffer=ctx.createImageData(w,h);zbuf=new Float32Array(w*h)}
 const pix=new Uint32Array(buffer.data.buffer)
 pix.fill(0);zbuf.fill(-1e8)
 const k=h*cam.zoom/(2*size)
 for(const [v,ix,col,p,m] of tiles){
 const e=mat.multiplyMatrices(cam.matrixWorldInverse,m).elements
 for(let i=0;i<v.length;i+=3){
 const x=v[i],y=v[i+1],z=v[i+2]
 p[i]=(e[0]*x+e[4]*y+e[8]*z+e[12])*k+w*.5
 p[i+1]=h*.5-(e[1]*x+e[5]*y+e[9]*z+e[13])*k
 p[i+2]=(e[2]*x+e[6]*y+e[10]*z+e[14])*k
 }
 for(let j=0;j<ix.length;j+=3){
 const a=ix[j]*3,b=ix[j+1]*3,d=ix[j+2]*3
 const x=p[a],y=p[a+1],z=p[a+2],u=p[b]-x,vv=p[b+1]-y,l=p[b+2]-z,r=p[d]-x,s=p[d+1]-y,t=p[d+2]-z
 const den=u*s-vv*r
 if(Math.abs(den)<.00001)continue
 const xmin=Math.max(0,Math.ceil(Math.min(x,p[b],p[d]))),xmax=Math.min(w-1,Math.floor(Math.max(x,p[b],p[d]))),ymin=Math.max(0,Math.ceil(Math.min(y,p[b+1],p[d+1]))),ymax=Math.min(h-1,Math.floor(Math.max(y,p[b+1],p[d+1])))
 if(xmin>xmax||ymin>ymax)continue
 const nx=(vv*t-l*s)/den,ny=(l*r-u*t)/den,len=Math.hypot(nx,ny,1)
 const bright=.61+.47*Math.max(0,(-.47*nx-.74*ny+.49)/len)+.22*Math.max(0,(.88*nx-.35*ny-.21)/len)
 const glint=3+26*Math.pow(Math.max(0,(-.25*nx-.41*ny+.876)/len),24)
 const shade=0xff000000|(Math.min(255,col.b*bright+glint)<<16)|(Math.min(255,col.g*bright+glint)<<8)|Math.min(255,col.r*bright+glint)
 for(let py=ymin;py<=ymax;py++){
 let f=((xmin-x)*s-(py-y)*r)/den,g=((py-y)*u-(xmin-x)*vv)/den
 for(let px=xmin,at=py*w+xmin;px<=xmax;px++,at++,f+=s/den,g-=vv/den){
 if(f<-.00001||g<-.00001||f+g>1.00001)continue
 const depth=z+l*f+t*g
 if(depth>zbuf[at]){zbuf[at]=depth;pix[at]=shade}
 }
 }
 }
 }
 ctx.save();ctx.fillStyle='#e6dad5';ctx.fillRect(0,0,w,h)
 const e=cam.matrixWorldInverse.elements,s=k*size/150
 if(e[6]>.001){
 ctx.save();ctx.globalAlpha=.31*Math.min(1,e[6]*10);ctx.filter='blur('+Math.min(5,h/260)+'px)'
 ctx.transform(e[0]*s,-e[1]*s,e[8]*s,-e[9]*s,w*.5+(floorY*e[4]+e[12])*k,h*.5-(floorY*e[5]+e[13])*k)
 ctx.drawImage(shadow,-192,-192);ctx.restore()
 }
 overlay.width=w;overlay.height=h;oc.putImageData(buffer,0,0);ctx.drawImage(overlay,0,0);ctx.restore()
}
function draw(){
 cancelAnimationFrame(frame)
 frame=requestAnimationFrame(()=>{
 const k=Math.min(pressed?880:1880,Math.max(c.clientWidth,c.clientHeight)*(pressed?1:1.7))/Math.max(1,c.clientWidth,c.clientHeight)
 render(Math.round(c.clientWidth*k),Math.round(c.clientHeight*k))
 })
}
orbit.addEventListener('change',draw)
orbit.addEventListener('start',()=>pressed=true)
orbit.addEventListener('end',()=>{pressed=false;draw()})
new ResizeObserver(draw).observe(c)
function angle(v){
 cam.zoom=Math.min(1,c.clientWidth/c.clientHeight);orbit.target.set(0,0,0);cam.position.set(...(v||cur.dir)).normalize().multiplyScalar(size*4);orbit.update();draw()
}
function motion(){
 let n=+$('#move').value
 let what=''
 if(cur.id.startsWith('FPS-')){
 const k=n/100
 for(const side of ['R','L']){
 const sign=side==='R'?1:-1
 for(const name of ['Index','Middle','Ring','Little','Thumb']){
 const thumb=name==='Thumb'
 const base=mesh.getObjectByName(name+'Base_'+side)
 if(!base)continue
 const a=[-.13,0,.106,.247][['Index','Middle','Ring','Little'].indexOf(name)]
 if(!thumb)base.rotation.y=sign*a*(1-k)
 else base.rotation.y=sign*(.88-k*.77)
 for(let j=1;j<=3;j++){
 const part=mesh.getObjectByName(name+j+'_'+side)
 part.rotation.x=-k*(thumb?[.32,.47,.57]:[.92,1.29,.92])[j-1]
 if(thumb)part.rotation.y=-sign*k*.36
 }
 }
 }
 what='Kavrama · %'+n
 }else if(cur.id==='Rack'){
 for(let i=1;i<=10;i++)mesh.getObjectByName('Slot_'+('0'+i).slice(-2)).visible=i<=n
 what='Lastik sayısı · '+n
 }else if(cur.id==='Jack'){
 const a=n*.47*Math.PI/180
 mesh.getObjectByName('LiftArm').rotation.x=a;mesh.getObjectByName('Saddle').rotation.x=-a;what='Kaldırma · '+Math.round(n*.47)+'°'
 }else if(cur.id==='WheelGun'||cur.id==='Wheel'){
 const gun=cur.id==='WheelGun',o=mesh.getObjectByName(gun?'Socket':'Wheel')
 if(o)o.rotation[gun?'z':'x']=n*.02*Math.PI
 what=gun?'Lokmayı çevir':'Lastiği çevir'
 }
 $('#motion').hidden=!what;$('#motion span').textContent=what
 prepare();draw()
}
$('#move').oninput=motion
async function parse(m){
 let data=Uint8Array.from(atob(m.bin),ch=>ch.charCodeAt(0)).buffer
 return (await new GLTFLoader().parseAsync(data,'')).scene
}
async function select(m){
 const ticket=++seq
 let obj=await parse(m)
 const box=new T.Box3().setFromObject(obj,true),center=box.getCenter(new T.Vector3())
 if(m.id==='Rack'){
 const wheel=await parse(models.find(v=>v.id==='Wheel'))
 for(let i=1;i<=10;i++)obj.getObjectByName('Slot_'+('0'+i).slice(-2)).add(wheel.clone())
 }
 if(ticket!==seq)return
 mesh=obj;cur=m;mesh.position.sub(center)
 floorY=box.min.y-center.y
 size=box.getSize(new T.Vector3()).length()*(m.id==='V2'?.469:m.id==='FPS-Cift'?.44:.555)
 if(!size)throw Error(m.id)
 $('#move').max=m.id==='Rack'?10:100;$('#move').value=m.id==='Rack'?10:m.id==='Jack'?35:0
 motion();angle()
 $('h2').textContent=m.title;$('#group').textContent=m.group
 $('#info').textContent=box.getSize(new T.Vector3()).toArray().map(x=>Math.round(x*1000)).join(' × ')+' mm  ·  '+(tiles.reduce((a,x)=>a+x[1].length,0)/3).toLocaleString('tr-TR')+' üçgen'
 $('#links').innerHTML=m.links.map((url,i)=>'<a download href="'+url+'">'+['FBX','GLB','Blender'][i]+'</a>').join('')
 for(const el of document.querySelectorAll('nav button'))el.classList.toggle('active',el.dataset.id===m.id)
 $('#index').textContent=String(models.indexOf(m)+1).padStart(3,'0')+' / '+models.length
 location.hash=m.id
}
window.thumb=async i=>{await select(models[i]);cancelAnimationFrame(frame);render(480,480);return c.toDataURL().split(',')[1]}
const norm=t=>t.toLowerCase().replaceAll('ı','i').normalize('NFD').replace(/[\u0300-\u036f]/g,'')
let shown=[]
function list(){
 shown=models.filter(m=>(!$('select').value||m.group===$('select').value)&&norm(m.title+' '+m.id).includes(norm($('input').value)))
 $('nav').replaceChildren()
 for(const m of shown){
 let el=document.createElement('button');el.dataset.id=m.id;el.className=cur===m?'active':''
 el.innerHTML='<img alt="" loading="lazy" src="Onizleme/'+m.id+'.png"><span>'+m.title+'</span>';el.onclick=()=>select(m)
 $('nav').append(el)
 }
 if(!shown.length)$('nav').textContent='Eşleşen model yok.'
}
for(const group of new Set(models.map(m=>m.group)))$('select').add(new Option(group,group))
$('select').onchange=list;$('input').oninput=list
function step(n){if(!shown.length)return;const m=shown[(shown.indexOf(cur)+n+shown.length)%shown.length];select(m);document.querySelector('[data-id="'+m.id+'"]').scrollIntoView({block:'nearest'})}
$('#prev').onclick=()=>step(-1);$('#next').onclick=()=>step(1)
window.onkeydown=e=>{if(['INPUT','SELECT'].includes(e.target.tagName))return;if(e.key==='ArrowLeft')step(-1);if(e.key==='ArrowRight')step(1);if(e.key==='Home')angle()}
for(const b of document.querySelectorAll('[data-angle]'))b.onclick=()=>angle(JSON.parse(b.dataset.angle))
list();select(models.find(m=>m.id===location.hash.slice(1))||models[0])

