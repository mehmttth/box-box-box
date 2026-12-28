# BOX BOX BOX! · Devam notu

Unity 6000.7.1f1 projesi [Unity/BoxBoxBox](../Unity/BoxBoxBox) altında. Başlangıç sahnesi [PitGarage](../Unity/BoxBoxBox/Assets/_Project/Scenes/PitGarage.unity). Güncel çalışmalar yerel `hive/faz5-20261227` dalında, taban `2a08d87`. İlk kontrol için `git status -sb` ve `git log -12 --oneline` kullan.

**Şu an üç ayrı akış var.** Garajda antrenman, bir arkadaşla iki mekanikerlik servis ve tek kişilik kokpit yarışı. Yarış sırasında oyuncu kendi servisini yapıyor. İki mekanikerle yarışa veya dört kişilik takıma geçiş henüz yok.

## Kapsam ve kanıt

| Dilim | Kaynaktaki durum | Kapanış için gereken |
| --- | --- | --- |
| 4 · Garaj | Elle veya rastgele iş listesi, tek araç, üç araç, sonsuz seri, ısıtıcı, ölçüm, teşhis, ortak hava, arıza ve sonuçlar | Arka arkaya farklı araçlarda erişim, tutuş, uyarılar ve geri kazanım. İki insanın ortak iş akışı |
| 5 · Lobi · `1ee9b55`, `25c2d29` | Steam arkadaş odası, davet, iki koltuk, misafir onayı, ev sahibi başlatma, ayrılma, sürüm denetimi | İki PC testi, kopma ve yeniden katılma, gecikme ölçümü. Fizik ve kamera ev sahibinde |
| 6 · Yarış · `110b2fa` | Kokpitte perspektif çizimi, üç bot, üç tur, araç durumu, otomatik mühendis paneli, manuel park, tek servis, tekrar sürüş | Sürüş hissi, tüm ekran oranları ve pit geçişi. Üç boyutlu yarış pisti, ayrı mühendis koltuğu, pilot değişimi, 5–8 dakika ve ekip yarışı açık |
| 7 · İlerleme · `1c1e178` | Kuru veya yağmur, tutuş ve hız farkı, puan, beş kokpit rengi, son ve en iyi pit süresi | Kayıt ve denge kontrolü. Kıyafet, ekipman geliştirme, yerleşim, farklı pistler, dinamik hava ve takım ekonomisi açık |

Son ağ çalışmasında statik inceleme, doğrudan C# testleri ve Roslyn ile Editör ve Windows Player tanımlarına göre derleme yapıldı. İki derlemede de 58 çalışma zamanı kaynak dosyası var. Unity içe aktarımı, Play Mode, paket üretimi, Steam, ses ve mikrofon testleri yapılmadı.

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
```

| Kontrol grubu | Geçen | Kapsam |
| --- | ---: | --- |
| Lobi | 23 | 45 saniye bekleme, üye verisi okuma aralığı, hazır olma ve iptal, yayın hatası, başlangıç, ilk paketten önceki bekleme, 20 saniyelik oyun bağlantısı sınırı, yeniden katılma ve abonelik |
| Durum paketi | 26 | Gönderen, oturum kimliği, sıra, bütünlük, geçersiz koordinatlar, hatalı kayıtta eski durumun korunması ve tam yenileme |
| Yetki ve komut | 32 | Dört sanal katılımcı, rol ve koltuk kuralları, kişi başına sıra, eşzamanlı istek, tekrar, yeni araç, standart biçimden geçiş ve E tuşunun sonraki karede bir kez tüketilmesi |

Bu toplam 81 kontrolde ağ yerine doğrudan bellek kullanıldı. Steam çağrılarının gerçekten teslim edilmesi ve sahnedeki fizik ayrıca kontrol edilmeli. Kaynak adımları sırasıyla `55f3338`, `1c86dc3`, `af3421f`, `f8de46d`.

## İki kişilik deneysel durum aktarımı

Normal başlatmada iki koltuklu `pit-duo-05` ve 18 baytlık girdi çalışır. Yeni yolu denemek için aynı test paketinin **iki kopyasına da** başlatma argümanı olarak `-bbb-pit-state` verilir. Odayı yeniden kur. Yalnız bir tarafta bu seçenek varsa standart bağlantı devam eder. İki taraf da seçmişse misafir o anki başlangıç kimliğiyle abone olur. İlk doğrulanmış durum gelene kadar girdi biçimi değişmez.

- Ev sahibi [PitStateFeed](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/PitStateFeed.cs) üzerinden yaklaşık 80 ms arayla 48233 kanalına tam nesne listesi yollar. Kimlikler tabancalar için 1–2, krikolar için 10’dan, oyuncular için 20’den, lastikler için 100’den başlar. Lastik kimliği ilk oluşum sırasını izler. Yeni araç düzeni eski eşyanın sürümünü geçersiz kılar.
- Misafir F9’a basılı tutunca yerel durum haritasını görür. Kendi konumu camgöbeği, arkadaşı beyaz, aletler turuncu, lastikler yeşil, anlık hedef sarı görünür. Sayaç ilerlemeli. Harita sadece teşhis içindir. Asıl görüntü hâlâ JPEG akışıdır.
- Girdi tek güvenilir kanaldan 40 baytlık sürümlü biçime geçer. [PitAuthority](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/PitAuthority.cs) Steam gönderenini, rolü, oturumu ve artan sırayı denetler. E işleminde gerçek hedefin kimliği ve sürümü yeniden karşılaştırılır. Kabul edilirse normal etkileşim çalışır. Seçim değiştiyse son durumu bekleyip tekrar E’ye bas. Geçiş sonrasında eski paketler kabul edilmez. Standart moda dönmek için argüman olmadan yeniden başlat.
- İki PC’de sırayla argümansız, yalnız misafir seçmiş ve iki taraf da seçmiş durumları dene. Aynı tabancaya uzan, raftan lastik al, tak, krikoyu bırak, R ile sıfırla ve yeniden katıl. F9 sayacını, sahipliği, reddedilen girişleri ve kare sürelerini kaydet.
- Kapsam oyuncu konumları, tabanca, kriko ve lastiklerdir. Kanatlar, yakıt bağlantısı, bütün istasyonlar, araç yarışı, animasyonlar ve her etkileşimin sonucuna özgü onay mesajları henüz bu kanalda yok. Hızlı hedef değişiminde veya paket kaybında bir E isteği eski hedef nedeniyle düşebilir. Bu yüzden seçenek varsayılan olarak kapalıdır.

## Tek kişilik kabul turu

- Tek Kişilik Yarış → Kuru → Yarışı Başlat. W gaz, S fren, A/D yön, boşluk sert fren, Tab otomatik mühendis bilgisi. Piti bilerek kaçır. Servis olmadan finiş çizgisini geçersen ek tur gelmeli.
- Sağ şeritte en fazla 100 km/sa ile gir. Kutuyu geç, S ile düzelt ve boşlukla dur. Lastik aşınması en az %75, yakıt %60 altı ve hasarlı kanatlar için garajdaki iş listesini karşılaştır. R servisi tekrarlar. Eksik işte sürüş başlamamalı.
- Araç çıkışından sonra kokpite dön. Servis süresi yarışa eklenir ve rakipler bu süre kadar ilerler. W ile devam et. Finişten önce Esc ile ayrılırsan puan verilmemeli. Garajda Esc menüsünden Yarıştan Ayrıl seçeneğini ayrıca dene.
- Finişte Enter ile dön. Kuru yarış +2, yağmur +3 puan verir. Nane 2, Kiraz 5, Leylak 9 puanda açılır. Yeniden açılışta seçimleri ve pit rekorunu doğrula. Kayıt alanı `bbb.solo.v1.`. Klasik dört lastik rekoru ayrı kalmalı.

## Dört oyuncuya geçiş sırası

1. [SteamPit](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/SteamPit.cs) şu an tek eşe göre çalışıyor. Protokol `pit-duo-05`, giriş ve JPEG kanalı 48231, isteğe bağlı bas-konuş 48232. [CoopRig](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/CoopRig.cs) tek misafir oluşturuyor. Her ek oyuncuya ayrı 800×450 video üretmek yerine iki kişide yerel görüntülemeyi doğrula.
2. Kişi başına kimlik, koltuk, rol, hazır durumu ve sıra denetimi deneysel yolda var. Steam tarafındaki tek misafir, tek kamera, tek kumanda ve tek bağlantı sayacını ayrı oyuncu bağlantılarına böl. Pilot ve mühendis için bağımsız komutları tanımla. Rol tablosu tek başına bu rolleri oynatmaz.
3. İki cihazda sahipliği doğruladıktan sonra eksik servis nesnelerini ve olayları ekle. Bijon, kriko, kanat ve yakıt sonuçlarını ayrı onayla. Yerel 3B çizim için hız, ara kareler ve düzeltme ekle. Yeni bağlantıya tüm servis ve yarış durumunu gönder.
4. Aynı testi iki yerel kamerayla geçince pilot, mühendis ve iki mekaniker ekle. Yarış saatini host yönetsin. Mühendis telemetriyi alsın, mekanikerler ortak servis listesini işlesin. Dört kişiyle gecikme, bant genişliği, kare süresi ve boşta beklemeyi ölçmeden altı kişiye geçme.
