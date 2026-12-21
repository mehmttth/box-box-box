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

## Oyunu nereye götürmek istiyoruz?

Hedefimiz 5–8 dakikalık yarışlar. Pilot botlarla yarışırken ekip bir sonraki pit stopu hazırlayacak. Pilot pit girişini kaçırabilecek, erken durabilecek ve isterse pit sırasında bir mekanikerle yer değiştirebilecek. Mühendis monitörlerden yarışı izleyecek ve telsizle pilotu yönlendirecek.

| Aşama | Neyi deneyeceğiz? | Oyun testinde neye bakacağız? |
| --- | --- | --- |
| 1. Pit hissi | El animasyonları, kriko hizalama, kanat taşıma ve alet geri bildirimi | İlk kez oynayan biri yardım almadan iki aracı gönderebiliyor mu? |
| 2. Fizik ve iş bölümü | Bijon tabancasının ısınması, lastik dengesi, havada yakalama ve yağda kayma | Bir hata olduğunda ekip arkadaşının yardımı işe yarıyor mu? |
| 3. Birlikte oynama | Ortak garaj, eşya devri, düşen arkadaşını kaldırma ve sesli iletişim | İki oyuncu aynı parçaya uzandığında ikisi de aynı sonucu görüyor mu? |
| 4. Yarış | Kokpitten sürüş, botlar, mühendis ekranı, telsiz ve manuel pit girişi | Araç pistteyken pit ekibinin de karar vereceği işler var mı? |
| 5. Garaj düzeni | Lastik ısıtıcılarını, rafları ve aletleri yarıştan önce yerleştirme | Farklı ekipler kendi çalışma düzenlerini kurabiliyor mu? |

Bu aşamalar oyun testlerine göre değişebilir. Çok oyunculu mod ve pilot sürüşü henüz oynanabilir sürümde yer almıyor.

## Depo düzeni

| Klasör | İçerik |
| --- | --- |
| [Unity/BoxBoxBox](Unity/BoxBoxBox) | Unity projesi, sahne, prefab ve C# kodları |
| [Unity/Tools](Unity/Tools) | Blender dışa aktarma ve Windows test araçları |
| [Assets](Assets) | Blender kaynakları, model paketleri ve yerel 3B galeriler |
| [Dokumanlar](Dokumanlar) | [Oyun tasarımı](Dokumanlar/GDD.md) ve [mekanik deneyleri](Dokumanlar/ekstra-mekanikler.md) |
| [Gorseller](Gorseller) | Ekip ve garaj konseptleri |

Modelleri incelemek için klonladıktan sonra [158 modellik galeriyi](Assets/Props/Galeri-158.html) yerel tarayıcıda açabilirsin. Unity'deki bir dosyayı taşırken beraberindeki `.meta` dosyasını da koru. Editör önbelleği, test kayıtları ve Windows build'leri yerel kalır.

