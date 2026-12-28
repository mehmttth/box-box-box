# BOX BOX BOX!

Pilot son virajda, ön kanat kırık. Mühendis telsizden pit çağrısı yapıyor. Garajda birinin yeni kanadı bulması, diğerinin de elindeki iki lastiği düşürmeden yolu açması lazım.

**BOX BOX BOX!** üç kişilik bir ekibin Unity ile geliştirdiği birinci şahıs pit stop oyunu. Garaj antrenmanı, iki mekanikerlik Steam lobisi ve tek kişilik yarış prototipi var. Pilot, mühendis ve pit ekibinin **4–6 kişiyle** aynı yarışı oynaması hâlâ hedef. [Güncel durum ve test sırası](Dokumanlar/Devam.md)

![Pit garajının Blender önizlemesi](Assets/AGY-Pit/Pit.png)

*Garajın Blender önizlemesi. Oyun içindeki yerleşim geliştirme sırasında değişebilir.*

## Şu an ne oynanıyor?

**Oyna** ile açılan klasik antrenman iki araçtan oluşuyor.

1. **Lastik servisi.** Krikoları yerleştir, aracı kaldır ve bijon tabancasıyla tekerleri sök. Yeni lastikleri takıp sık, ardından aracı indir. En iyi süreye girmek için dört lastiği de değiştirmen gerekiyor.
2. **Hasar ve yakıt.** İkinci araç hasarlı ön kanatla geliyor. Kanadı değiştir ve yakıt ikmalini tamamla. İlk araçtan sonra aletleri nerede bıraktığın şimdi önem kazanıyor.

İlk denemede tek lastik taşı. En fazla iki lastik taşıyabilirsin. İkincisini alıp aynı dönüşü yapmayı dene. Taşıma hızından kazandığın süreyi dengeyi korurken geri verebilirsin.

### Diğer modlar

- **Garaj Antrenmanı** menüsünde hasarı, aşınmayı, yakıtı ve istasyonları ayarla. Tek araç, üç araç veya sonsuz servis seçebilirsin.
- **Multiplayer** menüsünde ev sahibi oda kurar. Steam arkadaşı katılıp **Hazırım** düğmesine basınca ev sahibi **Servisi Başlat** ile klasik antrenmanı açar. İki bilgisayar aynı Steam test paketini kullanmalı. F8 ile ayrılabilirsin.
- **Tek Kişilik Yarış** menüsünde hava ve takım rengi seç. W ile gaz ver, A/D ile yönel, S ile frenle. Tab mühendis verilerini gösterir. Yeşil şeride en fazla 100 km/sa ile gir, kutuda boşlukla dur. Gerekirse S ile geri gel. Garajda işi bitirip çıkışı açınca sürüşe dönersin.

## Projeyi çalıştırma

Git LFS ve Unity Hub üzerinden **Unity 6000.7.1f1** kurulu olmalı. Büyük modellerin ve dokuların gelmesi için repoyu Git LFS ile klonla.

```sh
git lfs install
git clone https://github.com/mehmttth/box-box-box.git
cd box-box-box
git lfs pull
```

1. Unity Hub'da **Add project from disk** ile [Unity/BoxBoxBox](Unity/BoxBoxBox) klasörünü seç.
2. Paketler ve modeller içe aktarıldıktan sonra [PitGarage.unity](Unity/BoxBoxBox/Assets/_Project/Scenes/PitGarage.unity) sahnesini aç.
3. **Play** düğmesine bas. Oyun görünümüne tıklayıp fare kontrolünü al.

## Kontroller

| Girdi | İşlev |
| --- | --- |
| WASD ve fare | Yürü ve etrafa bak |
| Sol Shift / Space / C veya Sol Ctrl | Koş / zıpla / çömel |
| E | Hedefle etkileşime gir, aleti veya parçayı al, elindeki tek lastiği boş yuvaya tak |
| Sol tık | Aleti kullan veya üstteki lastiği yere bırak |
| Q basılı tutup bırak | Tek lastiği, bijon tabancasını veya yakıt bidonunu fırlat |
| R | Antrenmanı baştan başlat |
| Esc | Duraklat veya devam et |

## Bir yarış nasıl geçecek?

**Hedefimiz 4–6 arkadaşın tek bir takımı yönettiği, 5–8 dakikalık yarışlar.** Takımın sonucu pilotun finiş sırası olacak. Hızlı bir pit stop pozisyon kazandırabilir. Gereksiz bir lastik değişimi ise rakiplerin öne geçmesine yetecek kadar zaman kaybettirebilir.

| Rol | Araç pistteyken | Araç pitteyken |
| --- | --- | --- |
| 1 pilot | Kokpitten botlara karşı yarışır. Motor sıcaklığını, lastikleri ve hasarı takip eder. | Pit yoluna kendisi girer ve fren yapar. Çizgiyi kaçırırsa ekiple konuşarak konumunu düzeltir. |
| 1 mühendis | Koltuğundan pist haritasını, araç verilerini ve hava durumunu izler. Etrafına bakabilir. Pilotla telsizden konuşur. | Öncelikli işleri ekibe bildirir, rakiplerin konumunu izler ve pilota çıkış için bilgi verir. |
| 2–4 mekaniker | Jantlı lastikleri seçip ısıtır, aletleri dağıtır, yedek parçaları hazırlar. Garajdan çıkıp yaklaşan araçları görebilir. | Krikoları, bijon tabancalarını, yakıtı ve kanat değişimini paylaşır. İşi biten, geciken arkadaşına yardım eder. |

### Örnek yarış

1. **Starttan önce** ekip rafları, ısıtıcıları ve aletleri yerleştirir. İki mekaniker varsa aynı tabancayı paylaşmak için ortada bırakabilirler. Dört mekaniker varsa iki tarafa ayrı istasyon kurabilirler.
2. **Pilot ilk turlarda** lastikleri beklenenden hızlı aşındırır. Mühendis telsizden bir tur sonra pite girmeyi önerir. Mekanikerler lastikleri hazırlamaya başlar.
3. **Son virajda** pilot bariyere sürtüp ön kanadı kırar. Ekipten biri lastikleri bırakıp yedek kanada koşar. Pilot erken durunca hazırlanan parçaları birkaç metre daha taşımak gerekir.
4. **Servis sırasında** ekip bir karar verir. Sağlam ve sıkılmış eski lastikle devam edilebilir. Eksik tekerlek, gevşek bijon veya eksik kanat varsa araç bekler. Krikolar çekilir ve çıkış yolu açılır.
5. **Yarış devam ederken** eski parçalar kaldırılır, aletler toparlanır ve bir sonraki servis için görevler değişir. Finişte takım sırasıyla birlikte pitte kaybedilen süreyi de görmek istiyoruz.

**Pilot değişimi isteğe bağlı.** Sürmek isteyen mekaniker pitten önce pilota haber verir. İkisi anlaşırsa araç durduğunda yer değiştirirler. Eski pilot mekaniker olur. Mühendis onayı veya zorunlu sıra yok.

### Oynanışta koruyacağımız kararlar

- Her rol birinci şahıs bakış açısında oynanacak. Sürüşü öğrenmek kolay olacak, iyi bir tur için viraj çizgisi ve frenleme önem taşıyacak. Pilotun ekranı sade kalacak.
- Tek lastik fırlatılabilecek ve havada yakalanabilecek. Birden fazlası taşınırken fırlatma kapanacak. Dengeyi öncelikle lastik sayısı belirleyecek. Hareket hızının etkisini ilk testte yaklaşık %20 olarak deneyeceğiz.
- Komik anları oyuncular yaratacak. Yağda kayan arkadaşını kaldırmak, elindeki lastiği yakalamak veya ısınan tabancayı başka bir işle uğraşırken soğutmak mümkün olacak. Oyuncu hatasının nedenini görebilmeli ve kısa sürede toparlanabilmeli.
- Pilot ile mühendis arasında telsiz planlanıyor. Garajdaki isteğe bağlı bas-konuş kodu iki bilgisayarda doğrulama bekliyor.
- Büyük kasklı, stilize düşük poligonlu karakterler ve kolay ayırt edilen aletler kullanacağız. Bir parçanın takılı mı, gevşek mi olduğunu hareketinden ve sesinden de anlayabilmeliyiz.

## Faz planı

**Sıradaki iş** iki bilgisayarda hazır olma, ortak servis ve yeniden katılmayı doğrulamak. Tek kişilik yarışta ayrıca manuel park, garaja geçiş, kokpite dönüş ve kayıt kontrolü gerekiyor. Yeni dilimlerin C# derlemeleri geçti. Oyun testleri bekliyor.

### Fazlar ve tamamlanma ölçütleri

| Faz | Kapsam | Oyunda nasıl doğrulayacağız? |
| --- | --- | --- |
| 1 · Karakter ve animasyonlar | Kısa kollar, eşyaya özel kavrama, çömelme ve kamera geçişleri | İki pit boyunca eller parçadan kopmaz. İşlem yarıda kesildiğinde karakter sıçramaz ve kamera yerine döner. |
| 2 · Pit mekanikleri | Kriko, bijon, lastik, kanat ve yakıt işlemleri, sesler ve tuş ipuçları | Parça değiştirmeden krikoyu indirip çıkabiliriz. Eksik tekerlek, gevşek bijon veya eksik kanat çıkışı engeller. |
| 3 · Eğlenceli fizik | Lastik dengesi, tabanca ısınması, yağda kayma, havada yakalama, yangın tüpü ve basınçlı hava | Her mekaniği ayrı deneriz. Oyuncu hatasını anlayıp antrenmanı sıfırlamadan toparlanabilir. Servis ve bekleme sürelerini karşılaştırırız. |
| 4 · Garaj ve servis döngüsü | Lastik ısıtma ve basınç kontrolü, ekipman yerleri, monitörler, pit uyarıları ve farklı hasarlar | Art arda gelen araçların servis ihtiyaçları anlaşılır. Aletler erişilebilir kalır ve sonuç ekranı yapılan işleri gösterir. |
| 5 · Çok oyunculu oyun | Lobi, ortak eşya fiziği, eşya paslaşma, itme ve düşen arkadaşını kaldırma | İki mekaniker aynı aleti almaya çalıştığında alet tek kişide kalır. Tekerlek, bijon, kriko ve yakıt durumu iki ekranda da eşleşir. Ardından 4 ve 6 kişiyle performansı ölçeriz. |
| 6 · Yarış ve roller | Kokpit sürüşü, botlar, araç hasarı, mühendis ekranı, telsiz, manuel pit girişi ve pilot değişimi | Dört kişi 5–8 dakikalık yarışı tamamlar. Pit çizgisini kaçırmak veya pilot değiştirmek yarışı kilitlemez. Her rolün boşta kaldığı süreyi ölçeriz. |
| 7 · İlerleme ve özelleştirme | Düzenlenebilir garaj, ekipman geliştirmeleri, takım renkleri, pistler ve hava koşulları | Aynı yarışı iki garaj düzeniyle oynarız. Yerleşimin servis süresini ve görev paylaşımını nasıl etkilediğini karşılaştırırız. |

**Görsel tarz için** Faz 3 sırasında aynı pit sahnesinde üç yaklaşımı deneyeceğiz. İlkinde canlı takım renkleri ve net gölgeler, ikincisinde ince konturlar ve kademeli gölgelendirme, üçüncüsünde güçlü pist ışıkları ve parlak kaporta kullanacağız. Seçim yaparken eldivenlerin, bijonun, hasarlı kanadın ve yakıt girişinin ne kadar kolay ayırt edildiğine bakacağız.

**İlk hedef Windows PC.** Tek kişilik puan ve renkler yerel kaydediliyor. Mağaza yayını ve garaj yatırımları sonraki aşamada.

### Fazlara göre görevler

İşaretli maddeler uygulandı. Her fazın sonunda oynanış testini ayrıca takip ediyoruz.

<details>
<summary><strong>Faz 1 — Karakter ve animasyonlar</strong></summary>

- [x] İki lastik taşırken alt lastiği iki elle kavra. Taşımayı iki lastikle sınırla.
- [x] Kolların anormal uzamasını ve bileklerin bozulmasını gider.
- [x] Nesneye uzanma, parmak kavrama ve destek eli pozlarını iyileştir.
- [x] Yerden eşya alırken hafif eğilme ekle.
- [x] Eşyayı bırakırken ellerin parçayı takip etmesini sağla.
- [x] Ön ve arka kanadı sökerken çekme, takarken iki elle itme hareketini düzenle.
- [x] Yakıt bidonunun tutuşunu ve depo girişine oturma hareketini düzelt.
- [x] Lastiği çekerken ve yuvasına iterken iki elin temasını koru.
- [x] Animasyon geçişlerini ve yarıda kesilen işlemlerden dönüşü yumuşat.
- [x] Kamera geçişlerini iyileştir. Bijondan kalkarken ve kriko pompalarken sarsıntıyı kontrol et.

**Kapanış testi**

- [ ] İki piti tamamla. Eller tutuş sırasında parçadan kopmuyor, karakter sıçramıyor ve kamera doğal konumuna dönüyor.
- [ ] Ekip Faz 1 oynanış testini tamamladı ve sonucu onayladı.

</details>

<details>
<summary><strong>Faz 2 — Pit mekanikleri ve oyun hissi</strong></summary>

- [x] Yakıt bidonunu Q ile fırlatmayı ekle ve dar alanlarda dene.
- [x] Bijon tabancasına çalışma titreşimi ve işlem sonunda kısa geri tepme ekle.
- [x] Sökme ile sıkmayı hareket ve sesle ayırt edilebilir hâle getir.
- [x] Krikonun ağırlığını ve hidrolik tepkisini iyileştir. Yönlendirme yardımını koru.
- [x] Araç yere otururken süspansiyon tepkisini düzenle.
- [x] Lastik yerine oturduğunda ses ve hareketle geri bildirim ver.
- [ ] Eşyaların duvar, dolap veya araç içine bırakılmasını engelle.
- [x] Eşya ağırlıklarını ve yere düşme tepkilerini ayarla.
- [ ] E, sol tık, sağ tık ve Q davranışlarını tüm eşyalarda karşılaştır. Tuş ipuçlarını gerçek davranışla eşleştir.
- [x] Kriko, lastik, kanat ve yakıt seslerini geliştir.
- [ ] Yeni etkileşim başlayınca eski HUD uyarılarını temizle. Göstergelerin okunabilirliğini kontrol et.

**Kapanış testi**

- [ ] Oyuncu işlemin tamamlandığını hareketten ve sesten anlayabiliyor.
- [x] İki kriko da indirildikten sonra geri çekilebiliyor. Parça değiştirmeden çıkış hâlâ mümkün.
- [ ] Gevşek bijon, eksik tekerlek veya eksik kanat çıkışı engelliyor.
- [x] İkinci pitte önce yakıt, sonra kanat sırasını ve tersini dene. Dolum kesilince ilerleme korunuyor.
- [ ] Dört lastiği elle değiştir ve iki piti baştan sona oyna. Otomatik testte doğrudan yerleştirilen parçaları ayrıca dene.
- [ ] Ekip Faz 2 oynanış testini tamamladı ve sonucu onayladı.

</details>

<details>
<summary><strong>Faz 3 — Eğlenceli fizik mekanikleri</strong></summary>

- [ ] Bijon tabancasının ısınmasını, uyarısını ve soğumasını dene.
- [ ] Tek lastikle ve iki lastikle dengeyi karşılaştır. İlk denemede hareket hızının katkısını yaklaşık %20 tut.
- [ ] Yağda kayma ve kısa sürede toparlanma ekle.
- [ ] Tek lastik fırlatma ve havada yakalamayı geliştir. Çoklu istifte fırlatmayı kapalı tut.
- [ ] Yangın tüpünü, köpüğü ve geri tepmeyi dene.
- [ ] Basınçlı havayla hafif nesneleri itme denemesi yap.
- [ ] Çarpışmalara kısa karakter tepkileri ekle.
- [ ] Erişilemeyen alana kaçan eşyaları geri getirecek bir çözüm ekle.
- [ ] **Kapanış** — Mekanikleri tek tek dene. Oyuncu hatanın nedenini anlıyor ve turu sıfırlamadan toparlanabiliyor.

</details>

<details>
<summary><strong>Faz 4 — Garaj ve oyun döngüsü</strong></summary>

- [x] Jantlı lastik ısıtma istasyonunu çalıştır.
- [ ] Lastik basıncı kontrolünü dene.
- [ ] Kullanılmış lastik ve hasarlı parçalar için alan ayır.
- [ ] Aletlere belirgin park yerleri oluştur.
- [ ] Garaj monitörlerini çalıştır.
- [ ] Pit giriş uyarı ışıklarını ekle.
- [x] Farklı hasar kombinasyonları hazırla.
- [x] Antrenmanda araç durumlarını önce elle seç, sonra karıştır. Servis listesini hasar, aşınma ve yakıttan üret.
- [ ] Teşhis, ortak kompresör ve ekipman arızalarını tek tek dene.
- [x] Sonsuz pit antrenmanı ekle.
- [x] Servis süresini ve tamamlanan işleri sonuç ekranında göster.
- [ ] **Kapanış** — Art arda farklı araçlara servis ver. Gerekli ekipmanlar erişilebilir kalıyor ve sıradaki iş anlaşılabiliyor.

</details>

<details>
<summary><strong>Faz 5 — Multiplayer altyapısı</strong></summary>

- [x] Lobi oluşturma ve katılmayı hazırla.
- [ ] İki mekanikerle bağlantıyı test et.
- [ ] Karakter hareketlerini ve animasyonlarını eşitle.
- [ ] Ortak eşya fiziğini eşitle.
- [ ] İki kişi aynı nesneyi almaya çalıştığında tek kişide kaldığını doğrula.
- [ ] Oyuncuların birbirini itmesini dene.
- [ ] Düşen arkadaşı kaldırma ekle.
- [ ] Kask lastiğini E ile çıkarma, köpüklü vizör ve hava ile itme denemelerini yap.
- [ ] İki kişiyle kanat taşıma ve sıkışan aleti kurtarmayı dene. Konuşma ve bekleme sürelerini karşılaştır.
- [ ] Yakınlık bazlı sesli sohbeti dene.
- [ ] Dört ve altı oyuncuyla performansı ölç.
- [ ] **Kapanış** — İki oyuncu aynı araca servis verebiliyor. Tekerlek, bijon, kriko ve yakıt durumu herkes için aynı.

</details>

<details>
<summary><strong>Faz 6 — Yarış ve roller</strong></summary>

[Olaylar ve servis sonuçları](Dokumanlar/ekstra-mekanikler.md)

- [x] Birinci şahıs kokpit sürüşünü hazırla.
- [ ] Arcade araç fiziğini ayarla.
- [x] Bot rakipler ekle.
- [ ] Ekipten bir pilotla temiz turu dene. Doğal aşınma, yakıt tüketimi ve motor sıcaklığını ölç.
- [ ] Fren, viraj, kerb, temas ve pist dışına çıkmayı bölgesel hasara bağla. Yarıştaki her pit aynı aracın güncel durumunu kullansın.
- [ ] Manuel pit girişi ve parkı dene. Pilot çizgiyi kaçırabilsin.
- [ ] Mühendis istasyonuna pist haritası, araç verileri ve oturarak serbest bakış ekle.
- [ ] Telsizle geliş zamanı, hasarlı parça, lastik seçimi ve yakıt miktarını ilet. Pilotun ekranını sade tut.
- [ ] Bot kazasından kopan parçayı dene. Mühendis uyarsın, pilot kaçabilsin. Patlak sonrası toparlanma ve bariyere temas farklı servisler doğursun.
- [ ] Kask darbesi, vizör temizleme ve kısa görüş kaybını dene. Pilotun kontrolünü koru.
- [ ] Bot spinleri, piste dönüş, yağ, yuvarlanan lastik, duman ve fren yangınını sırayla dene.
- [ ] Gönüllü pilot değişimini dene. Mekaniker ve pilot önceden anlaşır, araç durduğunda yer değiştirir.
- [ ] 5–8 dakikalık yarış döngüsünü kur.
- [ ] **Kapanış** — Dört oyuncu starttan finişe yarışı tamamlıyor. Pilot pistteyken ekibin boşta kaldığı süreyi ölç.

</details>

<details>
<summary><strong>Faz 7 — İlerleme ve özelleştirme</strong></summary>

- [ ] Yarış öncesi garaj yerleşimini düzenlenebilir hâle getir.
- [ ] Ekipman geliştirmelerini dene.
- [ ] Takım renkleri ve kıyafet seçeneklerini ekle.
- [ ] Farklı pistler hazırla.
- [ ] Güvenlik aracı, yağmur, su birikintileri ve rüzgârla son dakika pit kararlarını dene.
- [ ] Ekipman kazançlarını ısı, ağırlık, geri tepme ve yönlendirme zorluğuyla dengele.
- [ ] Ekonomi ve yatırım sistemini değerlendir.
- [ ] Steam entegrasyonunu planla ve test et.
- [ ] **Kapanış** — Farklı ekip düzenlerini aynı yarışta karşılaştır. Hangi kararların tekrar oynama isteğini artırdığını kaydet.

</details>

## Depo düzeni

| Klasör | İçerik |
| --- | --- |
| [Unity/BoxBoxBox](Unity/BoxBoxBox) | Unity projesi, sahne, prefab ve C# kodları |
| [Unity/Tools](Unity/Tools) | Blender dışa aktarma ve Windows test araçları |
| [Assets](Assets) | Blender kaynakları, model paketleri ve yerel 3B galeriler |
| [Dokumanlar](Dokumanlar) | [Oyun tasarımı](Dokumanlar/GDD.md) ve [mekanik deneyleri](Dokumanlar/ekstra-mekanikler.md) |
| [Gorseller](Gorseller) | Ekip ve garaj konseptleri |

Modelleri incelemek için klonladıktan sonra [158 modellik galeriyi](Assets/Props/Galeri-158.html) yerel tarayıcıda açabilirsin. Unity'deki bir dosyayı taşırken beraberindeki `.meta` dosyasını da koru. Editör önbelleği, test kayıtları ve Windows build'leri yerel kalır.

