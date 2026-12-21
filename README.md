# BOX BOX BOX!

Pilot son virajda, ön kanat kırık. Mühendis telsizden pit çağrısı yapıyor. Garajda birinin yeni kanadı bulması, diğerinin de elindeki üç lastiği düşürmeden yolu açması lazım.

**BOX BOX BOX!** üç kişilik bir ekibin Unity ile geliştirdiği, birinci şahıs bakış açılı pit stop oyunu. Şu an tek oyunculu bir mekaniker prototipi var. Hedefimiz aynı yarışı pilot, mühendis ve pit ekibi olarak **4–6 kişiyle** oynamak.

![Pit garajının Blender önizlemesi](Assets/AGY-Pit/Pit.png)

*Garajın Blender önizlemesi. Oyun içindeki yerleşim geliştirme sırasında değişebilir.*

## Şu an ne oynanıyor?

Bir antrenman iki araçtan oluşuyor.

1. **Lastik servisi.** Krikoları yerleştir, aracı kaldır ve bijon tabancasıyla tekerleri sök. Yeni lastikleri takıp sık, ardından aracı indir. En iyi süreye girmek için dört lastiği de değiştirmen gerekiyor.
2. **Hasar ve yakıt.** İkinci araç hasarlı ön kanatla geliyor. Kanadı değiştir ve yakıt ikmalini tamamla. İlk araçtan sonra aletleri nerede bıraktığın şimdi önem kazanıyor.

İlk denemede tek lastik taşı. Sonra birkaçını üst üste alıp aynı dönüşü yapmayı dene. Taşıma hızından kazandığın süreyi dengeyi korurken geri verebilirsin.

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
| E | Hedefteki parçayı veya aleti al, etkileşime gir |
| Sol tık | Aleti kullan, lastiği tak veya bırak |
| Q basılı tutup bırak | Tek lastiği veya bijon tabancasını fırlat |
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
- Pilot ile mühendis arasında telsiz olacak. Garajdaki yakınlık bazlı sesli sohbeti ekip testlerinden sonra değerlendireceğiz.
- Büyük kasklı, stilize düşük poligonlu karakterler ve kolay ayırt edilen aletler kullanacağız. Bir parçanın takılı mı, gevşek mi olduğunu hareketinden ve sesinden de anlayabilmeliyiz.

## Geliştirme sırası

Aşağıdaki liste ekip için çalışma planımız. Bir aşamayı tamamlamadan önce sağ sütundaki durumu oyunda deneyeceğiz.

| Sıra | Yapılacak iş | Tamamlanma ölçütü |
| --- | --- | --- |
| 1 · Şimdiki odak | İki pitlik antrenmanda el animasyonları, kriko hizalama, bijon geri bildirimi ve kanat taşıma | Yeni bir oyuncu dışarıdan yardım almadan iki aracı da gönderir. İkinci pitte yakıt ve kanat işlerini iki sırayla da tamamlayabilir. |
| 2 · Fizik | Tabanca ısınması, istif dengesi ve yağ sızıntısını tek tek dene | Her denemede pit süresini ve oyuncunun boşta kaldığı zamanı kaydet. Hata sonrası oyuncunun nasıl toparlandığını gözle. |
| 3 · Ortak garaj | İki mekanikerle ağ üzerinden aynı araca servis ver. Sonra eşya paslaşma ve yardımlaşmayı ekle. | İki kişi aynı aleti aldığında tek kişide kalır. Tekerin, bijonun ve krikonun durumu iki ekranda da aynıdır. |
| 4 · Tam yarış | Kokpit sürüşü, botlar, mühendis ekranı, telsiz, manuel pit girişi ve pilot değişimini bağla | Dört kişi starttan finişe bir yarış tamamlar. Pit çizgisini kaçırmak veya pilot değiştirmek yarışı kilitlemez. |
| 5 · Garaj ve tekrar oynanabilirlik | Garaj yerleşimini ve farklı servis ihtiyaçlarını 4 ve 6 kişilik ekiplerle dene | İki farklı yerleşimi aynı yarışta karşılaştır. Araç pistteyken her rolün ne yaptığına ve ne kadar beklediğine bak. |

İlk hedef Windows PC. Steam dağıtımını, garaj yatırımlarını ve kalıcı ilerlemeyi temel yarış döngüsünü ekiple oynadıktan sonra ele alacağız. Bu bölüm planladığımız oyunu anlatıyor. Bugün denenebilen kısmı yukarıdaki iki araçlık antrenmanla sınırlı.


## Depo düzeni

| Klasör | İçerik |
| --- | --- |
| [Unity/BoxBoxBox](Unity/BoxBoxBox) | Unity projesi, sahne, prefab ve C# kodları |
| [Unity/Tools](Unity/Tools) | Blender dışa aktarma ve Windows test araçları |
| [Assets](Assets) | Blender kaynakları, model paketleri ve yerel 3B galeriler |
| [Dokumanlar](Dokumanlar) | [Oyun tasarımı](Dokumanlar/GDD.md) ve [mekanik deneyleri](Dokumanlar/ekstra-mekanikler.md) |
| [Gorseller](Gorseller) | Ekip ve garaj konseptleri |

Modelleri incelemek için klonladıktan sonra [158 modellik galeriyi](Assets/Props/Galeri-158.html) yerel tarayıcıda açabilirsin. Unity'deki bir dosyayı taşırken beraberindeki `.meta` dosyasını da koru. Editör önbelleği, test kayıtları ve Windows build'leri yerel kalır.

