const fs=require('fs'),path=require('path'),es=require('esbuild'),root=process.argv[2]
const lib=[]
const cats=['Takım ve araç','Lastik servisi','Pit aletleri','Araç parçaları','Mühendis','Garaj','Giyilebilir','Tesisat','Pist','Alternatifler','FPS elleri']
const dict=Object.fromEntries('Cift:Çift Ciplak:Çıplak Lastik:Lastik Isitici:Isıtıcı Kablosu:Kablosu Tabancasi:tabancası Kompresor:Kompresör Motoru:motoru Arabasi:arabası Rafi:rafı Raylari:rayları Cercevesi:çerçevesi Gobegi:göbeği Circir:Cırcır Anahtari:anahtarı Endustriyel:Endüstriyel Fis:Fiş Makarasi:makarası Kaldirma:kaldırma Tablasi:tablası Cantasi:çantası Parca:parça Kasasi:kasası Tasiyici:taşıyıcı Salincak:salıncak Disli:dişli Gobek:göbek Baglanti:bağlantı Aparati:aparatı Kapagi:kapağı Ayagi:ayağı Uc:uç Plakasi:plakası On:Ön Koltugu:koltuğu Sag:Sağ Suspansiyon:Süspansiyon Ust:Üst Kolcak:Kolçak Tekerlegi:tekerleği Masasi:masası Kulaklik:Kulaklık Monitor:Monitör Muhendis:Mühendis Sirtlik:Sırtlık Cekmece:Çekmece Cop:Çöp Guvenlik:Güvenlik Kamerasi:kamerası Kirmizi:Kırmızı Odul:Ödül Kupasi:kupası Tabelasi:tabelası Dolabi:dolabı Takim:Takım Tup:Tüp Askisi:askısı Vantilator:Vantilatör Yag:Yağ Yangin:Yangın Tupu:tüpü Sari:Sarı Armatur:Armatür Fisli:Fişli Kasasi:Kasası Kiris:Kiriş Agaclar:Ağaçlar Duz:Düz Binasi:binası Tabani:tabanı Alani:alanı Cikisi:çıkışı Girisi:girişi Projektor:Projektör Viraji:virajı Cizgisi:çizgisi Isiklari:ışıkları Orgu:örgü Tribun:Tribün Vinc:Vinç Gecisi:geçişi Jantli:Jantlı'.split(' ').map(t=>t.split(':')))
function add(id,cat,base,title,dir){
 const links=['fbx','glb','blend'].map((ext,i)=>base.replace('@',['Unity','Exchange','Source'][i])+'.'+ext)
 for(let s of links)fs.accessSync(path.join(root,s))
 let bin=fs.readFileSync(path.join(root,links[1]))
 if(bin.readUInt32LE(0)!==0x46546c67)throw Error(id)
 lib.push({id,title:title||id.split('-').map((v,i)=>{let w=dict[v]||v;return i?w.toLocaleLowerCase('tr'):w[0].toLocaleUpperCase('tr')+w.slice(1)}).join(' '),dir:dir||(['Jant','Jantli-Lastik','Tekerlek-Gobegi','Ciplak-Lastik','Merkezi-Bijon'].includes(id)?[1.4,.45,.75]:cat===8?[.66,1,1.1]:[.64,.43,1.45]),group:cats[cat],links,bin:bin.toString('base64')})
}
for(const d of fs.readdirSync(path.join(root,'Models')).sort()){
 for(const id of fs.readdirSync(path.join(root,'Models',d)).sort()){
 add(id,+d.slice(0,2),'Models/'+d+'/'+id+'/'+id,({'FPS-Cift':'FPS · İki el','FPS-Sag':'FPS · Sağ el','FPS-Sol':'FPS · Sol el','V2':'V2 · Yarış aracı'})[id],id.startsWith('FPS-')?[0,1,.65]:id==='V2'?[-1.15,.38,1.08]:null)
 }}
;[['WheelGun',2,'Bijon tabancası',[-1,.48,1.1]],['Wheel',9,'Jantlı lastik · 12 kollu',[1.2,.5,.82]],['Jack',2,'Kriko',[-1,.53,-.88]],['Rack',1,'Lastik rafı',[.8,.48,-1.5]],['Warmer',1,'Lastik ısıtıcı',[.82,.64,1.5]]].forEach(([id,cat,title,dir])=>add(id,cat,id+'/@/'+(id==='WheelGun'?'BBB_WheelGun':id),title,dir))
const top=['V2','FPS-Cift','FPS-Sag','FPS-Sol','Mekaniker','Pilot','Muhendis','WheelGun','Wheel','Jack','Rack','Warmer','Kompresor','Kontrol-Masasi','Garaj-Binasi']
lib.sort((a,b)=>(top.indexOf(a.id)+1||999)-(top.indexOf(b.id)+1||999))
const js=es.buildSync({entryPoints:['handview.js'],nodePaths:[process.env.NODE_PATH],bundle:true,write:false,minify:true,legalComments:'inline'}).outputFiles[0].text
const html=fs.readFileSync('new.html','utf8').replace('/*APP*/',()=>('window.library='+JSON.stringify(lib)+';'+js).replaceAll('</script','<\\/script'))
fs.writeFileSync(path.join(root,'Eller-Test.html'),html)
console.log(lib.length,html.length)
