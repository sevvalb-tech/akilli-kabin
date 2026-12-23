# Akıllı Kabin ve Karar Destek Sistemi

Giyim mağazalarında hangi ürünün **denendiğini** ve hangisinin **satıldığını** karşılaştırıp her ürün için öneri üreten bir IoT projesi. Kasa verisi yalnızca satılanı gösterir. Akıllı Kabin, denenip bırakılan ürünü de kaydeder ve nedenini bulmaya yardım eder.

## Nasıl çalışır?

1. Müşteri kabine girip kapıyı kilitler. Kilitteki mikro switch yeni bir oturum başlatır.
2. ESP8266'ya bağlı RC522 okuyucu, ürünlerin RFID etiketlerini okur.
3. Olaylar MQTT üzerinden (TLS ile şifreli) bilgisayardaki programa gider. Wi-Fi yoksa aynı mesajlar USB kablosuyla da alınabilir.
4. Program denemeleri ve satışları SQL Server'a kaydeder.
5. Karar destek sistemi (KDS) her ürün için bir teşhis ve öneri yazar.

Aynı RFID okuyucu "satış modu"nda kasa olarak kullanılır.

## Klasörler

| Klasör | İçerik |
|---|---|
| `esp8266/Akilli_Kabin` | ESP8266 kodu (Arduino) |
| `masaustu` | Masaüstü programı (C# WinForms, .NET Framework 4.7.2) |
| `veritabani` | Veritabanını örnek verilerle kuran SQL betiği |

## KDS kuralları

Dönüşüm, satış sayısının deneme sayısına oranıdır. "Düşük dönüşüm", en az 10 kez denenen bir ürünün %20'nin altında kalmasıdır. Kurallar bu sırayla denenir ve ilk uyan yazılır.

| Teşhis | Koşul |
|---|---|
| Kritik stok | Düşük dönüşüm, stok en fazla 1 |
| Beden sorunu | Düşük dönüşüm, aynı modelin başka bedeni en az %30 ve en az iki kat dönüşümle satılıyor |
| Fiyat engeli | Düşük dönüşüm, fiyat reyon ortalamasının %25'ten fazla üzerinde |
| Kalıp/kumaş sorunu | Düşük dönüşüm, stok ve fiyat normal |
| Cinsiyet uyumsuzluğu | Kadın veya Erkek Giyim ürününün alıcılarının en az %60'ı diğer gruptan (en az 5 bilinen satış) |
| Ölü stok | Mağaza ortalamasının %15'inden az deneniyor, stok en az 10 |
| Yıldız ürün | En az %40 dönüşüm ve ortalama ya da üzeri deneme |

Program ayrıca kabin yoğunluğu, en yoğun saat, olası kabin arızası gibi mağaza geneli bulguları da listeler. **Yönetici Paneli** bu verileri grafiklerle gösterir.

## Donanım

- ESP8266 NodeMCU
- RC522 RFID okuyucu: SDA(SS) → D8, SCK → D5, MISO → D6, MOSI → D7, 3.3V, GND
- Mikro switch: C → GND, NO → D2

## Kurulum

Şifreler bu depoda `***` olarak gizlenmiştir. Kendi bilgilerini yazman gerekir.

1. **Veritabanı:** SQL Server Management Studio'da `veritabani/Akilli_Kabin.sql` dosyasını çalıştır. `Akilli_Kabin` adında bir veritabanı zaten varsa betik ona dokunmadan durur.
2. **Sunucu adı:** SQL Server'ın `.\SQLEXPRESS` değilse `masaustu/akillikabin/AnaForm.cs` içindeki `DbAyar.Baglanti` satırını değiştir.
3. **MQTT:** EMQX Serverless gibi TLS (8883) destekleyen bir broker aç. Adres, kullanıcı adı ve şifreyi `Form1.cs` ile `Akilli_Kabin.ino` dosyalarındaki `***` yerlerine yaz. Konu öneki (`akillikabin/magaza01`) iki dosyada aynı olmalı. Koddaki kök sertifika EMQX Serverless içindir; başka bir broker'da değişmesi gerekebilir.
4. **ESP8266:** Arduino IDE'ye ESP8266 kart paketini, `PubSubClient` (Nick O'Leary) ve `RFID_MFRC522v2` (OSSLibraries) kütüphanelerini kur. Wi-Fi bilgilerini yaz (2.4 GHz) ve kodu yükle.
5. **Program:** `masaustu/akillikabin.sln` dosyasını Visual Studio'da aç, NuGet paketlerini geri yükle ve çalıştır. Bağlantı kutusuna `MQTT` ya da `COM3` gibi bir port yazıp **Bağlan**'a bas.
6. **Etiketler:** Örnek ürünlerin etiket numaraları bu projedeki etiketlere aittir. Kendi RFID etiketlerini kullanmak için `Urunler` tablosundaki `RFID_UID` değerlerini kendi etiketlerinin numaralarıyla değiştir.

Windows, Visual Studio (.NET masaüstü geliştirme) ve SQL Server Express gerekir. Donanım olmadan da **KDS Analizi Yap** ve **Yönetici Paneli** örnek verilerle denenebilir. Bunun için yalnızca 1, 2 ve 5. adımlar yeterlidir, bağlantı kurmaya gerek yoktur.

## Bilinmesi gerekenler

- Veritabanındaki son 30 günlük geçmiş **simülasyondur**, gerçek bir mağazadan alınmamıştır.
- Cinsiyet kamerası isteğe bağlıdır. Görüntü kaydedilmez; yalnızca tahmin (Erkek/Kadın) ve güven oranı kullanılır. Tahminler yanılabilir. Gerçek bir mağazada kullanılacaksa müşterilerin bilgilendirilmesi ve KVKK'ya uygunluk gerekir.
- `genderage.onnx` modeli [InsightFace](https://github.com/deepinsight/insightface) projesine aittir ve yalnızca ticari olmayan araştırma amacıyla kullanılabilir. Yüz bulma modeli OpenCV'nin örnek modelidir. Bu modeller bu projede eğitilmemiştir.

## Kullanılan teknolojiler

C#, WinForms, SQL Server, MQTT (MQTTnet, EMQX), OpenCvSharp, ONNX, ESP8266, RFID
