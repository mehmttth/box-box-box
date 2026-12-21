# BOX BOX BOX! · Bijon tabancası

Ana referans Gorseller/UI/AGY-HUD/01-bijon-sokme-halkasi.jpg. Görünen gövde, arka kapak, dört alyan vida ve lokma başı referans alındı. Tek açıdan görünmeyen sap, tetik ve hava girişi için diğer yan görünüşlerden yararlanıldı. Ölçek tahminidir.

Blender 4.5.4 LTS kaynağında 31 düzenlenebilir parça var. Uzunluk 384 mm, genişlik 118 mm, yükseklik 282 mm. Model 3.868 üçgen ve sekiz malzeme kullanıyor. Yön Blender’da +Y, GLB’de -Z. Ana pivot sağ avuçta.

- Body ana gövdedir. Socket ve Trigger ayrı hareket ettirilebilir.
- Grip_R ve Grip_L el yerleşimleri, Socket_Tip çalışma noktası, Air_Hose hava bağlantısıdır.
- GLB ve FBX Blender’da yeniden açıldı. Mesh ve ölçek denetim sonuçları geometry_audit.json içinde.
- UE5 içe aktarımı, çarpışma sınırları ve son karakter rig’i ayrıca test edilmeli.

Source/build_wheelgun.py aynı klasördeki modeli ve renderları yeniden üretir. Kaynağı elle değiştirdiysen betiği ayrı bir klasörde çalıştır.
