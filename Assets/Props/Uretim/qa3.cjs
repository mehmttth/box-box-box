const {chromium}=require('playwright'),path=require('path'),fs=require('fs'),{pathToFileURL}=require('url')
;(async()=>{
const b=await chromium.launch({channel:'msedge',headless:true,args:['--disable-webgl']})
try{
const p=await b.newPage({viewport:{width:1280,height:840}})
p.on('pageerror',err=>console.error(err))
const root=process.argv[2],url=pathToFileURL(path.join(root,'Galeri-3B.html')).href
fs.mkdirSync(path.join(root,'Onizleme'),{recursive:true})
await p.goto(url)
const ids=await p.evaluate(()=>library.map(x=>x.id))
for(let [i,id] of ids.entries()){
 let data=await p.evaluate(async i=>await window.thumb(i),i)
 fs.writeFileSync(path.join(root,'Onizleme',id+'.png'),Buffer.from(data,'base64'))
}
console.log('rendered',ids.length)
await p.goto(url+'#V2');await p.reload()
await p.waitForTimeout(350);await p.screenshot({path:'gallery-v2.png'})
for(let id of ['V2','Rack','Wheel','Jack','Mekaniker','Kompresor','Yangin-Tupu','Kepenk','Tribun']){
 if(!ids.includes(id))continue
 await p.locator('[data-id="'+id+'"]').click();await p.waitForTimeout(110)
 const el=p.locator('canvas'),r=await el.boundingBox()
 const read=async()=>await el.evaluate(c=>c.toDataURL())
 let a=await read()
 await p.mouse.move(r.x+r.width*.53,r.y+r.height*.51);await p.mouse.down();await p.mouse.move(r.x+r.width*.8,r.y+r.height*.63,{steps:3});await p.mouse.up();await p.waitForTimeout(130)
 let d=await read();if(a===d)throw Error('Drag '+id)
 await p.mouse.wheel(0,-200);await p.waitForTimeout(140);if(await read()===d)throw Error('Zoom '+id)
 console.log('OK',id)
}
for(let i=0;i<ids.length;i+=40){
await p.setContent('<style>body{margin:0;display:grid;grid-template-columns:repeat(8,155px);font:12px Arial;background:#ebe5e1}img{display:block;width:155px}div{text-align:center}</style>'+ids.slice(i,i+40).map(s=>'<div><img src="Onizleme/'+s+'.png">'+s+'</div>').join(''))
await p.screenshot({path:'sheet'+i+'.png',clip:{x:0,y:0,width:1240,height:840}})
}
}finally{await b.close()}})()
