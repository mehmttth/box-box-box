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
 cam.zoom=Math.min(1,c.clientWidth/c.clientHeight)*(cur.id==='Pit'&&v&&v[1]===1 ? .65 : 1);orbit.target.set(0,0,0);cam.position.set(...(v||cur.dir)).normalize().multiplyScalar(size*4);orbit.update();draw()
}
let mix,play=false,t0,roof,car
function motion(){
 $('#motion').hidden=!mix
 if(mix){
 const v=+$('#move').value
 mix.setTime(v/30)
 $('#motion span').textContent=(v<12?'Bekle':v<28?'Uzan':v<39?'Kavra':v<55?'Bırak':v<71?'Aleti tut':v<83?'Tetik':'Sıfırla')+' · '+(v+1)
 }
 prepare();draw()
}
function stop(){play=false;$('#play').textContent='Oynat'}
function tick(){
 if(!play||!mix)return
 $('#move').value=Math.floor(((performance.now()-t0)*.03)%96)
 motion();requestAnimationFrame(tick)
}
$('#play').onclick=()=>{if(play){stop();return}play=true;t0=performance.now()-Number($('#move').value)*1000/30;$('#play').textContent='Durdur';tick()}
$('#move').oninput=()=>{stop();motion()}
$('#roof').onclick=()=>{roof.visible=!roof.visible;$('#roof').textContent=roof.visible?'Çatıyı kaldır':'Çatıyı göster';prepare();draw()}
$('#car').onclick=()=>{car.visible=!car.visible;$('#car').textContent=car.visible?'Aracı gizle':'Aracı göster';prepare();draw()}
async function select(m){
 stop()
 const ticket=++seq
 const g=await new GLTFLoader().parseAsync(Uint8Array.from(atob(m.bin),ch=>ch.charCodeAt(0)).buffer,'')
 if(ticket!==seq)return
 let obj=g.scene;mix=null
 let pit=m.id==='Pit'
 $('#play').hidden=m.id!=='FPS';$('#roof').hidden=$('#car').hidden=!pit
 if(pit){
 obj.traverse(o=>{if(o.userData.name==='V2_Group')car=o;if(o.userData.name==='Roof.001')roof=o})
 $('#roof').textContent='Çatıyı kaldır';$('#car').textContent='Aracı gizle'
 }
 const box=new T.Box3().setFromObject(obj,true),center=box.getCenter(new T.Vector3())
 if(pit)center.set(0,1.64,0)
 if(m.id==='FPS'){
 mix=new T.AnimationMixer(obj)
 for(const clip of g.animations)mix.clipAction(clip).setLoop(T.LoopOnce,1).play().clampWhenFinished=true
 }
 mesh=obj;cur=m;mesh.position.sub(center)
 floorY=box.min.y-center.y
 size=pit?Math.max(4.7,6.6*c.clientHeight/c.clientWidth):box.getSize(new T.Vector3()).length()*(mix ? .46 : .5)
 $('#move').max=95;$('#move').value=0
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
 el.innerHTML='<img alt="" loading="lazy" src="Previews/'+m.id+'.png"><span>'+m.title+'</span>';el.onclick=()=>select(m)
 $('nav').append(el)
 }
 if(!shown.length)$('nav').textContent='Eşleşen model yok.'
}
for(const group of new Set(models.map(m=>m.group)))$('select').add(new Option(group,group))
$('select').onchange=list;$('input').oninput=list
function step(n){if(!shown.length)return;const m=shown[(shown.indexOf(cur)+n+shown.length)%shown.length];select(m);document.querySelector('[data-id="'+m.id+'"]').scrollIntoView({block:'nearest'})}
$('#prev').onclick=()=>step(-1);$('#next').onclick=()=>step(1)
window.onkeydown=e=>{if(['INPUT','SELECT'].includes(e.target.tagName))return;if(e.key==='ArrowLeft')step(-1);if(e.key==='ArrowRight')step(1);if(e.key==='Home')angle()}
for(const b of document.querySelectorAll('[data-angle]'))b.onclick=()=>{if(cur.id==="Pit"&&b.textContent==="Üst"&&roof.visible)$("#roof").click();angle(JSON.parse(b.dataset.angle))}
list();select(models.find(m=>m.id===location.hash.slice(1))||models[0])

