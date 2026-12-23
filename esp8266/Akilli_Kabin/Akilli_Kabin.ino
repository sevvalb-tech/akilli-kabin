#include <ESP8266WiFi.h>
#include <WiFiClientSecure.h>
#include <PubSubClient.h>
#include <time.h>
#include <MFRC522v2.h>
#include <MFRC522DriverSPI.h>
#include <MFRC522DriverPinSimple.h>

// ====== WI-FI (2.4 GHz) ======
const char* WIFI_ADI   = "***";
const char* WIFI_SIFRE = "***";

// ====== MQTT (EMQX Serverless) ======
const char* MQTT_SUNUCU = "***";
const uint16_t MQTT_PORT = 8883;                    // Serverless sadece TLS (8883)
const char* MQTT_KULLANICI = "***";
const char* MQTT_SIFRE     = "***";

const String KONU_ONEK  = "akillikabin/magaza01";
const String KONU_OLAY  = KONU_ONEK + "/olay";    // ESP -> PC (LOCK, LOG, SALE, MODE)
const String KONU_KOMUT = KONU_ONEK + "/komut";   // PC -> ESP (STATUS, SALE, NORMAL)
const String KONU_DURUM = KONU_ONEK + "/durum";   // ONLINE / OFFLINE

// EMQX CA sertifikası (DigiCert Global Root G2)
static const char ca_cert[] PROGMEM = R"EOF(
-----BEGIN CERTIFICATE-----
MIIDjjCCAnagAwIBAgIQAzrx5qcRqaC7KGSxHQn65TANBgkqhkiG9w0BAQsFADBh
MQswCQYDVQQGEwJVUzEVMBMGA1UEChMMRGlnaUNlcnQgSW5jMRkwFwYDVQQLExB3
d3cuZGlnaWNlcnQuY29tMSAwHgYDVQQDExdEaWdpQ2VydCBHbG9iYWwgUm9vdCBH
MjAeFw0xMzA4MDExMjAwMDBaFw0zODAxMTUxMjAwMDBaMGExCzAJBgNVBAYTAlVT
MRUwEwYDVQQKEwxEaWdpQ2VydCBJbmMxGTAXBgNVBAsTEHd3dy5kaWdpY2VydC5j
b20xIDAeBgNVBAMTF0RpZ2lDZXJ0IEdsb2JhbCBSb290IEcyMIIBIjANBgkqhkiG
9w0BAQEFAAOCAQ8AMIIBCgKCAQEAuzfNNNx7a8myaJCtSnX/RrohCgiN9RlUyfuI
2/Ou8jqJkTx65qsGGmvPrC3oXgkkRLpimn7Wo6h+4FR1IAWsULecYxpsMNzaHxmx
1x7e/dfgy5SDN67sH0NO3Xss0r0upS/kqbitOtSZpLYl6ZtrAGCSYP9PIUkY92eQ
q2EGnI/yuum06ZIya7XzV+hdG82MHauVBJVJ8zUtluNJbd134/tJS7SsVQepj5Wz
tCO7TG1F8PapspUwtP1MVYwnSlcUfIKdzXOS0xZKBgyMUNGPHgm+F6HmIcr9g+UQ
vIOlCsRnKPZzFBQ9RnbDhxSJITRNrw9FDKZJobq7nMWxM4MphQIDAQABo0IwQDAP
BgNVHRMBAf8EBTADAQH/MA4GA1UdDwEB/wQEAwIBhjAdBgNVHQ4EFgQUTiJUIBiV
5uNu5g/6+rkS7QYXjzkwDQYJKoZIhvcNAQELBQADggEBAGBnKJRvDkhj6zHd6mcY
1Yl9PMWLSn/pvtsrF9+wX3N3KjITOYFnQoQj8kVnNeyIv/iPsGEMNKSuIEyExtv4
NeF22d+mQrvHRAiGfzZ0JFrabA0UWTW98kndth/Jsw1HKj2ZL7tcu7XUIOGZX1NG
Fdtom/DzMNU+MeKNhJ7jitralj41E6Vf8PlwUHBHQRFXGU7Aj64GxJUTFy8bJZ91
8rGOmaFvE7FBcf6IKshPECBV1/MUReXgRPTqh5Uykw7+U0b6LJ3/iyK5S9kJRaTe
pLiaWN0bfVKfjllDiIGknibVb63dDcY3fe0Dkhvld1927jyNxF1WW6LZZm6zNTfl
MrY=
-----END CERTIFICATE-----
)EOF";

BearSSL::X509List guvenilirCA(ca_cert);
BearSSL::WiFiClientSecure wifiIstemci;
PubSubClient mqtt(wifiIstemci);
unsigned long sonMqttDeneme = 0;
bool ipBildirildi = false;
bool saatAyarlandi = false;
bool ntpIstendi = false;

// ====== DONANIM ======
MFRC522DriverPinSimple ss_pin(15); // D8 (GPIO15)
MFRC522DriverSPI driver{ss_pin};
MFRC522 mfrc522{driver};

// Mikro switch: C (COM) -> GND, NO -> D2 (dahili pull-up kullanılır)
#define LOCK_SENSOR_PIN D2

const String KABIN_ID = "KABIN_01";
const String KASA_ID = "KASA_01";
const int MAX_ETIKET = 50;
const unsigned long OTURUMSUZ_BEKLEME_MS = 300000; // 5 dakika

int sonKilitDurumu = -1;
bool kilitKapaliMi = false;

// Satış modu: C# "SALE" gönderince açılır, "NORMAL" gönderince kapanır
bool satisModu = false;

struct OkunanKayit {
  String uid;
  unsigned long sonOkumaZamani;
  bool oturumIcindeOkundu;
};

OkunanKayit kayitListesi[MAX_ETIKET];
int kayitSayisi = 0;

//MESAJ GÖNDERME: hem USB'ye hem MQTT'ye
void gonder(const String& mesaj) {
  Serial.println(mesaj);
  if (mqtt.connected()) {
    mqtt.publish(KONU_OLAY.c_str(), mesaj.c_str());
  }
}

void durumGonder() {
  gonder(kilitKapaliMi ? "LOCK|" + KABIN_ID + "|LOCKED" : "LOCK|" + KABIN_ID + "|UNLOCKED");
  gonder(satisModu ? "MODE|" + KASA_ID + "|SALE" : "MODE|" + KASA_ID + "|NORMAL");
}

void komutIsle(String komut) {
  komut.trim();
  if (komut == "STATUS") {
    durumGonder();
  }
  else if (komut == "SALE") {
    satisModu = true;
    gonder("MODE|" + KASA_ID + "|SALE");
  }
  else if (komut == "NORMAL") {
    satisModu = false;
    gonder("MODE|" + KASA_ID + "|NORMAL");
  }
}

// MQTT'den komut gelince çalışır
void mqttGeriCagri(char* konu, byte* veri, unsigned int uzunluk) {
  String komut = "";
  for (unsigned int i = 0; i < uzunluk; i++) komut += (char)veri[i];
  komutIsle(komut);
}

// Sertifika doğrulaması için saat gerekli
bool saatHazirMi() {
  if (saatAyarlandi) return true;
  if (!ntpIstendi) {
    configTime(3 * 3600, 0, "pool.ntp.org", "time.nist.gov");   // Türkiye UTC+3
    ntpIstendi = true;
    Serial.println("MQTT|DURUM|Saat aliniyor (NTP)...");
  }
  if (time(nullptr) > 1700000000) {
    saatAyarlandi = true;
    Serial.println("MQTT|DURUM|Saat ayarlandi");
    return true;
  }
  return false;
}

// MQTT bağlantısını kur / koparsa yeniden dene (5 sn arayla)
void mqttBaglan() {
  if (WiFi.status() != WL_CONNECTED || mqtt.connected()) return;
  if (!saatHazirMi()) return;
  if (millis() - sonMqttDeneme < 5000) return;
  sonMqttDeneme = millis();

  String istemciId = "akillikabin-esp-" + String(ESP.getChipId(), HEX);
  // Kullanıcı adı + şifre + son vasiyet (koparsa broker "OFFLINE" yayınlar)
  if (mqtt.connect(istemciId.c_str(), MQTT_KULLANICI, MQTT_SIFRE,
                   KONU_DURUM.c_str(), 0, true, "OFFLINE")) {
    mqtt.publish(KONU_DURUM.c_str(), "ONLINE", true);
    mqtt.subscribe(KONU_KOMUT.c_str());
    Serial.println("MQTT|DURUM|EMQX sunucusuna baglandi (TLS)");
    durumGonder();
  } else {
    // 4 = kullanıcı adı/şifre yanlış, 5 = yetki yok, -2 = bağlantı/sertifika sorunu
    Serial.println("MQTT|HATA|Baglanilamadi, kod: " + String(mqtt.state()));
  }
}

// Mikro switch'in koluna basılıysa (kilit kapalı) LOW okunur -> 1 döndür
int kilitOku() {
  return digitalRead(LOCK_SENSOR_PIN) == LOW ? 1 : 0;
}

void setup() {
  Serial.begin(115200);
  while (!Serial);

  mfrc522.PCD_Init();
  mfrc522.PCD_SetAntennaGain(MFRC522Constants::RxGain_max);

  pinMode(LOCK_SENSOR_PIN, INPUT_PULLUP);

  // Wi-Fi + MQTT ayarları
  WiFi.mode(WIFI_STA);
  WiFi.begin(WIFI_ADI, WIFI_SIFRE);
  wifiIstemci.setTrustAnchors(&guvenilirCA);     // sadece EMQX sertifikasına güven
  mqtt.setServer(MQTT_SUNUCU, MQTT_PORT);
  mqtt.setCallback(mqttGeriCagri);
  mqtt.setSocketTimeout(5);
  mqtt.setKeepAlive(15);

  unsigned long bas = millis();
  while (WiFi.status() != WL_CONNECTED && millis() - bas < 15000) {
    delay(250);
  }
  if (WiFi.status() != WL_CONNECTED) {
    Serial.println("WIFI|HATA|Wi-Fi'a baglanilamadi, USB ile calisiliyor");
  }

  delay(300);
}

void loop() {
  unsigned long simdi = millis();

  // 0a. Wi-Fi'a bağlanınca IP adresini bildir (USB'den görünür)
  if (WiFi.status() == WL_CONNECTED && !ipBildirildi) {
    Serial.println("WIFI|IP|" + WiFi.localIP().toString());
    ipBildirildi = true;
  }
  if (WiFi.status() != WL_CONNECTED) ipBildirildi = false;

  // 0b. MQTT bağlantısını canlı tut, gelen komutları işle
  mqttBaglan();
  mqtt.loop();

  // 0c. USB'den gelen komutlar (yedek yol)
  if (Serial.available() > 0) {
    komutIsle(Serial.readStringUntil('\n'));
  }

  // 1. KİLİT KONTROLÜ (mikro switch) — satış modunda bekletilir
  int mevcutKilitDurumu = kilitOku();

  if (!satisModu && mevcutKilitDurumu != sonKilitDurumu) {
    delay(50);   // mekanik zıplamayı (debounce) önle
    mevcutKilitDurumu = kilitOku();

    if (mevcutKilitDurumu != sonKilitDurumu) {
      sonKilitDurumu = mevcutKilitDurumu;

      if (mevcutKilitDurumu == 1) {
        // KAPI KİLİTLENDİ -> Oturum Moduna Geç
        kilitKapaliMi = true;

        for (int i = 0; i < kayitSayisi; i++) {
          if (simdi - kayitListesi[i].sonOkumaZamani <= OTURUMSUZ_BEKLEME_MS) {
            kayitListesi[i].oturumIcindeOkundu = true;
          } else {
            kayitListesi[i].oturumIcindeOkundu = false;
          }
        }

        gonder("LOCK|" + KABIN_ID + "|LOCKED");
        delay(150);
      } else {
        // KAPI AÇILDI -> Oturumu kapat, yeni oturum için listeyi tamamen temizle
        kilitKapaliMi = false;
        kayitSayisi = 0;
        gonder("LOCK|" + KABIN_ID + "|UNLOCKED");
      }
    }
  }

  // 2. RFID OKUMA
  if (!mfrc522.PICC_IsNewCardPresent() || !mfrc522.PICC_ReadCardSerial()) {
    return;
  }

  String uidStr = "";
  for (byte i = 0; i < mfrc522.uid.size; i++) {
    if (mfrc522.uid.uidByte[i] < 0x10) uidStr += "0";
    uidStr += String(mfrc522.uid.uidByte[i], HEX);
  }
  uidStr.toUpperCase();

  // MOD S: SATIŞ (KASA) — her okutma bir satıştır, kabin listesine ve 5 dk kuralına dokunulmaz
  if (satisModu) {
    gonder("SALE|" + KASA_ID + "|" + uidStr);
    mfrc522.PICC_HaltA();
    mfrc522.PCD_StopCrypto1();
    return;
  }

  int bulunanIndex = -1;
  for (int i = 0; i < kayitSayisi; i++) {
    if (kayitListesi[i].uid == uidStr) {
      bulunanIndex = i;
      break;
    }
  }

  if (kilitKapaliMi) {
    // MOD B: KAPI KİLİTLİ (Oturum boyunca her etiket sadece 1 kez okunur)
    if (bulunanIndex == -1 && kayitSayisi < MAX_ETIKET) {
      kayitListesi[kayitSayisi] = { uidStr, simdi, true };
      kayitSayisi++;
      gonder("LOG|" + KABIN_ID + "|" + uidStr);
    } else if (bulunanIndex != -1 && !kayitListesi[bulunanIndex].oturumIcindeOkundu) {
      kayitListesi[bulunanIndex].oturumIcindeOkundu = true;
      kayitListesi[bulunanIndex].sonOkumaZamani = simdi;
      gonder("LOG|" + KABIN_ID + "|" + uidStr);
    }
  } else {
    // MOD A: KAPI AÇIK (Etiket başına 5 dakikalık soğuma süresi uygulanır)
    if (bulunanIndex == -1 && kayitSayisi < MAX_ETIKET) {
      kayitListesi[kayitSayisi] = { uidStr, simdi, false };
      kayitSayisi++;
      gonder("LOG|" + KABIN_ID + "|" + uidStr);
    } else if (bulunanIndex != -1 && (simdi - kayitListesi[bulunanIndex].sonOkumaZamani >= OTURUMSUZ_BEKLEME_MS)) {
      kayitListesi[bulunanIndex].sonOkumaZamani = simdi;
      gonder("LOG|" + KABIN_ID + "|" + uidStr);
    }
  }

  mfrc522.PICC_HaltA();
  mfrc522.PCD_StopCrypto1();
}