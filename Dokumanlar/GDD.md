# BOX BOX BOX! | Oyun tasarım belgesi

**v0.1 · 19 Aralık 2026 · Konsept aşaması**  
PC • 4–6 kişilik çevrimiçi takım oyunu • Birinci şahıs • Klavye ve fare • 5–8 dakika

Bir pilot botların arasından sıyrılmaya çalışırken mühendis ve mekanikerler onu yarışta tutar. Takımın hedefi yarışı olabildiğince önde bitirmek. Komedi oyuncuların verdiği kararlardan doğar. Garajdan iki lastikle çıkmak bir sefer kazandırır ama pilot çizgiyi kaçırınca yön değiştirmek zorlaşır.

## 01 / Yarış boyunca

| Rol | Oyuncunun işi | Gördükleri |
|---|---|---|
| 1 pilot | Hız ve viraj almaya dayalı arcade sürüş, aracı koruma ve elle park | Kokpit, motor sıcaklığı, lastik durumu, hasar ve kontrol ipuçları |
| 1 mühendis | Pilotla telsizden haberleşme, yaklaşan ihtiyacı ekibe bildirme | Koltuktan serbest bakış, pist haritası, araç ve hava bilgileri |
| 2–4 mekaniker | Lastik hazırlama, parça değişimi ve birbirine yardım | Garajdan pit yoluna kesintisiz görüş, yakındaki araçlar ve ekip arkadaşları |

Pilot agresif viraj alırsa ekip lastik hazırlığını öne çeker. Bariyere temas ederse yedek kanat gerekebilir. Garajda devrilen bir bidon zemini kayganlaştırabilir. İlk denemede bu olayların sıklığına ve boş bekleme süresine bakılacak.

**Pilot değişimi.** İstekli mekaniker pilota haber verir. İkisi anlaşırsa araç pitte durduğunda yer değiştirirler. Eski pilot mekaniker olur. Mühendis onayı veya zorunlu rotasyon yoktur.

## 02 / Pit alanı

Garajın önü açık kalır. Mekanikerler dışarı çıkabilir, geçen araçları görebilir ve pistin pit alanına yakın bölümüne girebilir. Uzaklaşma sınırı oyunda denenecek. Geniş bir orta geçiş, iki eli dolu oyunculara alan bırakır.

1. Jantlı lastikleri raftan al, havalarını ayarla, ısıt. Hasar varsa yedek parçayı hazırla.
2. Pilot kendi frenler. Erken durursa ekip ona yaklaşır. Erişemeyecekleri kadar ileri giderse pilotun konumunu düzeltmesi gerekir.
3. Krikoyla aracı kaldır. Tabancayı bir elle tetikten, diğer elle gövdeden tutarak tek merkezi bijonu sök.
4. Tabancayı bırak veya bir arkadaşından yardım al. Eski lastiği çıkar, yenisini yerleştir, bijonu sık. Gerekirse kanadı değiştir.
5. Aracı indir. Bir tekerlek eksikse araç ilerleyemez. Eski lastiği değiştirmeden yarışa dönmek serbesttir.

## 03 / Taşıma ve paslaşma

| Durum | Kural |
|---|---|
| Tek lastik | İki elle taşınır. Oyuncu lastiği fırlatabilir veya yerine takabilir. |
| İki lastik | Fırlatma ve montaj kapanır. Sol tıkla üstteki lastiği bırak, sonra boş yuvaya bakıp E ile kalan lastiği tak. |
| Havada eşya | Yeterli eli boş olan oyuncu eşyaya bakıp E ile yakalamayı dener. Kaçırırsa eşya fiziksel yoluna devam eder. |
| Ağırlık | Aynı kuvvetle atılan ağır parça daha kısa gider. Darbenin etkisi kütleye ve çarpma hızına bağlıdır. |
| Denge | En önemli etken lastik sayısıdır. Hızın etkisi için ilk deneme yaklaşık %20. Dönüşler, ani duruş ve darbeler istifi sallar. |

**Denenecek eşik.** En fazla iki lastik taşınır. Tek lastik sabit kalır. İkinci lastik görüşü kısıtlar ve dengeyi korumayı gerektirir. Devrilince lastikler ayrı ayrı yuvarlanır. Oyuncu hız ile görüş arasında seçim yapar.

## 04 / Kontrol taslağı

| Girdi | Davranış |
|---|---|
| WASD, fare, Shift, Space, Ctrl | Hareket, bakış, koşma, zıplama, eğilme |
| E | Hedefe göre al, yerleştir, yakala, yardım et veya istasyonu kullan |
| Sol tık | Boş elle it. Alet varsa kullan. Fırlatılabilir eşya varsa basılı tut ve bırak. |
| Sağ tık / G | Atışı iptal et / eşyayı bırak |
| V | Mühendis ve pilot arasında telsiz |

Ekranda yalnızca seçili hedefin komutu görünür. E basılıyken hedef sabit kalır. Örneğin bijon işlemi sırasında araya giren arkadaş etkileşimi değiştirmez. Fırlatma tuşu ve yakalama zamanlaması henüz test edilmedi.

## 05 / Fizik ve görsel dil

Normal hareket kontrollüdür. Sert darbede karakter kısa süreliğine fizik etkisiyle düşer. Arkadaşı kaldırırsa daha erken işe döner. Oyuncular birbirlerini itebilir, tutup fırlatamaz. Kamera takla sırasında başın tüm dönüşünü izlemez.

Yağda kayma, hava tabancasıyla havalanma, yangın söndürücünün geri tepmesi ve kaska lastik geçirme fizik denemeleri arasındadır. Düşüp toparlanma süresi kısa tutulmalı.

İri kasklar, koyu vizörler, kısa bacaklar ve renkli tulumlar uzaktan ekip arkadaşlarını ayırt etmeyi kolaylaştırır. Yakından en çok eldivenler, aletler ve kauçuk yüzeyler görünür. Paftalar modelleme için konsept referansıdır. Ölçek ve erişim mesafeleri oyun içinde doğrulanacak.

[Karakter paftası](../Gorseller/01-Ekip.png) · [Garaj paftası](../Gorseller/02-Garaj.png)

## 06 / İlk testte cevap aranacak sorular

- Bir lastiği arkadaşına atmak ile iki lastiği yürüyerek götürmek farklı durumlarda avantaj sağlıyor mu?
- Pilot çizgiyi kaçırdığında ekip araca ulaşabiliyor mu? Zemindeki eşyalar E ile yakalamayı engelliyor mu?
- Dört mekaniker varken herkesin işi var mı? Mühendisin uyarıları pilotun kararlarını değiştiriyor mu?
- Eksik tekerlek aracı durduruyor mu? Dört tekerleği takılı araç eski lastikle çıkabiliyor mu?

**Kapsam** — Bu belge hedef oyunu anlatıyor. Unity prototipinde garaj, iki mekanikerlik Steam denemesi ve tek kişilik yarış ayrı modlar. Yakınlık sesi için bas-konuş kodu var. Yatırımlar ve mağaza yayını ileride değerlendirilecek. Boost sistemi yok. [Uygulama ve test durumu](Devam.md)

**Pafta notu.** Karakterlerin kapalı vizörleri ve oranları için ekip paftasını esas alın. Garaj paftası istasyonların yerleşimini gösterir. Ön bariyer boyunca piste çıkış için bir geçiş bırakın.
