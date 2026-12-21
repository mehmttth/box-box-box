# BOX BOX BOX! • AGY görsel denemesi

AGY.html çevrimdışı açılır. FPS elleri sekmesinden Oynat düğmesini kullan veya zaman çubuğunu sürükle. Blender ışıkları için Pit.png ve Garage.png dosyalarına bak.

## Unity için model seçimi

Pit-AGY.fbx aracı ve garajı birlikte içerir. V2-AGY.fbx aynı aracı ayrı kullanmak içindir. Sahneye ikisini birlikte eklemek aracı çoğaltır. Blender kaynaklarında nesneler ayrı düzenlenebilir. FBX sürümünde sabit parçalardan bazıları birleştirilmiştir.

V2_Group altında Wheel_LF, Wheel_RF, Wheel_LR ve Wheel_RR ayrı teker kökleridir. Raf yuvaları Tyre_Slot_01–10, kriko parçaları LiftArm ve Saddle, tabanca parçaları Trigger ve Socket adlarını taşır.

FPS-AGY.fbx içinde tek hareket dizisi var. Blender zaman çizgisi 30 kare/sn, 1–96 kare. 1–12 bekleme, 13–28 uzanma, 29–39 kavrama, 40–55 bırakma, 56–71 alet tutuşu, 72–83 tetik, 84–96 başlangıca dönüş. Unity içe aktarımında ilk kare 0 görünürse bu numaralardan 1 çıkar. Bu bir el pozu denemesidir. Eşya eşleştirmesi ve oyun girdileri yok. Tam boy ekip modelleri statiktir.

Ölçek ve hareketli parçalar Blender FBX geri aktarımıyla kontrol edildi. Unity'de aydınlatma, materyal görünümü, çarpıştırıcılar ve animasyon klipleri henüz doğrulanmadı.
