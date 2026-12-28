# BOX BOX BOX! · Devam notu

Unity 6000.7.1f1 projesi [Unity/BoxBoxBox](../Unity/BoxBoxBox) altında. Başlangıç sahnesi [PitGarage](../Unity/BoxBoxBox/Assets/_Project/Scenes/PitGarage.unity). Güncel çalışmalar yerel `hive/faz5-20261227` dalında, taban `2a08d87`. İlk kontrol için `git status -sb` ve `git log -6 --oneline` kullan.

**Şu an üç ayrı akış var.** Garajda antrenman, bir arkadaşla iki mekanikerlik servis ve tek kişilik kokpit yarışı. Yarış sırasında oyuncu kendi servisini yapıyor. İki mekanikerle yarışa veya dört kişilik takıma geçiş henüz yok.

## Kapsam ve kanıt

| Dilim | Kaynaktaki durum | Kapanış için gereken |
| --- | --- | --- |
| 4 · Garaj | Elle veya rastgele iş listesi, tek araç, üç araç, sonsuz seri, ısıtıcı, ölçüm, teşhis, ortak hava, arıza ve sonuçlar | Arka arkaya farklı araçlarda erişim, tutuş, uyarılar ve geri kazanım. İki insanın ortak iş akışı |
| 5 · Lobi · `1ee9b55`, `25c2d29` | Steam arkadaş odası, davet, iki koltuk, misafir onayı, ev sahibi başlatma, ayrılma, sürüm denetimi | İki PC testi, kopma ve yeniden katılma, gecikme ölçümü. Fizik ve kamera ev sahibinde |
| 6 · Yarış · `110b2fa` | Kokpitte perspektif çizimi, üç bot, üç tur, araç durumu, otomatik mühendis paneli, manuel park, tek servis, tekrar sürüş | Sürüş hissi, tüm ekran oranları ve pit geçişi. Üç boyutlu yarış pisti, ayrı mühendis koltuğu, pilot değişimi, 5–8 dakika ve ekip yarışı açık |
| 7 · İlerleme · `1c1e178` | Kuru veya yağmur, tutuş ve hız farkı, puan, beş kokpit rengi, son ve en iyi pit süresi | Kayıt ve denge kontrolü. Kıyafet, ekipman geliştirme, yerleşim, farklı pistler, dinamik hava ve takım ekonomisi açık |

Bu turda yalnız statik inceleme ve Roslyn ile Editör ve Windows Player tanımlarına göre C# derlemesi yapıldı. Son durumda iki derlemede de 54 kaynak dosyası var. Unity içe aktarımı, Play Mode, paket üretimi, Steam, ses ve mikrofon testleri yapılmadı.

Önceki `1dcd679` raporunda 70/70 çevrimdışı co-op, 49/49 sentetik ses, 152/152 garaj ve 183/183 ek ön teker kontrolü var. Bunlar eski sürüme ait. Eski genel bot senaryosunda ayrıca 90 geçen, 40 başarısız ve 2 atlanan kontrol bildirildi. `2a08d87` görünmez iç bariyer değişikliği de iki oyuncu ile doğrulanmalı.

## Önce iki bilgisayarda lobi

1. Yeni test paketi için ayrı onayla tek Windows Steam test derlemesi üret. Giriş noktası `BoxBoxBox.EditorTools.BBBBuild.BuildSteamTest`. Mevcut çıktıları koru. Yeni klasör ve ZIP adında commit kullan. AppID 480 test dosyasını, commit'i, paket hash'ini ve build GUID'ini kaydet. İki Steam arkadaşına **aynı tam paketi** ver. Ayrı ayrı derlenen aynı kaynak farklı `Application.buildGUID` üretebilir. Eski `1dcd679` ZIP'i ve standart `Win-2a08d87` bu kodu içermez.
2. İki ayrı hesap ve PC ile Multiplayer → Oda Kur → Arkadaş Davet Et. Arkadaş listesinden Katıl, Steam daveti ve kapalı oyunda `+connect_lobby` yollarını ayrı dene. İsimler ve 1/2 → 2/2 değişimi görünmeli. Misafir hazır olmadan servis başlamamalı.
3. Hazırım → Hazırlığı Geri Al → tekrar Hazırım. Gecikmiş ilk başlangıç yeni onayı kullanmamalı. Yalnız ev sahibi Servisi Başlat ile klasik iki piti açabilmeli. Oda arama ve katılmayı iptal edip hemen tekrar dene. Eski istek yeni odayı değiştirmemeli.
4. Aynı tabancayı eşzamanlı almayı, iki krikoyu, dört tekeri, kanadı ve yakıtı dene. İki ekranda sahiplik ve sonuç tutarlı kalmalı. Açık pit aralıklarında yürümeyi, atılan lastik ve krikonun içeride kalmasını, dış sınır ve beton blokları kontrol et. Tekrar katıldıktan sonra yinele.
5. Misafir F8 ile çıkınca ev sahibi beklemeye dönmeli. Tekrar katılım yeni hazır onayı gerektirir. Ev sahibi ayrılınca misafir menüye dönmeli. Trafik 20 saniye kesilirse oda kapanır, yeni oturum gerekir. Kaldığı yerden geri yükleme yapılmıyor. Farklı protokol veya build ile bağlantı öncesi sürüm uyarısını kontrol et.
6. Sorun olursa rol, iki build kimliği, tekrar adımları ve logları kaydet. Bu turdaki test planı sessiz. Ses ve mikrofon için kullanıcıların ayrı izni gerekir.

## Tek kişilik kabul turu

- Tek Kişilik Yarış → Kuru → Yarışı Başlat. W gaz, S fren, A/D yön, boşluk sert fren, Tab otomatik mühendis bilgisi. Piti bilerek kaçır. Servis olmadan finiş çizgisini geçersen ek tur gelmeli.
- Sağ şeritte en fazla 100 km/sa ile gir. Kutuyu geç, S ile düzelt ve boşlukla dur. Lastik aşınması en az %75, yakıt %60 altı ve hasarlı kanatlar için garajdaki iş listesini karşılaştır. R servisi tekrarlar. Eksik işte sürüş başlamamalı.
- Araç çıkışından sonra kokpite dön. Servis süresi yarışa eklenir ve rakipler bu süre kadar ilerler. W ile devam et. Finişten önce Esc ile ayrılırsan puan verilmemeli. Garajda Esc menüsünden Yarıştan Ayrıl seçeneğini ayrıca dene.
- Finişte Enter ile dön. Kuru yarış +2, yağmur +3 puan verir. Nane 2, Kiraz 5, Leylak 9 puanda açılır. Yeniden açılışta seçimleri ve pit rekorunu doğrula. Kayıt alanı `bbb.solo.v1.`. Klasik dört lastik rekoru ayrı kalmalı.

## Dört oyuncuya geçiş sırası

1. [SteamPit](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/SteamPit.cs) şu an tek eşe göre çalışıyor. Protokol `pit-duo-05`, giriş ve JPEG kanalı 48231, isteğe bağlı bas-konuş 48232. [CoopRig](../Unity/BoxBoxBox/Assets/_Project/Scripts/Runtime/Game/CoopRig.cs) tek misafir oluşturuyor. Her ek oyuncuya ayrı 800×450 video üretmek yerine iki kişide yerel görüntülemeyi doğrula.
2. Bağlantıyı kişi başına kimlik, koltuk, rol, hazır durumu, komut sırası ve son alınan paketle temsil et. Oturum, yarış ve servis durumlarını kameradan ayır. Host nesnelerin ve çakışan etkileşimlerin son kararını versin.
3. Önce tek tabancanın ve bir lastiğin sahipliğini iki bilgisayar arasında sabit nesne kimliğiyle çoğalt. Alma, bırakma, bijon ve kriko değişimleri güvenilir ve tekrar işlendiğinde etkisiz olmalı. Konum ve hız için sıralı durum paketleri, istemcide yumuşatma ve düzeltme kullan. Yeniden katılana tam durum gönder.
4. Aynı testi iki yerel kamerayla geçince pilot, mühendis ve iki mekaniker ekle. Yarış saatini host yönetsin. Mühendis telemetriyi alsın, mekanikerler ortak servis listesini işlesin. Dört kişiyle gecikme, bant genişliği, kare süresi ve boşta beklemeyi ölçmeden altı kişiye geçme.
