# BOX BOX BOX! · Devam notu

Unity 6000.7.1f1 projesi [Unity/BoxBoxBox](../Unity/BoxBoxBox) altında. Başlangıç sahnesi [PitGarage](../Unity/BoxBoxBox/Assets/_Project/Scenes/PitGarage.unity). Güncel çalışmalar yerel `hive/faz5-20261227` dalında, taban `2a08d87`. İlk kontrol için `git status -sb` ve `git log -12 --oneline` kullan.

**Akışlar.** Garajda antrenman, bir arkadaşla iki mekanikerlik servis, tek kişilik kokpit yarışı ve `-bbb-crew4` argümanıyla **deneysel** dört kişilik takım yarışı. Dört kişilik akış gerçek Steam'de hiç denenmedi.

<a id="faz-1"></a>
## Faz 1 · Eller ve kamera için kabul bekleniyor

Öncelik iki ardışık pitte el temasını ve kamera dönüşünü görmek. Bu turda görsel kontrol yapılmadı.

- `8909683` · Yeni bir E etkileşimi, önceki parça oturmadan el hedefini silebiliyordu. Kanat, bidon ve lastikte eller son yerleştirme pozuna kadar parçayı izler. Bu sırada erken E işleme alınmaz, ipuçları gizlenir ve üst lastiği rafa koyarken sol tık alttakini düşürmez. Takım arkadaşı parçayı alırsa takip kesilir. Durum paketinde temas boyunca parçanın türü korunur. Paket biçimi ve sahiplik aynı kaldı.
- `36a0dfb` · Misafirin yerel görüntüsünde eldivenler ön kola bağlı kalıyordu. Her eldeki 16 parça artık ağdan gelen tutuş konumunu ve açısını izler. Parmaklar tek tek hareket ettirilmiyor. Paket aralığı nedeniyle her ara poz misafire ulaşmayabilir.

### Manuel kabul · ilk uygun sessiz oyun testi

- [ ] **İlk pit** · Garajda art arda araç gelen bir seri seç. Ön ve arka krikoyu kullan. Pompalamayı ve bijon sıkmayı yarıda bırakıp yeniden başlat. Kamera takılmadan doğrulmalı. Yerden alet alırken eğilme, kol uzunluğu, bilek açısı ve destek elini izle. İki lastik taşı, üsttekini boş rafa koyarken sol tıkla. Alttaki elde kalmalı. Tek lastiği yuvaya iterken başka hedefte erken E dene. Yeni hedefe sıçramamalı. Oturduktan sonra tekrar E çalışmalı. Dört tekeri sabitle, krikoları indir, oturumu sıfırlamadan devam et.
- [ ] **İkinci pit** · Hasarlı kanadı söküp indir. Yenisini takarken erken E dene. İki el son itişe kadar kanatta kalmalı. Yakıt dolumunu yarıda bırak, tekrar doldur ve bidonu indir. Sağ kol bidonu ve bağlantıyı örtmemeli, sol avuç ve parmaklar tabandan kopmamalı. Servis sonunda eller, kamera ve komutlar normale dönmeli. Seride çıkmayan işleri ve diğer kanat yönünü ayrıca elle seçerek dene.
- [ ] **Misafir** · Bu düzeltmeleri içeren aynı tam paketi iki PC ve iki Steam hesabıyla dene. İki tarafta `-bbb-pit-state` kullan. Misafirde F10 ile JPEG ve yerel görünümü karşılaştır. Bileği çevirirken eldiven, alet ve kol birleşimini izle. Diğer oyuncu parçayı aldığında eski tutuş serbest kalmalı.
- [ ] **Mehmet onayı** · İki pitin sonucunu ve varsa sorunlu hareketin zamanını yerel `Dokumanlar/Faz-Plani.md` dosyasına kaydet.

<a id="faz-2"></a>
## Faz 2 · Pit mekanikleri ve oyun hissi

Kaynak denetimi tamamlandı. İki pit, misafir ekranı ve Mehmet’in oynanış onayı açık. Bu turda oyun, ses, mikrofon ve görüntüleme çalıştırılmadı.

- `ea8cfb4` · E sırasında krikonun açısı, yüksekliği, mesafesi, çıkış yönü ve hedefteki engeller tekrar kontrol edilir. Hizalama bitene kadar basılı tutulan sol tık pompa basıncını artırmaz. O aksta lastik eksikse veya yerine kayıyorsa indirme engellenir. İki lastik de oturmuşsa eski kriko alıştırmasındaki gibi bijonlar gevşekken aks indirilebilir. Gevşek bijonla araç çıkamaz. Tabancanın yaklaşması 0,36 sn sürdüğünden 0,35 sn çıkış sayacı iki oyuncunun da aktif bijon işini ve yarım dönüşün geri sarılmasını bekler.
- `5257222` · Yanlış açıdan veya mesafeden hedeflenen tekerde yönlendirme görünür. Tutuş eşikleri korunur. Kompresör kapalıyken engellenen işlem sol tık, tabancayı bırakma E olarak gösterilir. Yer açma uyarıları her mekanikerin kendi HUD’unda tutulur. Yeni işlem ve sıfırlama bu uyarıyı temizler. İki kişilik JPEG görüntüsü misafirin HUD’unu kullanır. Deneysel yerel kamera için yeni bir uyarı paketi eklenmedi.
- Kanat yuvaları, çıkış koridoru, eşyaların bırakılacağı yüzey ve boşluk kontrolleri, Q yükleme ve sağ tıkla iptal, kayıp eşya dönüşü ve seri sıfırlama kaynakta incelendi. Fiziksel teması, duvar geçişini, gerçek tuş zamanlamasını veya ağdaki görüntüyü sentetik kontroller doğrulamıyor.

### Eski yürüyüş botu · yeniden çalıştırılmadı

Yerel `BBB-Faz5-20261227/RF-QA-b2d47e1.md` ve `finalbot/autotest.log` kayıtlarında 90 geçen, 40 kalan, 2 atlanan adım var. Sağ ön bijonda ilk turda dış açı skoru 0,478 (alt sınır 0,72), bakış 0,540 (0,58), ikinci turda mesafe 1,0491 m (üst sınır 0,95 m). Eski lastik sökülmediği halde bot dolu göbeği başarılı montaj saydı. Sonraki çift lastik, tabanca alamama ve çıkış hataları bu akıştan etkileniyor. İkinci turda ön krikoyu alırken ve arka krikoyu indirirken E hedefi de boştu. El-sap mesafesi ve serbest sürükleme ayrıca kontrol edilmeli.

`AutoPlayTest` artık montajda boş göbeğe eldeki lastiğin oturmasını, Q için o lastiğin gerçekten fırlatılmış olmasını kontrol eder. Eski sayı güncellenmedi. Botun yön bulması veya 40 hatanın giderildiği doğrulanmadı.

### Manuel kabul · klasik iki pit ve tekrarı

- [ ] **İlk araç** · İki krikoyu da yandan, engelli ve doğru hizadan dene. Yeşilde E ile oturtup hemen sol tıkı basılı tut. Hizalanmadan kaldırmamalı. Bijonu yandan hedefle, ipucuyla düzelt. Sol tıkı yarıda bırak, sonra yeniden bas. İşlem sonunda basılı tutmak ters işlem başlatmamalı.
- [ ] Dört lastiği elle değiştir. Teker yokken ve takılırken aynı aksı indirmeyi dene. Bir bijon gevşekken çıkış kapanmalı. İki krikoyu indirip S ile geri çek. Krikoyu ve serbest lastiği çıkıştan sırayla kaldır, engel yazısı değişmeli. Ayrı klasik denemede eski lastiklerle kaldırıp indirerek çıkışı da kontrol et.
- [ ] **İkinci araç** · R kullanmadan devam et. İlk araçtaki garaj düzeni sürmeli. Hasarlı kanadı sök. Kanat eksikken çıkış engellenmeli. Yakıtı yarıda kes, bidonu indirip tekrar al ve aynı seviyeden devam et. Depo dolunca hortum ayrılmalı. İkinci koşuda kanat ve yakıt sırasını tersine çevir.
- [ ] **Eşya ve ekip** · Duvar, dolap ve araç dibinde tabanca ve bidonu E ile, kanat ve lastiği sol tıkla bırak. Güvenli yer yoksa eşya elde kalmalı. Tek lastikte Q’yu basılı tut, sağ tıkla iptal et, Q’yu bırak. Çift lastik fırlamamalı. İki mekaniker aynı anda farklı eşya bırakırken her biri kendi uyarısını görmeli. Sınır dışında kaybolan serbest eşya boş dönüş noktasına gelmeli.
- [ ] **Sıfırlama** · Klasik iki pit bittikten sonra R ile yeni seri dene. İki oyuncuda eller, eski uyarılar, ekipman, krikolar ve görevler temiz başlamalı. Planlı garaj serisinde yeni araçla raf ve görevlerin yenilendiğini ayrıca kontrol et. Görsel ve işitsel geri bildirimi ancak izin verilen oyuncu testinde değerlendir.

<a id="faz-3"></a>
## Faz 3 · Fizik ve ekip yardımı

**Ortak bijon tabancası** · `9603099`, `faf335e`

- Tabancayı tutan mekaniker `Q` tuşunu basılı tutup takım arkadaşına doğru bırakır. Diğer mekaniker iki eli boşken gelen tabancaya bakıp **E · Tabancayı yakala** ile alır. Elde tutulan tabanca zorla alınmaz. Normal yerden alma, tabanca ısısı ve mevcut ikinci tabanca seçeneği korunur.
- Ev sahibi her yakalamada ekip arkadaşını, boş elleri, görüş çizgisini, geliş yönünü ve mesafeyi yeniden kontrol eder. Üst sınır 3,75 m, yanal sapma en fazla 56 cm. Yakalama aralığı atıştan 35 ms sonra açılır ve en geç 1,6 sn sonra kapanır. Fırlatan kişi kendi atışını havada tutamaz. Hemen yere düşse bile ilk 0,30 sn geri alamaz. Çarpma veya kopuş havadaki pası iptal eder. Zemine oturunca normal alım geri gelir.
- Yerel kamera kullanan iki ve dört kişilik akışta ana ve yedek tabancanın nesne kimlikleri sabit kalır. Alım, atış, çarpma, kopuş ve kurtarma nesne sürümünü değiştirir. İki yayın arasında tekrar atılan tabancaya eski E uygulanmaz. Yerel görünüm yakalamayı veya hedef değişimini bildirir. Klasik görüntü aktarımı 18 baytlık girişini korur. Bu modda hedefi ev sahibi o anda belirler ve ayrıca istemci sürüm bilgisi taşımaz.
- 42 tabanca kontrolü, sabit koltuklu hazırlık için 4 ve pilot değişimi için 6 ek kontrol geçti. Bunlar üretim kurallarını ve paket yollarını sınar. Geometri testindeki engel bilgisi sentetiktir. Gerçek Q, E, engel ve kopuşu kullanan `CoopChecks.CatchGun` yalnızca derlendi.
- [ ] İki PC ile klasik ve yerel kamera modlarında, dört PC ile sabit koltuklu hazırlıkta ve devir sonrası serviste iki yönde pas dene. Hızlı ve yavaş atışta gecikmeyi, kamera ve el geçişini, boş ve dolu eli, duvarı, sekmeyi, geç E'yi, kopuşu ve parkı kontrol et. Tek tabanca iki kişiye geçmemeli. Lastik yakalama, düşeni kaldırma, soğutma, hortum, kanat ve kriko yardımı da çalışmalı.

Kaynak denetimi yapıldı. Gerçek oyun hissi, görsel ve işitsel geri bildirim, iki ve dört bilgisayarda Steam testi ve Mehmet onayı açık.

- `cb552c5` · Deneysel durum aktarımında takım arkadaşına yardım, itme, köpük ve hava aleti alma veya bırakma işlemleri boş hedef kimliğini paylaşıyordu. Mevcut oyuncu kaydında tutuş ilk üç bitte kalır, 3–6. bitler E işlemini taşır. Ev sahibi hedef ve işlem sürümünü tekrar karşılaştırır. Örneğin oyuncu kendi kalktıysa eski yardım komutu onu itemez. Yerel kamera ilgili E etiketini gösterir. Dolaşan hortum için otomatik açılma ve arkadaş yardımı belirtilir. Standart iki kişilik 18 baytlık giriş akışı sürüm kontrolü kullanmıyor.
- `f722b7f` · Uçan lastik ve takım arkadaşı için eski nişan hedefi tutulmaz. Misafir kanatla ayrılırsa yerleştirmede gerçek kanat sınırları kullanılır. Dönüş alanı doluysa parça çarpışması kapalı olarak bekler ve 0,4 sn arayla boş yer aranır. Tur sıfırlanınca bekleme iptal edilir. Diğer araçların ve eşyaların fiziksel geri dönüşü ayrıca denenmeli.
- Eski bot doğal devrilmede iki lastiğin de düşmesini bekliyordu. Gerçek istif yalnız üsttekini düşürüyor. Bot artık alttakinin elde kaldığını sınar. Yakalama için aynı lastiğin atılıp yere değmeden ele dönmesini arar. Hazırlık başarısızsa ilgili adımları atlamaz. Bot yeniden çalıştırılmadı. Geçmiş 40 hatanın güncel sayısı bilinmiyor.
- Tabanca ısısı ve soğuması, istif hız katkısı, yağda kayma ve kalkış, köpük, hava kuvveti, çarpışma tepkisi ve sınır dışına çıkan eşyalar kaynakta incelendi. Bu turda kuvvetler, süreler ve model değişmedi. Sentetik kontroller komut ve lastik kurallarını kapsar. Unity fiziği, gerçek gecikme ve el teması ölçülmedi.

### Manuel kabul · aynı tam paket, iki ardışık pit

- [ ] Tek lastikle dön, iki lastikle yavaş yürü ve açık alanda yön değiştir. Denge kaybında üst lastik düşerse alttaki elde kalmalı. Dar alanda duvara sıkışma ve elle geri alma durumlarını kontrol et.
- [ ] Tek lastikte Q ile at, havada E ile yakala, aynı denemeyi duvar arkasına geçerek tekrarla. Çiftte Q çalışmamalı. Kaska oturan lastik E ile ve yardım gelmediğinde kendiliğinden çıkmalı.
- [ ] Isınan tabancada tetiği bırakıp soğumasını bekle, ardından tekrar bas. İkinci kez ekip arkadaşı E ile müdahale etsin. Tabanca sahibinde kalmalı. Hortumu dört saniyeden uzun kullanarak iki saniyelik beklemeyi ve ayrı denemede arkadaş yardımını kontrol et.
- [ ] Yağda hızlı adım, yavaş geçiş, kendi kendine kalkma, arkadaşın kaldırması ve köpükle temizlemeyi dene. Basınçlı havanın hafif parçaya etkisini duvar arkasından karşılaştır. Duvara yaslanınca kamera darbesi sürekli tekrarlanmamalı.
- [ ] Gecikmeli E sırasında kurtarma hedefi normale dönsün. Yanlış itme veya farklı aleti alma olmamalı. İki kişi aynı lastiğe uzanınca tek sahip kalmalı. Kanatla ayrılma, dolu dönüş alanını boşaltma, tekrar katılma ve ikinci pitte aletlerin kullanılabilirliğini doğrula. Deneysel yerel görünümde köpük, yağ ve basınçlı aletlerin tam görsel çoğaltımı açık.

<a id="faz-4"></a>
## Faz 4 · Garaj ve servis çıkışı

`dec86d1` ile planlı serviste HUD, giriş tabelası ve garaj monitörü aracın çıkış kararını birlikte izler. İş sayısı dolduğunda kriko indirme veya çekme gerekiyorsa sayaç **BEKLE** gösterir. Yol kapalıyken **ÇIKIŞI AÇ** görünür, monitör engeli belirtir. Yol açılınca **HAZIR**, araç hareket edince **ARAÇ ÇIKIYOR**, sonuç aşamasında **PİT BOŞ** görünür. Tabela durum veya engel değişimini bir sonraki 0,2 sn yenilemesini beklemeden işler. Araç fiziği, görev sayımı, klasik iki pit ve ağ protokolü değiştirilmedi.

**5B · Planlı seride kalıcı garaj** · `1a61b31` ile üç araçlık ve sonsuz antrenmanda araç çıktıktan ve 5 saniyelik ara bittikten sonra yeni iş emri açılır. Oyuncuların konumu, eldeki sağlam parçalar, aletlerin yeri ve ısısı, krikolar, kompresör ve lastik hazırlığı korunur. Isı ve basınç normal hızında değişmeye devam eder. Seçili lastik ekipmanı ilk iş yalnızca yakıt olsa da kullanılabilir. Yeni aracın hasarı, yakıtı, aşınması, teşhisi ve süresi yenilenir. Eski hasarlı kanat eldeyse bırakılır. Araçla giden sağlam kanadın yerine rafta yedek açılır. R ve yeni oturum tam sıfırlamadır.

Araca takılı 4 lastik ve garajdaki 10 yedek aynı kimliklerle kullanılır. Eski lastik ana rafta yenilenir, hurdalıktaysa boş rafa döner. Hazır lastikler taşındığı yerde kalır. Aşınmış serbest lastikler kaybolduğunda veya araç dışında dörtten az yeni lastik kaldığında duruldukça geri alınır. Geri kazanılan aşınmış lastik için ısı ve basınç hazırlığı baştan yapılır. Eldeki, kasktaki veya havadaki lastikler stok için geri alınmaz. Her araçta `BayGeneration` bir artar. `PitStateFeed` nesne sürümünü bu değerle yeniler.

`GarageChecks` üç araç, ara hazırlığı, havadaki lastik, iki dolu el, kopuş ve R için genişletildi. Yalnız derlendi. Klasik iki araç ayrı yolunu koruyor. Solo yarış ve dört koltuklu yarış tek servis açıyor. Sabit koltuklu takım hazırlığı aşağıda ayrı ele alındı.

Kaynak ve mevcut `GarageChecks.cs` senaryoları incelendi. Aşınma eşiği %75 ve üstü, yakıt eşiği %60 altı. Menü taslağı kopyalanıyor. Karışık sırada önceki iş listesi tekrarlanmıyor. Sıcaklık ve basınç lastiğe bağlı. Yeni planlı araçta raf, iki mekanikerin elleri, aletler, teşhis, ortak hava ve sigorta yeniden hazırlanıyor. Hurda istasyonu, ekipman park göstergeleri ve sonuç toplamları kaynakta mevcut. Gerçek sahne ve cihazlar bu turda çalıştırılmadı. 20 yeni kontrol, verilen araç durumundan üretim kodunun seçtiği tabela ve sayaç metnini sınar. Çarpışmaları veya ekrandaki yerleşimi ölçmez.

### Manuel kabul · açık

- [ ] Tek araçta teşhis, ısıtıcı ve manometreyi aç. İki rafı ısıt, 1,7 ve 2,3 barı 2,0’a getir. Kullanılmış lastiği ve hasarlı kanadı ayır. Tabanca, yakıt ve kriko park işaretlerini kontrol et.
- [ ] Üç araçta iki geçiş ve sonsuz seride en az iki geçiş dene. Çıkışı krikoyla kapat. Araç çıkmadan ve ara bitmeden iş emri ilerlememeli. Süre ve iş toplamları korunmalı.
- [ ] İlk iş yalnız yakıtken bir lastiği hazırla. Bir oyuncuda bidon, diğerinde ikinci tabanca olsun. Geçişte ısı, basınç, konum, dolu eller ve arıza durumunu kontrol et. Onarılmış kompresör kendiliğinden tekrar bozulmamalı.
- [ ] Sağlam ve hasarlı kanadı ayrı geçişlerde elde tut. Boş raf, hurdalık, havaya atılan lastik, garaj dışına kaçan alet ve kasktaki lastikle dene. Sonraki araçta dört sıkı teker, iki kullanılabilir kanat takımı ve tekil aletler bulunmalı. Dört değişimi tamamla.
- [ ] İkinci mekaniker alet tutarken bağlantıyı kes. Sadece onun ekipmanı serbest kalmalı. Yeniden bağlan, odadan çık ve yeni antrenman aç. R ile de dene. İki el, soğuk raf, aletler, hava ve sayaçlar başlangıca dönmeli. Klasik ikinci aracı, solo ve dört koltuklu tek servisi ayrıca doğrula.
- [ ] İki mekanikerli garaj sınamasında iki tabancayı kullan. Sigortayı açıp kesilen işe dön. Son bijondan sonra bir krikoyu bağlı tut. Ardından krikoyu ve oyuncuyu sırayla yolda bırakıp çek. Göstergeler erken hazır olmamalı. Çıkış başlayınca hâlâ yolu açma talimatı kalmamalı. Özel antrenman ayarları standart Steam odasına bağlanmış sayılmıyor.

<a id="faz-5"></a>
## Faz 5 · Misafir girdisi ve ortak servis

**5B · Sürüş sırasında hazırlık** · `b2e80d2` ile sabit rollü `-bbb-crew4` oturumunda iki mekaniker sürüş başlar başlamaz kendi garaj görüntüsünü alır. Araç yaklaşırken de çalışabilirler. Pilot ve mühendis kendi ekranlarında kalır. Paylaşılan tahmin veya pit yolundaki ihtiyaç mekanikerin ekranında gösterilir. Ev sahibi nesneleri ve hareketi yönetir. Hazırlıkta lastik, alet, yedek parça ve kriko yerleştirilebilir. Araç dışarıda kalır, geliş sayacı ve servis süresi başlamaz.

`RaceLoop.Park` başarılı olunca pilotun o andaki hasar, aşınma ve yakıt değerleri tek iş emrine dönüşür. Aynı iki oyuncu, kamera akışları, konumlar, eldeki eşyalar ve raf düzeni korunur. Nesne sürümü yenilenir. Önceki etkileşim isteği yeni araçta kullanılamaz. Gerçek montaj için servis aracının kutuda durması gerekir. Servis sonunda garaj kapanır. Erken ayrılma da hazırlık oturumunu temizler.

**Sınırlar** · `-bbb-swap` hâlâ parkta onaylanan rollere göre garajı açar. Antrenmanın isteğe bağlı ısı, basınç ve kompresör istasyonları yarışa eklenmedi. İkinci pit, hazırlık sırasında yakınlık sesi ve yeni paket yok. `GarageChecks` içindeki hazırlık, park, eldeki tabanca, lastik kimlikleri ve gerçek iş emri senaryosu derlendi, çalıştırılmadı.

- [ ] Dört PC ve aynı tam pakette sabit rolleri dene. İlk düzlüğe çıkınca iki ayrı kamera ve eşzamanlı hareket, 20 saniyeden uzun hazırlık, lastiği boş rafa bırakıp geri alma, kriko sürükleme ve elde tabancayla parkı kontrol et. Pilot pite girmeden veya kutuda durmadan işlem başlamamalı.
- [ ] Pilot bir girişi kaçırsın. Hazırlık korunsun. Parkta aynı nesne iki kişiye geçmemeli. Hazırlıkta ağ kesintisi, F8, yeniden katılma, servis, finiş ve ikinci yarışı dene. Devirli modda oylama ve park onayı öncesinde garaj açılmadığını ayrıca kontrol et.

`81980f3` ile iki kişilik görüntü aktarımında, yerel kamera modunda ve dört kişilik deneysel serviste misafirin Q basılıyken odağı veya kontrolü kaybetmesi iptal gönderir. Gönderim kabul edilmezse tekrar denenir. Kontrol geri geldiğinde Q bırakılıp yeniden basılmalıdır. Ev sahibinde 0,4 saniyeyi aşan girdi sessizliği birikmiş tuşları ve kamera hareketini temizler. Steam bağlantı hatası bildirildiğinde ilgili mekanikerin bekleyen E hedefi de silinir. Paket sıra numarası korunur. Eski 18 baytlık akış artık geçersiz tuş bitlerini, tuş basılı olmadan gelen basma olayını ve bozuk hareket verisini reddeder.

Lobi, yeniden katılma, rol devri, kamera ve bas-konuş yönlendirmesi kaynakta incelendi. Ses kanalları, fizik yetkisi ve paket biçimi değişmedi. Sentetik testler girdi filtresini, paket kabulünü ve yardım komutu sırasını kapsar. Unity olay sırası ile gerçek bağlantı gecikmesi oyuncu kabulüne kaldı.

- [ ] Aynı tam paketi ve aynı `Application.buildGUID` değerini kullanan ayrı Steam hesaplarıyla iki bilgisayarda standart ve yerel kamera modlarını, dört bilgisayarda takım servisini dene. Lobide 20 saniyeden uzun bekle. Yeniden katılanın hazır durumu sıfırlansın ve yalnız ev sahibi başlatabilsin.
- [ ] Misafir tek lastikle normal Q bırakışını ve sağ tıkla iptali denesin. Sonra Q basılıyken Alt+Tab veya Steam kaplamasını açsın. Geri dönünce lastik elde kalsın. Q bırakılıp tekrar basıldıktan sonra normal atış yapılabilsin.
- [ ] İki mekaniker aynı eşyayı alsın. Tek sahip görünmeli. Yardım sırasında bağlantıyı kesip yeniden katılınca eski E isteği itmeye dönüşmemeli. Diğer mekanikerin servisi ve kamera kontrolü etkilenmemeli. Devirli odada eski ve yeni pilotun kamera ve rol yetkilerini tekrar dene.
- [ ] Ses testi yalnız ayrıca onaylandığında yapılacak. Varsayılan kapalı durum, bas-konuş bırakışı, mesafe, rol, kaplama ve kopuşta yönlendirmeyi ayrı ayrı kontrol et.

## Dört kişilik takım yarışı (deneysel)

[SteamCrewRun](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/SteamCrewRun.cs) odayı yarışa bağlar. Ev sahibi pilottur, katılım sırasına göre mühendis ve iki mekaniker gelir. Dört kopya da aynı paketten `-bbb-crew4` ile açılır. Argümansız açılış eski iki kişilik modu kullanır.

- Protokol `pit-crew-02`, kanallar 48241 (girdi), 48242 (telemetri), 48243 (garaj durumu), 48244 (isteğe bağlı takım sesi). Sürüm eşleşmesi aynı `Application.buildGUID` ister.
- Mühendis planı kendi ekranında görür ve telsizle anlatır. `B` ile garaj hazırlığını ve isteğe bağlı yazılı notu paylaşabilir. Pite giriş ve park elle yapılır. Pilot kutuda durunca mekanikerler yerel görüntüyle servise geçer. Pilot bu sırada takım ekranını görür. Servis bitince kokpite döner.
- JPEG yedeği yok. Kamera açılamazsa veya servis sırasında 20 saniyeden uzun süre eksiksiz garaj durumu gelmezse ilgili mekaniker odadan çıkar. Üyelik değişince yarış sıfırlanır.
- `6f2c4bc` ile Steam üyelik bildirimi koltuk kontrolünü öne alır. Doğrudan bağlantı hatası o eşin verisini geçersiz kılar. Mühendis bağlantısı kesilirse pit çağrısı silinir. Yalnızca yeni, doğrulanmış oyun verisi bağlantıyı geri getirir. Ses paketleri süreyi uzatmaz.
- Ev sahibi herhangi bir misafirden 20 saniyeden uzun süre girdi alamazsa yarışı kapatıp lobiye döner. Pilottan 25 saniyeden uzun süre telemetri alamayan misafir odadan çıkar. Pilotta Esc yarışı bırakır, F8 odadan ayrılır. Kalıcı kopma sonrası oyuncu yeniden katılır, ekip yeniden hazır olur. Yarım yarış geri yüklenmez.

Sessiz canlı test için dört ayrı PC, dört Steam hesabı ve aynı yeni tam paket gerekir. Dört koltuğu ve hazır onaylarını kontrol et. Başlangıç, `B` ile hazırlık paylaşımı, pit girişi, iki mekanikerin aynı anda E kullanması, servis sonrası piste dönüş, finiş ve ikinci yarışı dene. Her rolden ayrılma, geçici kesinti, zaman aşımı ve yeniden katılmada hazır durumunu karşılaştır. Ekip sesi kapalı kalsın.

### Takım sesi · `45efd3e`, `22ccfd4`

[CrewRadio](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/CrewRadio.cs) paketleri doğrular. [SteamCrewRadio](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/SteamCrewRadio.cs) gönderimi, dinlemeyi ve yarış bitiminde temizliği yönetir.

- Dört kişilik modda Ayarlar → Takım Sesi varsayılan olarak kapalı. Dinleme ve bas-konuşu birlikte etkinleştirir. Dinleme ayrıca susturulabilir. Varsayılan tuş `T`. Takım izni ve tuşu ikili moddan bağımsızdır. Dinleme düzeyi, susturma ve mesafe ayarları ortaktır.
- Pilot ve mühendis karşılıklı telsiz kullanır. Mühendis iki mekanikere de ulaşır ve her ikisini duyar. Pilotla mekaniker arasında doğrudan hat yoktur. İki mekaniker yalnız serviste birbirini konuma göre duyar. Ev sahibi dinleyene göre yönü hesaplar. 2,5 metreye kadar tam ses, varsayılan 14 metrede sessizlik, ayar aralığı 6–30 metre.
- Ev sahibi kendi takım sesi kapalıyken de izin veren misafirler arasında sıkıştırılmış paketleri aktarır. Bu aktarım yerel dinleme veya kayıt gerektirmez. Üye tercihi yarış kimliğine bağlıdır. Eski yarış, yanlış koltuk, sahte gönderen, tekrar ve sınır aşımı reddedilir. Oyun odağı kaybolduğunda veya Steam katmanı açıldığında konuşma durur. Devam etmek için yeniden basmak gerekir.
- Gerçek mikrofon, kodlama, eşzamanlı konuşma, stereo yön, tuş ve ses göstergesi kullanıcıların ayrı izniyle sınanmalı. Bu turda ses aygıtı kullanılmadı.

<a id="faz-6"></a>
### Faz 6 · Takım yarışı · `2317d2d`

**Takım havası ve güncel servis önerisi** · `96aa0b9`, `6639759`

- Ev sahibi takım lobisindeki **HAVA** düğmesiyle kuru, yağmur veya değişken hava seçer. Varsayılan kurudur. Değişiklik yeni lobi onayı gerektirir. Üç misafir yeni koşulu görüp tekrar hazır olmalıdır. Starttan sonra seçim kilitlenir.
- Lobi kaydı `C2` ile 238 ASCII bayttır. Telemetri `BBR` sürüm 2 kullanır. 16. ofsetin üst dört biti hava, alt dört biti yarış aşamasıdır. Yanlış hava, tutarsız ıslaklık ve eski sürüm reddedilir. Devir alan pilot aynı yarış koşullarını devralır.
- Değişken havada yağmura kalan mesafe ev sahibinin toplam yarış mesafesinden hesaplanır. İlk 1.050 metreden itibaren zemin ıslaktır. Nominal hız sınırı 72 m/sn'den 64 m/sn'ye, zemin tutuş katsayısı 1'den 0,8'e iner. Su birikintilerinde hız ve şerit de etkilidir. Mühendis yaklaşan yağmuru metreyle görür.
- Yeni kanat hasarı, bir lastiğin %75 aşınmaya ulaşması, %60 altı veya %20 ve altı yakıt ve yağmur başlangıcı mühendis ekranında dört saniyelik bir başlıkla belirtilir. Aynı değerleri taşıyan paketler süresini uzatmaz. `B` ile paylaşılan hazırlık bilgisi güncellenir. Telsiz konuşmasını mühendis yapar. Pilotun kararı değişmez, yazılı not için `Tab` gerekir.
- Hazırlıkta tutulan aletler ve raf düzeni hava değişimiyle sıfırlanmaz. Pit yolunda tahminin yerini gerçek değerler alır. Başarılı parkta `ServicePlan.FromVehicle` aracın o andaki değerlerini kopyalar. Sonraki hava veya telemetri değişimleri açık emre iş eklemez. Hazırlık sırasında servis saati ve montaj kapalı kalır. Devirli modda garaj hâlâ park ve rol onayından sonra açılır.
- [ ] Dört ayrı Steam hesabı ve aynı yeni tam paketle üç koşulu dene. Hazır onaylarını, değişken havada ilk 1.049–1.050 m geçişini, sonraki tur su birikintilerini ve hız hissini karşılaştır. Bir mekaniker tabancayı tutarken `B` ile plan paylaş, son anda kanada hasar ver, bir girişi kaçır. Elde kalan ekipmanı, tek seferlik uyarıyı, pilotta otomatik yönlendirme olmadığını ve parkta gerçek işleri doğrula. İki olası pilot devrinde ve ikinci yarışta hava durumunu yeniden kontrol et.

**5A · Mühendis pit penceresi · `c042d45`**

- Yalnız mühendis, bir sonraki girişte durulursa A/B/C rakipleriyle şimdiki ve tahmini servis çıkışı farklarını görür. İşaretli metre farkı rakibin toplam yarış mesafesinden pilotunki çıkarılarak hesaplanır. Artı rakibin önde, eksi geride olduğunu gösterir. Aynı asfaltı paylaşan farklı turlardaki araçlar için ayrı tur trafiği uyarısı vardır. Rakibin kendi temposunda iki saniyelik mesafe yakın sayılır.
- [EngineerWindow](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/CrewRaceState.cs) mevcut telemetriden çalışır. Girişe kadar anlık hızı sabit kabul eder. 70 m pit yolunu 12 m/sn, parkı 0,4 sn varsayar. Beklenen iş sayısına göre 1, 4 ve 7 iş için sırasıyla 30, 55 ve 70 saniyelik örneklerden ara süre hesaplanır. Bu değerler denge varsayımıdır. Oyuncu hızı, manuel park ve hatalar süreyi değiştirebilir.
- Rakip tahmini [RaceLoop](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/RaceLoop.cs) ile aynı kuru veya ıslak tempo, zorunlu durak ve finiş hesabını kullanır. Yağmur bekleniyorsa rakiplerin temposu da pilotun tahmini yağmur anında değişir. Her rakip aynı hava saatini izler. Zaten kutudaki botun kalan süresi pakette yoktur. Bu durumda ekranda `PİT ?` görünür. Tahmin anında serviste kalacak veya finişe ulaşacak rakipler çıkış trafiğine sayılmaz.
- Kanat hasarı, %20 ve altı yakıt, son giriş / ek tur ve %75 aşınma bekleme önerisinin önüne geçer. 36 km/sa altında çıkış tahmini bekler. Pit yolunda gerçek işler gösterilir. Servis bitince ikinci pencere açılmaz. Pilot otomatik öneri almaz. Telsiz, Tab notu, B ile hazırlık paylaşımı, manuel giriş ve devir kuralları korunur. Yeni ağ alanı yok.
- [ ] Dört PC ile her iki takım modunda erken ve geç pit dene. A/B/C farklarını gerçek çıkışla karşılaştır. Aynı tur, tur bindirme, kutuda bekleyen bot, kaçırılmış giriş ve kritik yakıtı gözle. 720p ve 1080p ekranlarda metinleri ve önerinin okunabilirliğini kontrol et. Ekip sürelerini ölçüp yakınlık ve servis varsayımlarını değerlendir.

**Mühendis pist haritası · `4519053`**

- Dört kişilik iki yarış modunda yalnız mühendis ekranı [CircuitMap](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/CircuitMap.cs) yolunu üstten gösterir. Sürüşte tur sonu bir sonraki turun başlangıcını tekrarlar. Yerel geometrinin iki ucu ayrı olduğu için harita starttan finişe soldan sağa açılır. Tek ölçekle 32 metrede bir örnek alınır. Giriş 1.360 m, kutu 1.430 m ve ikisi de sağ şeritte işaretlidir.
- P pilotu, A/B/C botları gösterir. Renkli noktalar araçların tur içi mesafesini izler. Aynı konumdaki araçlarda harfler kayar. Normal takım paketi yanal konum taşımadığı için işaretler yol eksenindedir. Pilot pit yolunda ve serviste pit şeridine yerleşir. Ek turdaki pilot başlangıca döner, bitiren araçlar finişte kalır. Telemetri kesilirse mevcut bekleme ekranı açılır.
- [ ] Dört bilgisayarda ilk dizilişi, tur bindirmeyi, yaklaşma ve kutuda geri manevrayı, servis önerisini, devri ve finişi kontrol et. Etiketleri 720p ve 1080p ekranda gözle doğrula. Diğer rollerin mesafe çizelgesi, ağ paketleri ve sürüş kamerası değişmedi.
- [ ] Oturarak serbest bakış açık. Mühendis şu an tam ekran panel kullanıyor. Mühendise bağlı bir koltuk kamerası yok. Canlı garaj görüntüsü mekanikerlere yönlendiriliyor. Yerel koltuk bakışı için görüş noktası, odağın kaybında girişin kesilmesi ve mühendis için görünür garaj durumunun ayrıca tasarlanması gerekiyor.

**Mühendis ekranı ve telsiz · `26c233f`**

- Mühendis öneriyi kendi ekranında okur, bas-konuş ile pilota kendisi anlatır. Takım sesi başlangıçta kapalıdır. İzin verildiyse ekranda ayarlanmış telsiz tuşu görünür. Otomatik ses, otomatik yazılı bildirim veya zorunlu yanıt yok. Mühendis `B` ile mekanikerlerin hazırlık listesini ve alternatif yazılı notu paylaşır, tekrar `B` ile geri alır.
- Takım kokpitinde öneri, tahmin ve cevap düğmeleri kendiliğinden görünmez. Sağ giriş şeridinde son 315 metrede giriş mesafesi ve 100 km/sa sınırı gösterilir. Pilot kararını aracı sürerek verir. Manuel giriş ve park her zaman mümkündür. Pilot yalnız `Tab` basılıyken paylaşılan notu okuyabilir. Açık notta `B` ve `Enter` sırasıyla giriş ve bu tur pistte kalma niyetini ekibe bildirir. Bu yanıtlar isteğe bağlıdır, pilot devrine ve servis kurallarına dokunmaz. Tab bırakıldığında, odak kaybında veya kaplama açıldığında not kapanır. Solo kokpitteki Tab işlevi değişmedi.
- Giriş kaçarsa öneri bir sonraki giriş için açık kalır ve pilot yanıtı sıfırlanır. Geri çekme, kopma, mühendis verisinin 1,5 saniye eskimesi veya pit yoluna giriş yanıtı da kapatır. Önceki önerinin tuşu yeni öneriyi onaylayamaz.
- [CrewServiceBrief](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/CrewRaceState.cs) ev sahibinin telemetrisindeki hız ve pist virajlarından giriş süresini, değişmesi beklenen tekerleri, mevcut kanat hasarını ve tahmini dolum yüzdesini çıkarır. Süre giriş çizgisine kadardır. Pit yolunda hedef kutu olur. Durunca veya kutudan uzaklaşınca süre yerine çizgi görünür. Tahmin anlık hızı ve tamsayı verileri kullanır. Islak kesimlerde hız tahmini 64 m/sn ile sınırlıdır. Frenleme ve geçişteki yavaşlama ayrıca modellenmez. Yeni temas, fren veya hız değişimi sonucu değiştirebilir. Pit yolunda tüketim ve aşınma durur. Parkta gerçek iş emri kullanılır. %75 ve üstü aşınma değişim, %60 altı yakıt tam dolum gerektirir. Pilotun kararı girişle ilgilidir. Tek tek iş seçimi ve kısmi dolum eklenmedi.
- Ağda ev sahibi pilotun yanıtı telemetrinin 17. bayt ofsetindeki iki üst bitte taşınır. Paket boyutları 55 ve 93 bayt kalır. Eski paketler protokol sürümünden reddedilir. Dört bilgisayarda aynı güncel tam paket ve aynı `buildGUID` gerekir. Eski ZIP uygun değil.
- [ ] Dört ayrı bilgisayarda iki takım modunda da pilotun paylaşım sonrası otomatik uyarı almadığını doğrula. `Tab` kapalıyken `B` ve `Enter` pit yanıtı vermemeli. Tab açıkken notu ve iki niyet bildirimini, kaplama ve odak kaybını, geri çekmeyi, kaçırılan girişi, yanıtsız manuel parkı ve iki mekanikerin hazırlık listesini dene. Gerçek telsiz ayrıca izin ister. Fiziksel mühendis istasyonu ve serbest bakış açık.

**Kaynak denetimi · `b836818`**

- Mekanikerin girişten önce gönderdiği vazgeçme paketi pit yolunda ulaşırsa ev sahibi park kesinleşene kadar anlaşmayı iptal eder. Aynı aralıkta yeni aday kabul edilmez. Eski pilot sürüş yetkisini korur ve normal servis açılır. Parktan sonra gelen iptal için mevcut rol doğrulaması ve güvenli durma kuralları korunur.
- Steam kopuş bildirmese bile mühendis girdisi 1,5 saniye boyunca yenilenmezse ev sahibi bir sonraki telemetride pit çağrısını kaldırır. Eski sıra numarası çağrıyı geri getirmez. Yeni ve geçerli mühendis girdisi, çağrı hâlâ isteniyorsa sürüş sırasında tekrar açabilir.
- Kontroller geciken iptali, pit yolunda yeni başvuruyu, normal servis ve piste dönüşü, çağrının 1,49 saniyede korunup 1,5 saniyede silinmesini ve yeni paketle toparlanmayı kapsıyor. Paket biçimleri değişmedi.
- [ ] Dört PC ile girişten hemen önce H ile vazgeçmeyi ve mühendis bağlantısının kısa süreli kesilmesini dene. Çağrıyı hem pilotta hem mekaniker ekranında izle. İptalde normal servis, onaylı devirde yeni pilotun kokpiti, çıkış ve finiş doğrulansın.
- [ ] Üç turluk solo ve on turluk takım yarışında giriş kaçırma, geri hizalama, servis, çıkış, ek tur ve finişi hem 3B hem `-bbb-flat-track` ile dene. Gerçek yarış süresini ve mekanikerlerin boşta kaldığı süreyi ayrı ölç.


- [RaceLoop](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/RaceLoop.cs) takım yarışını 10 tur ve bir zorunlu servis olarak yürütür. 1.600 metrelik tur, toplam 16 km. Solo yarış üç turda kalır. Takım yakıtı %66 ile başlar. Mesafe başına tüketim solo değerin %50’si, doğal aşınma %58’idir. Bunlar ilk denge ayarlarıdır.
- Mühendis önerisi trafik ve araç ihtiyacına göre değişir. Erken durmak mümkün. İlk girişte temiz araba da yakıt işi çıkarır. Mühendis anlık hız ve yağışa göre girişe kalan tahmini süreyi görür. `B` ile paylaşılan not geri alınabilir. Giriş kaçarsa not sonraki giriş için açık kalır. Pit yoluna girince kapanır, servis sonrası tekrar açılamaz.
- Sağ şeritte 1.360 m çizgisini en fazla 100 km/sa ile geç. 1.430 m kutusunda boyuna 2,6 m, enine 1,15 m toleransla, hız 0,4 m/sn altındayken 0,35 saniyeden uzun dur. Taşarsan S ile geri gel. Servis yapılmadıysa finiş ek tur verir. Yarış aşamaları değiştiğinde ev sahibi hemen güvenilir durum paketi yollar. Düzenli telemetri 10 Hz olarak sürer.
- Serviste pit sayacı ilerledikçe yarış süresi ve botlar güncellenir. Çıkışta yalnız kalan süre eklenir. Finişte gösterilen servis dışı süre, mekanikerlerin gerçekten boşta kaldığı süreyi ölçmez. Hazırlık, bekleme ve çalışma süreleri ayrıca gözlenmeli.
- Sabit ortalama hız ve servis süresiyle yapılan üç sentetik hesap 58 m/sn + 30 sn için 310,9 sn, 50 m/sn + 55 sn için 379,8 sn, 40 m/sn + 70 sn için 474,5 sn verdi. Hesapta pit yolunda 70 metre, kutuda duruş ve 5. tur servisi var. Start sayımı, insan sürüşü, çarpışmalar ve ağ gecikmesi ölçülmedi. **5–8 dakika hedefi gerçek sürüşte doğrulanmadı.**

### Pilot değişimi · deneysel Steam yolu · `05d903d`, `cd82545`

[DriverTransfer](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/DriverTransfer.cs) ve [SteamCrewRun](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/SteamCrewRun.cs) üretim koduna bağlıdır. **Canlı dört PC testi yapılmadı.** Bu kodu içeren Windows paketi henüz yok.

- Dört PC'de aynı tam yeni paket ve iki başlatma argümanı kullanılır. `-bbb-crew4 -bbb-swap` ayrı `pit-crew-swap-02` odası açar. Yalnız `-bbb-crew4` mevcut sabit rolleri korur. Argümansız başlatma ikili modu kullanır. Aynı kaynak koddan ayrı derlemeler farklı `Application.buildGUID` üretebilir.
- Mekaniker pistteyken `H` ile sıradaki pit için gönüllü olur. İlk isteği gören pilot kendi kokpitinde `Y` ile onaylar. Girişten önce aynı tuşla vazgeçilebilir. Mühendisin `B` çağrısı ayrıdır. Mühendis onayı gerekmez. H veya Y daha önce takım konuşma tuşu seçildiyse devirli modda varsayılan T kullanılır. Giriş kaçarsa anlaşma sona erer.
- Yalnız ev sahibi, fiziksel park doğrulanınca bir kez devir yapabilir. Steam kimlikleri, oda sahibi, simülasyon ve eşya fiziği sabit kalır. Yeni pilotun açık isteği ile tur ve istek numarası eşleşmelidir. Üç misafir de yeni rol sürümüne yanıt verene kadar araç durur. Onay yoksa normal servis sürer. Başlamış devirde yanıt eksik kalırsa altı saniye sonra ekip lobiye döner.
- Eski pilot birinci fiziksel mekanikerin ellerini ve kamerasını alır. Diğer mekanikerin durum paketi ikinci kontrolcüden gelir. Yeni pilot serviste bekler, çıkışta kokpit görünümünü ev sahibinden alır. Telsiz eşleşmeleri ve kamera alıcıları yeni role göre belirlenir. Gerçek görüntü ve telsiz davranışı denenmedi.
- Çıkışta sürüş tuşlarını bırak, ardından W/S, A/D ve boşlukla sür. İlk nötr girdi beklenir. Ev sahibi en fazla 30 Hz kokpit durumu, sürücü en fazla 40 Hz sürüş girdisi yollar. Girdi 250 ms eskiyse sürüş ilerlemez. Odak geri geldiğinde yeniden nötr girdi gerekir. On saniye içinde etkinleşemeyen sürüş veya bildirilen bağlantı hatası güvenli iptale gider. Finişte yeni pilot Enter ile döner. Ev sahibi Esc ile iptal edebilir. F8 odadan çıkar.
- Devirli modun kontrol paketleri 27 veya 50 bayt, telemetri 93 bayttır. Garaj görünümü dört baytlık rol ve alıcı bilgisi taşır. Dört koltuk arasında tek yarışta bir devir desteklenir. Misafir kokpiti son doğrulanmış durumu çizer. Yerel sürüş tahmini ve kareler arası yumuşatma yoktur.

**Sessiz canlı doğrulama sırası**

1. Sabit rollü mod, devirli modda onaysız yarış, ardından iki mekanikerle ayrı ayrı yarış. Her koşulda bir pilot, bir mühendis ve iki mekaniker kalmalı. İki oyunculu modu ayrıca kontrol et.
2. Rakip talepleri, son anda vazgeçmeyi, kaçırılan girişi ve kutuda geri hizalamayı dene. Eski sürücü servis sırasında eşya tutabilmeli. Diğer mekaniker kendi kamerasını görmeli. Yeni pilotun servis komutları kabul edilmemeli.
3. Çıkışta basılı gaz, odak kaybı, gecikme, devir sırasında kopma, finiş ve aynı lobide ikinci yarış. Eski pilotun gazı etkisiz kalmalı. Yeni yarış başlangıç rollerine dönmeli. Takım sesi ve mikrofon ayrı izin olmadan kapalı kalmalı.

### Hafif 3B pist · `1db539c`, `8ecb938`

- [CircuitMap](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/CircuitMap.cs) 1.600 metrelik turu dörder metrelik kesitlerle üretir. Viraj, araçların yanal konumu ve tur farkı sürüşteki hesapla aynıdır. Finişin ötesinde ilk 320 metre aynı doğrultuda tekrar kurulur. Bu kokpit için devamlı bir yol sağlar. Kuşbakışı kapalı bir dünya haritası veya yeni bir fizik pisti üretilmedi.
- [CircuitView](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/CircuitView.cs) solo pilot, takım pilotu ve devir alan sürücü için tek çizim yolu kullanır. Rakipler pistteki mesafe, şerit, pit bekleme ve finiş bilgilerini izler. Park şeridi, kutu sınırı, bordürler, bariyerler ve yağmurdaki su birikintileri 3B yol katmanındadır. Mevcut kokpit, eller, aynalar, göstergeler ve yağmur çizgileri üstte kalır.
- 960×540 URP kamera, 224 metre görüş, katman 27 ve tek aydınlatmasız materyal. Gölge, MSAA, HDR ve son işlem kapalı. Pist parçaları bir kez oluşturulur. Serviste veya kokpit gizlendiğinde kamera kapanır. Sahneye çarpışma gövdesi ya da dinleyici eklenmez. Ağ paketleri ve yetkiler değişmedi.
- Yeni kodda 3B görünüm varsayılandır. Önceki perspektif görünüm için başlatma seçeneklerine yerel olarak `-bbb-flat-track` eklenebilir. Kamera ilk kareyi dönene kadar eski çizim kalır. URP, hedef veya shader desteği yoksa ya da kamera beş kareden uzun yanıt vermezse eski çizim kullanılır. Kamera yanıt verdiği halde oluşan görsel hatalar otomatik saptanamaz.
- **Açık doğrulama** — Unity'de shader içe aktarımı ve gerçek ekran kontrolü yapılmadı. Sonraki izinli pakette düz yol, iki yönde viraj, tur çizgisi, pit girişi, ileri ve geri park, yağmur, rakip geçişi, servis sonrası kokpit ve devirli yarışta uzak sürücü kontrol edilmeli. Aynı park ve virajları `-bbb-flat-track` ile karşılaştır. Kare süresi, ekran oranı ve dört PC Steam testi açık.

**Faz 6 kalan işler.** Dört kişilik kesintisiz yarış ve devir için canlı doğrulama, sürüş dengesi, gerçek yarış süresi, temiz tur tüketimi, mekaniker bekleme süresi, 3B pistin ekran ve performans doğrulaması, mühendisin serbest bakışı, parça ve lastik stratejisi, bölgesel hasar, pist olayları ve vizör etkileşimleri.

**Faz 7 kalan işler.** Solo kayıt ve denge doğrulaması, garaj yerleşimi, ekipman ve dezavantajları, takım kıyafetleri, farklı pistler, takım havasının canlı kabulü ve güvenlik aracı kararları, ekonomi değerlendirmesi ve farklı ekip düzenlerini Steam'de karşılaştırma.

## Kapsam ve kanıt

| Dilim | Kaynaktaki durum | Kapanış için gereken |
| --- | --- | --- |
| 4 · Garaj | Elle veya rastgele iş listesi, tek araç, üç araç, sonsuz seri, ısıtıcı, ölçüm, teşhis, ortak hava, arıza ve sonuçlar | Arka arkaya farklı araçlarda erişim, tutuş, uyarılar ve geri kazanım. İki insanın ortak iş akışı |
| 5 · Lobi | Steam arkadaş odası, davet, iki kişilik servis ve deneysel dört koltuk, hazır onayı, ev sahibi başlatma, sürüm denetimi, kopma ve takım sesi | İki ve dört PC testi, tekrar katılma, gecikme ve ses ölçümü |
| 6 · Yarış | 3B yol ve yedek perspektif çizimi, üç bot, solo üç tur, takım on tur, manuel park, tek servis, ayrı mühendis koltuğu | Dört kişilik gerçek yarış, süre, sürüş hissi, ekran oranları ve pit geçişi doğrulanmalı. 3B pist ve pilot değişiminin canlı testi açık |
| 7 · İlerleme · `1c1e178`, `2a122cd` | Kuru, yağmurlu veya değişken hava, su birikintileri, tutuş ve hız farkı, puan, beş kokpit rengi, son ve en iyi pit süresi | Kayıt ve denge kontrolü. Kıyafet, ekipman geliştirme, yerleşim, farklı pistler ve takım ekonomisi açık |

Ortak tabanca sonrasında 78 çalışma zamanı kaynağı Roslyn ile Editör ve Windows Player tanımlarında ayrı ayrı derlendi. Unity, Play Mode, EXE, Steam, ses ve mikrofon açılmadı. Önceki `BOX-BOX-BOX-Online-Test-82ee4ef.zip` korundu. Eski derleme günlüğü sıfır hata gösteriyor. ZIP son bağlantı, takım sesi, yarış, devir, 3B pist, el teması, pit güvenliği, ekip yardımı, garaj göstergesi, ağ girdisi, geç devir iptali, servis önerisi, pilot yanıtı, mühendis haritası, isteğe bağlı yazılı not, pit penceresi, kalıcı garaj, yarışta hazırlık, takım havası ve tabanca yakalama değişikliklerini içermiyor. Yeni paket üretilmedi.

Önceki `1dcd679` raporunda 70/70 çevrimdışı co-op, 49/49 sentetik ses, 152/152 garaj ve 183/183 ek ön teker kontrolü var. Bunlar eski sürüme ait. Eski genel bot senaryosunda ayrıca 90 geçen, 40 başarısız ve 2 atlanan kontrol bildirildi. `2a08d87` görünmez iç bariyer değişikliği de iki oyuncu ile doğrulanmalı.

## Önce iki bilgisayarda lobi

1. Yeni test paketi için ayrı onayla tek Windows Steam test derlemesi üret. Giriş noktası `BoxBoxBox.EditorTools.BBBBuild.BuildSteamTest`. Mevcut çıktıları koru. Yeni klasör ve ZIP adında commit kullan. AppID 480 test dosyasını, commit'i, paket hash'ini ve build GUID'ini kaydet. İki Steam arkadaşına **aynı tam paketi** ver. Ayrı ayrı derlenen aynı kaynak farklı `Application.buildGUID` üretebilir. Eski `1dcd679` ZIP'i ve standart `Win-2a08d87` bu kodu içermez.
2. İki ayrı hesap ve PC ile Multiplayer → Oda Kur → Arkadaş Davet Et. Arkadaş listesinden Katıl, Steam daveti ve kapalı oyunda `+connect_lobby` yollarını ayrı dene. İsimler ve 1/2 → 2/2 değişimi görünmeli. Misafir hazır olmadan servis başlamamalı.
3. Hazırım → Hazırlığı Geri Al → tekrar Hazırım. Gecikmiş ilk başlangıç yeni onayı kullanmamalı. Yalnız ev sahibi Servisi Başlat ile klasik iki piti açabilmeli. Oda arama ve katılmayı iptal edip hemen tekrar dene. Eski istek yeni odayı değiştirmemeli.
4. Aynı tabancayı eşzamanlı almayı, iki krikoyu, dört tekeri, kanadı ve yakıtı dene. İki ekranda sahiplik ve sonuç tutarlı kalmalı. Açık pit aralıklarında yürümeyi, atılan lastik ve krikonun içeride kalmasını, dış sınır ve beton blokları kontrol et. Tekrar katıldıktan sonra yinele.
5. Misafir F8 ile çıkınca ev sahibi beklemeye dönmeli. Tekrar katılım yeni hazır onayı gerektirir. Ev sahibi ayrılınca misafir menüye dönmeli. Trafik 20 saniye kesilirse oda kapanır, yeni oturum gerekir. Kaldığı yerden geri yükleme yapılmıyor. Farklı protokol veya build ile bağlantı öncesi sürüm uyarısını kontrol et.
6. Sorun olursa rol, iki build kimliği, tekrar adımları ve logları kaydet. Bu turdaki test planı sessiz. Ses ve mikrofon için kullanıcıların ayrı izni gerekir.

## Ağ kodunu oyunu açmadan doğrulama

Repo kökünde yeni bir PowerShell 7 oturumunda [Run.ps1](../Unity/Tools/NetChecks/Run.ps1) dosyasını çalıştır. Betik oyunun bağımsız C# sınıflarını bellekte tek derlemeye alır. Steam, Unity sahnesi, kamera veya ses aygıtı kullanmaz.

```powershell
& ./Unity/Tools/NetChecks/Run.ps1
& ./Unity/Tools/NetChecks/CheckGarage.ps1
& ./Unity/Tools/NetChecks/CheckHands.ps1
```

| Kontrol grubu | Geçen | Kapsam |
| --- | ---: | --- |
| El teması | 27 | Yerleştirme boyunca temas, son poz, parçanın el değiştirmesi, sıfırlama, kalan lastik ve sonraki işlem |
| Pit servisi | 47 | Hizalama toleransı, aks ve çıkış koşulları, kısmi yakıt, bijon yaklaşma sınırları ve kişi başına uyarı |
| Lobi | 23 | 45 saniye bekleme, üye verisi okuma aralığı, hazır olma ve iptal, yayın hatası, başlangıç, ilk paketten önceki bekleme, 20 saniyelik oyun bağlantısı sınırı, yeniden katılma ve abonelik |
| Durum paketi | 26 | Gönderen, oturum kimliği, sıra, bütünlük, geçersiz koordinatlar, hatalı kayıtta eski durumun korunması ve tam yenileme |
| Yetki ve komut | 68 | Dört sanal katılımcı, rol ve koltuk kuralları, kişi başına sıra, eşzamanlı istek, tekrar, yeni araç, standart biçimden geçiş ve E tuşunun sonraki karede bir kez tüketilmesi, yardım ve alet komutlarının sürümü, girdi kesintisi ve geçersiz paketler |
| Tabanca yakalama | 42 | Görüş, erişim, uçuş, tek sahip, kimlik, iki tabanca, eski komutlar, kesinti ve geri bildirim |
| Lastik fırlatma | 12 | Tek ve çift istif, yerleştirme, fırlatma sonrası bekleme, tepe noktası, zemin ve sekme |
| Garaj göstergeleri | 20 | Teşhis, eksik işler, iki kriko, bijon işlemi, çıkış engelleri, yolun tekrar kapanması ve yeni araç |
| Planlı araç geçişi | 27 | Ara, çıkış, ekipman, raf, havadaki ve eldeki lastikler, art arda 30 tam değişim için stok hesabı, nesne sürümü ve sahiplik |
| Yerel görüntü | 67 | Her zorunlu kaydın sırayla eksilmesi, iki oyuncu kimliği, görüş açısı, ikinci tabanca ve görüntü zaman aşımı |
| Dört koltuk | 24 | Pilot, mühendis ve iki mekanikerin yetkileri, mesaj türleri, tekrar, kopma, ayrılma ve yeni oturum |
| Pist | 9 | Eski kayıtlar, hava geçişi, puanlar, su birikintisi, hız ve şerit etkisi, tur ölçeği |
| Koltuk ve üyelik | 34 | Lobi kaydı, hava seçimi, hazır onayı ve yeni yarış |
| Yarış paketi | 67 | Telemetri kodlama, sıra, hava sürümü ve geçerlilik, servis tahmini ve yanıt bitleri |
| Takım bağlantısı | 96 | Değişen öneri, hazırlık, pas, park, rol, girdi, bağlantı kesilmesi, öneri ve isteğe bağlı yazılı yanıt, yeni giriş, zaman aşımı |
| Takım sesi | 65 | Sentetik baytlar, tercih, odak, rol, yarış, gönderen, sıra, sınırlar ve mesafe |
| Yarış döngüsü | 52 | Solo ve takım kuralları, şerit uyarısı, giriş, park, servis, botlar, ek tur ve süre örnekleri |
| Pit penceresi | 45 | Yağış ve park emri, mühendis yetkisi, iş maliyeti, işaretli fark, tur trafiği, bot bekleme ve finişi, kritik ihtiyaçlar, geçersiz veri ve dönüş |
| Pist geometrisi | 34 | Kesit uzunluğu, yön, şerit, tur geçişi, rakipler, kutu ve giriş boyası, su, yüzey sınırları, kamera geçişi ve yedek çizim kararı, mühendis haritası ve etiket yerleşimi |
| Pilot değişimi | 151 | Tabanca pası, hava devamlılığı, üretim paketleri, onay, pit yoluna geciken iptal, iki mekaniker, rol, kamera, telsiz yetkileri, girdi, kopma, öneriyle birlikte devir, normal mod |

`82ee4ef` tabanında 287, `fcadf8b` sürümünde 363 kontrol geçti. `d667a22` sürümündeki 17 tasarım kontrolünün yerini üretim koduna bağlı 116 kontrol aldı. `27a4d93` sürümündeki 531 kontrole 24 pist kontrolü eklendi. `8e201a1` tabanındaki 555 kontrole 27 el teması kontrolü eklendi. `f0bf799` sonrasında 47 pit servisi kontrolü eklendi. `2e03767` tabanındaki 629 kontrole 21 yetki ve 12 lastik kontrolü eklendi. `0332968` sonrasında 20 garaj göstergesi kontrolü eklendi. `b49bba2` sonrasında 15 ağ girdisi kontrolü eklendi. `95d6a04` sonrasında devir senaryolarına 11, takım bağlantısına 4 kontrol eklendi. `9889498` ardından servis önerisi için 21 paket ve tahmin, 10 bağlantı ve 10 devir kontrolü eklendi. `2ba4f75` ardından mühendis haritası için 10 kontrol eklendi. `615e8b2` ardından 5 not erişimi ve 3 pit yaklaşımı kontrolü eklendi. `63b3397` sonrasında 35 pit penceresi kontrolü eklendi. `1c59440` sonrasında 27 seri kontrolü eklendi. `bd68997` sonrasında 14 hazırlık ve 2 devir kontrolü eklendi. `858cc2a` sonrasında takım havası ve güncel plan için 35 kontrol eklendi. `817fc8d` sonrasında ortak tabanca için 52 kontrol eklendi. **936/936** sentetik kontrol geçti. Ayrı sahne kontrolü 4 teker yuvası, 10 raf konumu, 2 kriko, kamera, el, lastik ve araç bağlantıları, yakıt ve kanat FBX başlıkları ve ekip arkadaşı prefabı için geçti. `CheckHands.ps1` her iki elde 22 eklem, 6 poz klibi, boş tutuş işaretçisi, 16 bilek ve 1 ön kol parçasını kayıtlı verilerde doğruladı. Gerçek Steam teslimatı ve ekrandaki görüntü açık.

## İki kişilik deneysel durum aktarımı

Normal başlatmada iki koltuklu `pit-duo-05` ve 18 baytlık girdi çalışır. Yeni yolu denemek için aynı test paketinin **iki kopyasına da** başlatma argümanı olarak `-bbb-pit-state` verilir. Odayı yeniden kur. Yalnız bir tarafta bu seçenek varsa standart bağlantı devam eder. İki taraf da seçmişse misafir o anki başlangıç kimliğiyle abone olur. İlk doğrulanmış durum gelene kadar girdi biçimi değişmez.

- Ev sahibi [PitStateFeed](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/PitStateFeed.cs) üzerinden en sık 50 ms arayla 48233 kanalına tam liste yollar. `bbb-state-v2` düzeninde 60 kayıt bulunur. İkinci tabanca varsa 61 kayıt olur. İki oyuncu, gözler, tutuş noktaları, araç gövdesi, teker yuvaları, 14 lastik ve merkez bijonları, krikoların hareketli parçaları, yakıt bidonu ve bağlantısı, normal, yedek ve hasarlı kanatlar ayrı kimlik taşır. Her yeni araç düzeni eşya sürümlerini yeniler.
- [PitLocalView](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/PitLocalView.cs) misafirin bilgisayarında ayrı kamera ve görsel kopyalar kurar. Konum ve yön verisini ev sahibi belirler. Misafirin kendi garaj simülasyonu duraklatılır. Sağ üstte **YEREL** yazısını kontrol et. F9 basılıyken harita ve sayaç görünür. F10 ile yerel görünüm ve JPEG yayını arasında geçiş yapılır. İlk tam kare gelmezse, bir kayıt eksikse veya veri 400 ms eskirse JPEG görünümü kullanılır. Yerel görünüm bildirildiğinde ev sahibi yedek JPEG üretimini yaklaşık saniyede üç kareye düşürür.
- Girdi tek güvenilir kanaldan 40 baytlık sürümlü biçime geçer. [PitAuthority](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/PitAuthority.cs) Steam gönderenini, rolü, oturumu ve artan sırayı denetler. E işleminde gerçek hedefin kimliği ve sürümü yeniden karşılaştırılır. Kabul edilirse normal etkileşim çalışır. Seçim değiştiyse son durumu bekleyip tekrar E’ye bas. Geçiş sonrasında eski paketler kabul edilmez. Standart moda dönmek için argüman olmadan yeniden başlat.
- İki PC’de sırayla argümansız, yalnız misafir seçmiş ve iki taraf da seçmiş durumları dene. Aynı tabancaya uzan, raftan lastik al, tak, krikoyu bırak, R ile sıfırla ve yeniden katıl. F9 sayacını, sahipliği, reddedilen girişleri ve kare sürelerini kaydet.
- İki araçta da F10 ile el konumu, kriko kolu, bijon dönüşü, kanat rengi, dolum ve ekip arkadaşı pozunu karşılaştır. F8 sonrasında kamera, yerel eşyalar ve HUD eski durumuna dönmeli. Yerel HUD sadeleştirilmiş. Parmak animasyonları, yağ ve köpük, istasyonlar ve bütün işlem bildirimleri çoğaltılmıyor. Yerel kamera sahibi de hareket için ev sahibinden poz bekliyor. Yüksek gecikmede nişan veya E eski hedefe denk gelebilir. Kamera yedeği komut biçimini sıfırlamaz. Tam geri dönüş için iki cihazı da argümansız yeniden başlat.

## Tek kişilik kabul turu

- Tek Kişilik Yarış → Kuru → Yarışı Başlat. W gaz, S fren, A/D yön, boşluk sert fren, Tab otomatik mühendis bilgisi. Piti bilerek kaçır. Servis olmadan finiş çizgisini geçersen ek tur gelmeli.
- Sağ şeritte en fazla 100 km/sa ile gir. Kutuyu geç, S ile düzelt ve boşlukla dur. Lastik aşınması en az %75, yakıt %60 altı ve hasarlı kanatlar için garajdaki iş listesini karşılaştır. R servisi tekrarlar. Eksik işte sürüş başlamamalı.
- Araç çıkışından sonra kokpite dön. Servis süresi yarışa eklenir ve rakipler bu süre kadar ilerler. W ile devam et. Finişten önce Esc ile ayrılırsan puan verilmemeli. Garajda Esc menüsünden Yarıştan Ayrıl seçeneğini ayrıca dene.
- Değişken havada ilk turun 1050. metresinde yağmur başlamalı. Tab ile şematik pistte kendi işaretini, üç botu, sektör ve pit girişini kontrol et. İkinci turda 392–440 m soldan, 784–832 m sağdan su birikintisini dene. Aynı hızda kuru çizgiyle karşılaştır.
- Finişte Enter ile dön. Kuru yarış +2, yağmur +3, değişken hava +4 puan verir. Nane 2, Kiraz 5, Leylak 9 puanda açılır. Yeniden açılışta seçimleri ve pit rekorunu doğrula. Kayıt alanı `bbb.solo.v1.`. Klasik dört lastik rekoru ayrı kalmalı.

## Dört oyuncuya geçiş sırası

1. [SteamPit](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/SteamPit.cs) varsayılan ikili modda tek eşle çalışır. Protokol `pit-duo-05`, giriş ve JPEG kanalı 48231, isteğe bağlı bas-konuş 48232. İki kişide yerel görüntülemeyi doğrula.
2. [PitCrewRoom](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/PitCrewRoom.cs) koltuk yetkilerini tutar ve yukarıdaki deneysel moda bağlıdır. Sıradaki iş dört PC'de canlı doğrulamadır.
3. İki cihazda sahipliği doğruladıktan sonra eksik servis nesnelerini ve olayları ekle. Bijon, kriko, kanat ve yakıt sonuçlarını ayrı onayla. Yumuşatılan kamera konumunu yerel girdi tahmini ve ev sahibi düzeltmesiyle karşılaştır. Yeniden bağlanana tam yarış ve servis geçmişi gönder.
4. Pilotun yarış saatini, mühendis telemetrisini ve iki mekanikerin ortak servis listesini karşılaştır. Dört kişiyle gecikme, bant genişliği, kare süresi ve boşta beklemeyi ölçmeden altı kişiye geçme.
