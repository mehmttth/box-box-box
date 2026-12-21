const es=require('esbuild'),fs=require('fs'),path=require('path'),{chromium}=require('playwright'),{pathToFileURL}=require('url')
const js=es.buildSync({entryPoints:['aview.js'],nodePaths:[process.env.NODE_PATH],bundle:true,write:false,minify:true,legalComments:'inline'}).outputFiles[0].text
const html=fs.readFileSync('aview.html','utf8')
process.chdir('AGY-Pit')
const lib=['Pit','FPS','Mekaniker','Pilot','Muhendis'].map((id,i)=>({id,title:['Garaj ve V2','FPS elleri','Mekaniker','Pilot','Mühendis'][i],group:'AGY  /  PİT ANTRENMANI',dir:i===0?[.37,.25,1]:i===1?[.05,1,.5]:[.45,.17,1],links:['fbx','glb','blend'].map(s=>id+'-AGY.'+s),bin:fs.readFileSync(id+'-AGY.glb').toString('base64')}))
fs.writeFileSync('AGY.html',html.replace('/*APP*/',()=>('window.library='+JSON.stringify(lib)+';'+js).replaceAll('</script','<\\/script')))
fs.mkdirSync('Previews',{recursive:true})
;(async()=>{const b=await chromium.launch({channel:'msedge',headless:true});try{
const p=await b.newPage({viewport:{width:1240,height:810}})
p.on('pageerror',e=>console.log(e.message))
await p.goto(pathToFileURL('AGY.html').href)
for(let i=0;i<lib.length;i++){
 const data=await p.evaluate(i=>thumb(i),i)
 fs.writeFileSync('Previews/'+lib[i].id+'.png',Buffer.from(data,'base64'))
}
await p.reload()
for(const id of ['Pit','Mekaniker','FPS']){
await p.locator('[data-id="'+id+'"]').click();await p.waitForFunction(id=>location.hash==='#'+id,id);await p.waitForTimeout(450)
if(id==='FPS'){await p.locator('#play').click();await p.waitForTimeout(600);console.log('FRAME',await p.locator('#move').inputValue());await p.locator('#play').click();await p.locator('#move').fill('72');await p.waitForTimeout(300)}
await p.screenshot({path:'../review'+id+'.png'})
if(id==='Pit'){await p.locator('#roof').click();await p.locator('#car').click()}
}
}finally{await b.close()}})()
