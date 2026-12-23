using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using MQTTnet;
using MQTTnet.Client;

namespace akillikabin
{
    public partial class Form1 : Form
    {
        // Bağlantı ayarı AnaForm.cs içindeki DbAyar sınıfında
        private string connectionString = DbAyar.Baglanti;

        // Arduino bağlantısı: USB veya MQTT
        private SerialPort serialPort;
        private IMqttClient mqttIstemci;

        //EMQX Serverless
        private const string MqttSunucu = "***";
        private const int MqttPort = 8883;
        private const string MqttKullanici = "***";
        private const string MqttSifre = "***";
        private const string KonuOnek = "akillikabin/magaza01";   // Arduino'daki KONU_ONEK ile AYNI olmalı
        private const string KonuOlay = KonuOnek + "/olay";
        private const string KonuKomut = KonuOnek + "/komut";
        private const string KonuDurum = KonuOnek + "/durum";

        private readonly string adresDosyasi = Path.Combine(Application.StartupPath, "baglanti.txt");

        private bool Bagli =>
            (serialPort != null && serialPort.IsOpen) ||
            (mqttIstemci != null && mqttIstemci.IsConnected);

        private int aktifOturumId = -1;
        private bool kilitKapaliMi = false;
        private string aktifKabinId = "KABIN_01";

        private HashSet<string> oturumdakiUrunler = new HashSet<string>();
        private Dictionary<string, DateTime> tamponEtiketler = new Dictionary<string, DateTime>();

        private System.Windows.Forms.Timer tamponKontrolTimer;
        private readonly TimeSpan tamponBeklemeSuresi = TimeSpan.FromMinutes(5);

        // Satış modu (Arduino'nun onayıyla değişir)
        private bool satisModuAcik = false;
        private DateTime? modKomutuZamani = null;       // onay bekleyen komut
        private readonly TimeSpan kameraGecerlilik = TimeSpan.FromSeconds(10);

        private KameraForm kameraFormu;

        public Form1()
        {
            InitializeComponent();
            SatisButonunuGuncelle();
            lblAdres.Text = "COM veya MQTT:";

            // Son kullanılan bağlantıyı hatırla
            try { if (File.Exists(adresDosyasi)) txtBaglanti.Text = File.ReadAllText(adresDosyasi).Trim(); } catch { }

            // Pencere büyütülünce log ve tablo genişliği paylaşsın (%40 / %60)
            dgvAnaliz.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            lstCanliLoglar.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            lblDurum.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            lblAdres.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            txtBaglanti.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

            // Alt satırda yazı ile kutu üst üste binmesin
            txtBaglanti.Left = lblAdres.Right + 8;
            lblDurum.Left = txtBaglanti.Right + 20;

            Resize += (s, e) => YerlesimiAyarla();
            YerlesimiAyarla();

            tamponKontrolTimer = new System.Windows.Forms.Timer();
            tamponKontrolTimer.Interval = 1000;
            tamponKontrolTimer.Tick += TamponKontrolTimer_Tick;
            tamponKontrolTimer.Start();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
        }

        private void btnKamera_Click(object sender, EventArgs e)
        {
            if (kameraFormu == null || kameraFormu.IsDisposed)
                kameraFormu = new KameraForm();
            kameraFormu.Show();
            kameraFormu.Activate();
        }

        private void btnPanel_Click(object sender, EventArgs e)
        {
            new AnaForm().Show();
        }

        // ===================== BAĞLANTI (USB veya MQTT) =====================
        private void btnBaglan_Click(object sender, EventArgs e)
        {
            if (Bagli)
            {
                BaglantiyiKes("Durum: Bağlantı Kesildi");
                return;
            }

            string adres = txtBaglanti.Text.Trim();

            if (adres.Equals("MQTT", StringComparison.OrdinalIgnoreCase))
                MqttBaglan();
            else if (adres.StartsWith("COM", StringComparison.OrdinalIgnoreCase))
                SeriBaglan(adres.ToUpperInvariant());
            else
                MessageBox.Show("Kutuya USB için COM portunu (örn. COM3) ya da Wi-Fi için MQTT yazın.");
        }

        private void SeriBaglan(string portAdi)
        {
            try
            {
                serialPort = new SerialPort(portAdi, 115200);
                serialPort.NewLine = "\n";
                serialPort.DataReceived += SerialPort_DataReceived;
                serialPort.Open();

                BaglandiArayuzu($"USB ({portAdi})");
                AdresiKaydet(portAdi);
                serialPort.WriteLine("STATUS");
            }
            catch (Exception ex)
            {
                serialPort = null;
                MessageBox.Show($"{portAdi} açılamadı (Arduino Seri Monitör kapalı olmalı): " + ex.Message);
            }
        }

        private async void MqttBaglan()
        {
            btnBaglan.Enabled = false;
            lblDurum.Text = $"Durum: MQTT sunucusuna ({MqttSunucu}) bağlanılıyor...";

            var fabrika = new MqttFactory();
            IMqttClient istemci = fabrika.CreateMqttClient();

            try
            {
                // Gelen mesajlar
                istemci.ApplicationMessageReceivedAsync += e =>
                {
                    string konu = e.ApplicationMessage.Topic;
                    string icerik = e.ApplicationMessage.ConvertPayloadToString();

                    if (konu == KonuOlay)
                    {
                        MesajIsle(icerik);
                    }
                    else if (konu == KonuDurum)
                    {
                        try
                        {
                            BeginInvoke(new Action(() =>
                                Log(icerik == "ONLINE"
                                    ? "[MQTT] Kabin cihazı (ESP8266) ÇEVRİMİÇİ."
                                    : "[MQTT] Kabin cihazı (ESP8266) ÇEVRİMDIŞI! Elektriği veya Wi-Fi'ı kontrol edin.")));
                        }
                        catch { }
                    }
                    return Task.CompletedTask;
                };

                // Bağlantı koparsa
                istemci.DisconnectedAsync += e =>
                {
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            if (mqttIstemci == istemci)   // biz kesmediysek
                            {
                                BaglantiyiKes("Durum: MQTT bağlantısı koptu");
                                Log("[MQTT] Sunucu bağlantısı koptu. İnterneti kontrol edip tekrar bağlanın.");
                            }
                        }));
                    }
                    catch { }
                    return Task.CompletedTask;
                };

                var secenekler = new MqttClientOptionsBuilder()
                    .WithTcpServer(MqttSunucu, MqttPort)
                    .WithCredentials(MqttKullanici, MqttSifre)    // EMQX kullanıcı adı + şifre
                    .WithTls()                                     // şifreli bağlantı (8883)
                    .WithClientId("akillikabin-pc-" + Guid.NewGuid().ToString("N").Substring(0, 8))
                    .WithCleanSession()
                    .WithTimeout(TimeSpan.FromSeconds(8))
                    .Build();

                using (var zaman = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                    await istemci.ConnectAsync(secenekler, zaman.Token);

                var abonelik = fabrika.CreateSubscribeOptionsBuilder()
                    .WithTopicFilter(f => f.WithTopic(KonuOlay))
                    .WithTopicFilter(f => f.WithTopic(KonuDurum))
                    .Build();
                await istemci.SubscribeAsync(abonelik, CancellationToken.None);

                mqttIstemci = istemci;
                BaglandiArayuzu($"MQTT ({MqttSunucu})");
                AdresiKaydet("MQTT");
                ArduinoyaGonder("STATUS");   // kapı ve satış modu durumunu iste
            }
            catch (Exception ex)
            {
                try { istemci.Dispose(); } catch { }
                lblDurum.Text = "Durum: Bağlı Değil";
                MessageBox.Show($"MQTT sunucusuna bağlanılamadı: {ex.Message}\n\n" +
                                "Kontrol edin:\n• Bilgisayarın interneti var mı?\n• EMQX kullanıcı adı / şifresi doğru mu?\n• Okul ağı engelliyorsa telefon hotspot'u deneyin.",
                                "MQTT bağlantısı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                btnBaglan.Enabled = true;
            }
        }

        private void BaglandiArayuzu(string ad)
        {
            // Satış modu kapalı başlar (Arduino güncel durumu ayrıca bildirir)
            satisModuAcik = false;
            SatisButonunuGuncelle();
            btnBaglan.Text = "Bağlantıyı Kes";
            txtBaglanti.Enabled = false;
            lblDurum.Text = $"Durum: {ad} bağlandı - kapı durumu sorgulanıyor...";
            Log($"[BAĞLANTI] {ad} bağlandı.");
        }

        private void BaglantiyiKes(string durumYazisi)
        {
            if (satisModuAcik) ArduinoyaGonder("NORMAL");

            try { if (serialPort != null && serialPort.IsOpen) serialPort.Close(); } catch { }
            serialPort = null;

            IMqttClient m = mqttIstemci;
            mqttIstemci = null;   // önce null: kopma olayı "biz kestik" diye anlasın
            if (m != null)
            {
                try { _ = m.DisconnectAsync(); } catch { }
            }

            satisModuAcik = false;
            SatisButonunuGuncelle();
            btnBaglan.Text = "Bağlan";
            txtBaglanti.Enabled = true;
            lblDurum.Text = durumYazisi;
        }

        private void AdresiKaydet(string adres)
        {
            try { File.WriteAllText(adresDosyasi, adres); } catch { }
        }

        private void ArduinoyaGonder(string komut)
        {
            try
            {
                if (serialPort != null && serialPort.IsOpen)
                {
                    serialPort.WriteLine(komut);
                }
                else if (mqttIstemci != null && mqttIstemci.IsConnected)
                {
                    var mesaj = new MqttApplicationMessageBuilder()
                        .WithTopic(KonuKomut)
                        .WithPayload(komut)
                        .Build();
                    _ = mqttIstemci.PublishAsync(mesaj, CancellationToken.None);
                }
            }
            catch (Exception ex)
            {
                Log("HATA (Arduino'ya gönderim): " + ex.Message);
            }
        }

        private void SerialPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                string satir = serialPort.ReadLine();
                MesajIsle(satir);
            }
            catch { }
        }

        // ===================== GELEN MESAJLARI İŞLE (USB ve MQTT ortak) =====================
        private void MesajIsle(string gelenVeri)
        {
            try
            {
                gelenVeri = gelenVeri.Trim();
                string[] parcalar = gelenVeri.Split('|');
                if (parcalar.Length != 3) return;   // ESP8266 açılış çıktısı vb. yok sayılır

                string tip = parcalar[0];
                string kaynak = parcalar[1];
                string deger = parcalar[2];

                this.Invoke(new Action(() =>
                {
                    // ---- BİLGİ MESAJLARI (USB üzerinden gelir) ----
                    if (tip == "WIFI")
                    {
                        Log(kaynak == "IP" ? $"[WI-FI] ESP8266 Wi-Fi'a bağlandı (IP: {deger})." : $"[WI-FI] {deger}");
                        return;
                    }
                    if (tip == "MQTT")
                    {
                        Log($"[MQTT] ESP8266: {deger}");
                        return;
                    }

                    // ---- KASA ----
                    if (tip == "MODE")
                    {
                        SatisModunuAyarla(deger == "SALE");
                        return;
                    }
                    if (tip == "SALE")
                    {
                        SatisKaydet(deger);
                        return;
                    }

                    // ---- KABİN ----
                    if (tip != "LOCK" && tip != "LOG") return;   // bilinmeyen mesaj
                    aktifKabinId = kaynak;

                    if (tip == "LOCK")
                    {
                        if (deger == "LOCKED")
                        {
                            if (kilitKapaliMi && aktifOturumId != -1) return;

                            kilitKapaliMi = true;
                            oturumdakiUrunler.Clear();
                            aktifOturumId = YeniOturumBaslat(kaynak, DateTime.Now, true);

                            Log($"[KİLİT KAPANDI] Oturum #{aktifOturumId} Başladı.");
                            lblDurum.Text = $"Durum: Kabin Kilitli - Oturum #{aktifOturumId}";

                            var gecerliTamponUrunler = tamponEtiketler
                                .Where(x => DateTime.Now - x.Value <= tamponBeklemeSuresi)
                                .ToList();

                            foreach (var item in gecerliTamponUrunler)
                            {
                                if (!oturumdakiUrunler.Contains(item.Key))
                                {
                                    oturumdakiUrunler.Add(item.Key);
                                    KabinLogKaydet(kaynak, item.Key, aktifOturumId, item.Value);
                                    Log($"[OTURUM #{aktifOturumId}] Askıdan Oturuma Aktarıldı: {item.Key}");
                                }
                            }
                            tamponEtiketler.Clear();
                        }
                        else if (deger == "UNLOCKED")
                        {
                            kilitKapaliMi = false;
                            if (aktifOturumId != -1)
                            {
                                OturumuKapat(aktifOturumId, DateTime.Now);
                                Log($"[KİLİT AÇILDI] Oturum #{aktifOturumId} Kapatıldı.");
                                aktifOturumId = -1;
                                oturumdakiUrunler.Clear();
                            }
                            lblDurum.Text = "Durum: Kabin Açık (Askı / Bekleme Modu)";
                        }
                    }
                    else if (tip == "LOG")
                    {
                        if (kilitKapaliMi && aktifOturumId != -1)
                        {
                            if (!oturumdakiUrunler.Contains(deger))
                            {
                                oturumdakiUrunler.Add(deger);
                                KabinLogKaydet(kaynak, deger, aktifOturumId, DateTime.Now);
                                Log($"[OTURUM #{aktifOturumId}] Ürün Kaydedildi: {deger}");
                            }
                        }
                        else
                        {
                            if (!tamponEtiketler.ContainsKey(deger))
                            {
                                tamponEtiketler[deger] = DateTime.Now;
                                Log($"[KAPI AÇIK - BEKLEMEDE] Ürün Tampona Alındı: {deger}");
                            }
                        }
                    }
                }));
            }
            catch (Exception ex)
            {
                try
                {
                    this.Invoke(new Action(() => Log("HATA: " + ex.Message)));
                }
                catch { }   // form kapanırken gelen veri
            }
        }

        // ===================== SATIŞ MODU =====================
        private void btnSatis_Click(object sender, EventArgs e)
        {
            if (!Bagli)
            {
                Log("[KASA] Önce 'Bağlan' ile Arduino'ya bağlanın.");
                return;
            }

            // Arduino'ya komut gönder; buton rengi Arduino'nun MODE onayıyla değişir
            ArduinoyaGonder(satisModuAcik ? "NORMAL" : "SALE");
            modKomutuZamani = DateTime.Now;
            btnSatis.Text = "Bekleniyor...";
        }

        private void SatisModunuAyarla(bool acik)
        {
            modKomutuZamani = null;
            if (satisModuAcik == acik) { SatisButonunuGuncelle(); return; }

            satisModuAcik = acik;
            SatisButonunuGuncelle();

            if (acik)
            {
                Log("[KASA] SATIŞ MODU AÇIK — okutulan her etiket satış olarak kaydedilir.");
                if (KameraDurumu.GuncelCinsiyet(kameraGecerlilik) == null)
                    Log("[KASA] Uyarı: kamera şu an kimseyi tanımıyor. Tanımazsa satışlar 'Bilinmiyor' olarak kaydedilir.");
            }
            else
            {
                Log("[KASA] Satış modu kapandı — okuyucu kabin moduna döndü.");
            }
        }

        private void SatisButonunuGuncelle()
        {
            if (satisModuAcik)
            {
                btnSatis.Text = "SATIŞ MODU AÇIK (Kapat)";
                btnSatis.BackColor = Color.FromArgb(220, 38, 38);
            }
            else
            {
                btnSatis.Text = "Satış Modunu Aç";
                btnSatis.BackColor = Color.FromArgb(217, 119, 6);
            }
        }

        private void SatisKaydet(string rfid)
        {
            string cinsiyet;
            float guven;
            bool kameraVar = KameraDurumu.GuncelBilgi(kameraGecerlilik, out cinsiyet, out guven);
            if (!kameraVar) cinsiyet = "Bilinmiyor";

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    string query = @"
                        DECLARE @fiyat DECIMAL(18,2), @ad NVARCHAR(150);
                        SELECT @fiyat = Fiyat, @ad = UrunAdi + N' (' + Beden + N')'
                        FROM Urunler WHERE RFID_UID = @uid;

                        IF @fiyat IS NOT NULL
                        BEGIN
                            INSERT INTO Satislar (RFID_UID, SatisZamani, SatisTutari, MusteriCinsiyeti, GuvenOrani, KasaId)
                            VALUES (@uid, SYSDATETIME(), @fiyat, @cins, @guven, 'KASA_01');

                            UPDATE Urunler SET StokAdedi = StokAdedi - 1
                            WHERE RFID_UID = @uid AND StokAdedi > 0;
                        END

                        SELECT @ad AS Ad, @fiyat AS Fiyat;";

                    using (SqlCommand cmd = new SqlCommand(query, conn))
                    {
                        cmd.Parameters.AddWithValue("@uid", rfid);
                        cmd.Parameters.AddWithValue("@cins", cinsiyet);
                        cmd.Parameters.AddWithValue("@guven",
                            kameraVar && guven >= 0 ? (object)Math.Round((decimal)guven, 2) : DBNull.Value);

                        using (SqlDataReader dr = cmd.ExecuteReader())
                        {
                            if (dr.Read() && dr["Ad"] != DBNull.Value)
                            {
                                string ad = dr["Ad"].ToString();
                                decimal fiyat = Convert.ToDecimal(dr["Fiyat"]);
                                string guvenYazi = kameraVar && guven >= 0 ? $" (%{guven * 100:0})" : "";
                                Log($"[SATIŞ] {ad} — {fiyat:N2} ₺ — Müşteri: {cinsiyet}{guvenYazi}");
                                lblDurum.Text = $"Durum: Satış kaydedildi — {ad}";
                            }
                            else
                            {
                                Log($"[KASA] Bu etiket ürün listesinde yok: {rfid}");
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("HATA (satış kaydı): " + ex.Message);
            }
        }

        // Sol (log) ve sağ (KDS tablosu) alanlarını pencere genişliğine göre paylaştır
        private void YerlesimiAyarla()
        {
            int kenar = 20, bosluk = 20;
            int kullanilabilir = ClientSize.Width - 2 * kenar - bosluk;

            int solGenislik = Math.Max(450, (int)(kullanilabilir * 0.40));
            lstCanliLoglar.Width = solGenislik;

            dgvAnaliz.Left = lstCanliLoglar.Right + bosluk;
            dgvAnaliz.Width = Math.Max(300, ClientSize.Width - dgvAnaliz.Left - kenar);
        }

        private void Log(string metin)
        {
            lstCanliLoglar.Items.Insert(0, $"{DateTime.Now:HH:mm:ss} | {metin}");
        }

        private void TamponKontrolTimer_Tick(object sender, EventArgs e)
        {
            // Arduino satış modu komutuna 3 sn içinde cevap vermediyse uyar
            if (modKomutuZamani.HasValue && DateTime.Now - modKomutuZamani.Value > TimeSpan.FromSeconds(3))
            {
                modKomutuZamani = null;
                SatisButonunuGuncelle();
                Log("[KASA] Arduino satış modu komutuna cevap vermedi. ESP8266 çevrimiçi mi?");
            }

            if (kilitKapaliMi || tamponEtiketler.Count == 0) return;

            var suresiDolanlar = tamponEtiketler
                .Where(x => DateTime.Now - x.Value >= tamponBeklemeSuresi)
                .ToList();

            if (suresiDolanlar.Count == 0) return;

            try
            {
                DateTime ilkOkuma = suresiDolanlar.Min(x => x.Value);
                DateTime sonOkuma = suresiDolanlar.Max(x => x.Value);

                int hizliOturumId = YeniOturumBaslat(aktifKabinId, ilkOkuma, false);
                OturumuKapat(hizliOturumId, sonOkuma);

                foreach (var item in suresiDolanlar)
                {
                    KabinLogKaydet(aktifKabinId, item.Key, hizliOturumId, item.Value);
                    tamponEtiketler.Remove(item.Key);
                    Log($"[KAPI KAPATILMADAN DENEME - OTURUM #{hizliOturumId}] Kaydedildi: {item.Key}");
                }
            }
            catch (Exception ex)
            {
                Log("HATA (tampon kaydı): " + ex.Message);
            }
        }

        // ===================== VERİTABANI =====================
        // aktifMi = true  -> kilit kapanınca açılan normal oturum
        // aktifMi = false -> kapı kapatılmadan yapılan hızlı deneme
        private int YeniOturumBaslat(string kabinId, DateTime baslangic, bool aktifMi)
        {
            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();
                string query = @"INSERT INTO KabinOturumlari (KabinId, BaslangicZamani, AktifMi, HizliDenemeMi)
                                 OUTPUT INSERTED.OturumId
                                 VALUES (@kabin, @baslangic, @aktif, @hizli)";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@kabin", kabinId);
                    cmd.Parameters.AddWithValue("@baslangic", baslangic);
                    cmd.Parameters.AddWithValue("@aktif", aktifMi ? 1 : 0);
                    cmd.Parameters.AddWithValue("@hizli", aktifMi ? 0 : 1);
                    return (int)cmd.ExecuteScalar();
                }
            }
        }

        private void OturumuKapat(int oturumId, DateTime bitis)
        {
            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();
                string query = "UPDATE KabinOturumlari SET AktifMi = 0, BitisZamani = @bitis WHERE OturumId = @id";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@bitis", bitis);
                    cmd.Parameters.AddWithValue("@id", oturumId);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        private void KabinLogKaydet(string kabinId, string rfidUid, int oturumId, DateTime okumaZamani)
        {
            using (SqlConnection conn = new SqlConnection(connectionString))
            {
                conn.Open();
                string query = "INSERT INTO KabinDenemeLoglari (RFID_UID, KabinId, OturumId, OkumaZamani) VALUES (@uid, @kabin, @oturumId, @zaman)";
                using (SqlCommand cmd = new SqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@uid", rfidUid);
                    cmd.Parameters.AddWithValue("@kabin", kabinId);
                    cmd.Parameters.AddWithValue("@oturumId", oturumId);
                    cmd.Parameters.AddWithValue("@zaman", okumaZamani);
                    cmd.ExecuteNonQuery();
                }
            }
        }

        // ===================== KDS ANALİZİ =====================
        private class UrunVerisi
        {
            public string Rfid, Ad, Beden, Reyon, PlanlananSenaryo;
            public decimal Fiyat, ReyonOrt;
            public int Stok, Deneme, Satis, Erkek, Kadin;
            public double Donusum => Deneme > 0 ? 100.0 * Satis / Deneme : 0;
        }

        // Öncelik numarası -> teşhis adı (doğruluk kontrolü için)
        private static readonly string[] TeshisAdlari =
        {
            "", "KRİTİK STOK", "FİYAT ENGELİ", "KALIP/KUMAŞ SORUNU", "BEDEN SORUNU",
            "CİNSİYET UYUMSUZLUĞU", "ÖLÜ STOK", "YILDIZ ÜRÜN", "NORMAL"
        };

        private void btnAnalizEt_Click(object sender, EventArgs e)
        {
            try
            {
                // 1) Ürün verilerini çek
                var urunler = new List<UrunVerisi>();
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    string sql = @"
                        SELECT u.RFID_UID, u.UrunAdi, u.Beden, r.ReyonAdi, u.Fiyat, u.StokAdedi,
                               (SELECT AVG(Fiyat) FROM Urunler WHERE ReyonId = u.ReyonId) AS ReyonOrt,
                               (SELECT COUNT(*) FROM KabinDenemeLoglari l WHERE l.RFID_UID = u.RFID_UID) AS Deneme,
                               (SELECT COUNT(*) FROM Satislar s WHERE s.RFID_UID = u.RFID_UID) AS Satis,
                               (SELECT COUNT(*) FROM Satislar s WHERE s.RFID_UID = u.RFID_UID AND s.MusteriCinsiyeti = N'Erkek') AS Erkek,
                               (SELECT COUNT(*) FROM Satislar s WHERE s.RFID_UID = u.RFID_UID AND s.MusteriCinsiyeti = N'Kadın') AS Kadin,
                               d.Senaryo
                        FROM Urunler u
                        INNER JOIN Reyonlar r ON r.ReyonId = u.ReyonId
                        LEFT JOIN DemoSenaryolari d ON d.RFID_UID = u.RFID_UID";

                    using (SqlCommand cmd = new SqlCommand(sql, conn))
                    using (SqlDataReader dr = cmd.ExecuteReader())
                    {
                        while (dr.Read())
                        {
                            urunler.Add(new UrunVerisi
                            {
                                Rfid = dr["RFID_UID"].ToString(),
                                Ad = dr["UrunAdi"].ToString(),
                                Beden = dr["Beden"].ToString(),
                                Reyon = dr["ReyonAdi"].ToString(),
                                Fiyat = Convert.ToDecimal(dr["Fiyat"]),
                                Stok = Convert.ToInt32(dr["StokAdedi"]),
                                ReyonOrt = Convert.ToDecimal(dr["ReyonOrt"]),
                                Deneme = Convert.ToInt32(dr["Deneme"]),
                                Satis = Convert.ToInt32(dr["Satis"]),
                                Erkek = Convert.ToInt32(dr["Erkek"]),
                                Kadin = Convert.ToInt32(dr["Kadin"]),
                                PlanlananSenaryo = dr["Senaryo"] == DBNull.Value ? null : dr["Senaryo"].ToString()
                            });
                        }
                    }
                }

                double ortDeneme = urunler.Count > 0 ? urunler.Average(u => u.Deneme) : 0;

                // 2) Tablo
                DataTable dt = new DataTable();
                dt.Columns.Add("Ürün", typeof(string));
                dt.Columns.Add("Reyon", typeof(string));
                dt.Columns.Add("Fiyat", typeof(decimal));
                dt.Columns.Add("Reyon Ort.", typeof(decimal));
                dt.Columns.Add("Ortalamaya Göre", typeof(string));
                dt.Columns.Add("Stok", typeof(int));
                dt.Columns.Add("Deneme", typeof(int));
                dt.Columns.Add("Satış", typeof(int));
                dt.Columns.Add("Dönüşüm %", typeof(double));
                dt.Columns.Add("Alıcılar", typeof(string));
                dt.Columns.Add("KDS Teşhis ve Öneri", typeof(string));
                dt.Columns.Add("Öncelik", typeof(int));   // sıralama ve renk için (gizli)

                var sayac = new int[9];
                int planliUrun = 0, dogruTeshis = 0;
                var uyumsuzlar = new List<string>();

                foreach (var u in urunler)
                {
                    string teshis;
                    int oncelik;
                    KdsTeshis(u, urunler, ortDeneme, out teshis, out oncelik);
                    sayac[oncelik]++;

                    // Planlanan senaryoyla karşılaştır
                    if (u.PlanlananSenaryo != null)
                    {
                        planliUrun++;
                        if (u.PlanlananSenaryo == TeshisAdlari[oncelik]) dogruTeshis++;
                        else uyumsuzlar.Add($"{u.Ad} ({u.Beden}): planlanan {u.PlanlananSenaryo}, KDS {TeshisAdlari[oncelik]}");
                    }

                    decimal fark = u.ReyonOrt > 0 ? Math.Round((u.Fiyat - u.ReyonOrt) / u.ReyonOrt * 100m, 0) : 0m;
                    string farkYazi = (fark > 0 ? "+%" : fark < 0 ? "−%" : "%") + Math.Abs(fark).ToString("0");

                    int bilinen = u.Erkek + u.Kadin;
                    string alicilar = bilinen == 0 ? "-"
                        : $"K %{100.0 * u.Kadin / bilinen:0} · E %{100.0 * u.Erkek / bilinen:0}";

                    dt.Rows.Add($"{u.Ad} ({u.Beden})", u.Reyon, u.Fiyat, u.ReyonOrt, farkYazi,
                                u.Stok, u.Deneme, u.Satis, Math.Round(u.Donusum, 1), alicilar, teshis, oncelik);
                }

                // Sorunlu ürünler en üstte
                DataView dv = dt.DefaultView;
                dv.Sort = "[Öncelik] ASC, [Dönüşüm %] ASC";
                dgvAnaliz.DataSource = dv;
                AnalizTablosunuBicimlendir();

                // 3) Mağaza geneli bulgular
                MagazaBulgulari();

                // 4) Özet ve doğruluk (log ters sırada eklenir: en son yazılan en üstte görünür)
                if (planliUrun > 0)
                {
                    foreach (var x in uyumsuzlar) Log("[KDS] Farklı teşhis: " + x);
                    Log($"[KDS] DOĞRULUK: Planlanan senaryolarla uyum {dogruTeshis}/{planliUrun} ürün (%{100.0 * dogruTeshis / planliUrun:0}).");
                }
                Log($"[KDS] {urunler.Count} ürün incelendi: {sayac[1]} kritik stok, {sayac[2]} fiyat engeli, {sayac[3]} kalıp/kumaş, " +
                    $"{sayac[4]} beden, {sayac[5]} cinsiyet uyumsuzluğu, {sayac[6]} ölü stok, {sayac[7]} yıldız, {sayac[8]} normal.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("KDS analizi yapılamadı: " + ex.Message, "Hata",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // Tek bir ürün için teşhis kuralları (sıra önemli: en acil durum önce kontrol edilir)
        private void KdsTeshis(UrunVerisi u, List<UrunVerisi> tumu, double ortDeneme, out string teshis, out int oncelik)
        {
            double d = u.Donusum;
            bool yeterliVeri = u.Deneme >= 10;
            bool dusukDonusum = yeterliVeri && d < 20;

            // 1) KRİTİK STOK: ilgi var, stok yok
            if (dusukDonusum && u.Stok <= 1)
            {
                teshis = $"KRİTİK STOK: {u.Deneme} kez denendi ama stok {u.Stok}. Müşteri istediği ürünü bulamadığı için satış kaçıyor. Acil sipariş verilmeli.";
                oncelik = 1; return;
            }

            // 2) BEDEN SORUNU: aynı modelin başka bedeni çok daha iyi satıyor
            if (dusukDonusum)
            {
                var digerBeden = tumu
                    .Where(x => x != u && x.Ad == u.Ad && x.Beden != u.Beden && x.Deneme >= 10 && x.Donusum >= 30 && x.Donusum >= 2 * d)
                    .OrderByDescending(x => x.Donusum)
                    .FirstOrDefault();
                if (digerBeden != null)
                {
                    teshis = $"BEDEN SORUNU: Aynı modelin {digerBeden.Beden} bedeni %{digerBeden.Donusum:0} oranında satılırken {u.Beden} bedeni %{d:0}'da kalıyor. Bu bedenin kalıbı sorunlu olabilir; sipariş azaltılmalı, tedarikçiye bildirilmeli.";
                    oncelik = 4; return;
                }
            }

            // 3) FİYAT ENGELİ: denenip pahalı bulunuyor
            if (dusukDonusum && u.Fiyat > u.ReyonOrt * 1.25m)
            {
                decimal fark = Math.Round((u.Fiyat - u.ReyonOrt) / u.ReyonOrt * 100m, 0);
                teshis = $"FİYAT ENGELİ: Fiyat reyon ortalamasının ({u.ReyonOrt:N0} ₺) %{fark} üzerinde, denenenlerin sadece %{d:0}'i alınıyor. İndirim veya kampanya değerlendirilmeli.";
                oncelik = 2; return;
            }

            // 4) KALIP/KUMAŞ: stok ve fiyat normal, yine de alınmıyor
            if (dusukDonusum)
            {
                teshis = $"KALIP/KUMAŞ SORUNU: Stok ve fiyat normal ama denenenlerin sadece %{d:0}'i alınıyor. Müşteri denedikten sonra vazgeçiyor; kalıp/kumaş incelenmeli.";
                oncelik = 3; return;
            }

            // 5) CİNSİYET UYUMSUZLUĞU: reyonun hedef kitlesi dışında alıcı
            int bilinen = u.Erkek + u.Kadin;
            if (bilinen >= 5)
            {
                double erkekPay = 100.0 * u.Erkek / bilinen;
                if (u.Reyon == "Kadın Giyim" && erkekPay >= 60)
                {
                    teshis = $"CİNSİYET UYUMSUZLUĞU: Kadın reyonunda duruyor ama alıcıların %{erkekPay:0}'i erkek. Erkek reyonunda da sergilenmeli veya hedef kitlesi güncellenmeli.";
                    oncelik = 5; return;
                }
                if (u.Reyon == "Erkek Giyim" && (100 - erkekPay) >= 60)
                {
                    teshis = $"CİNSİYET UYUMSUZLUĞU: Erkek reyonunda duruyor ama alıcıların %{100 - erkekPay:0}'i kadın. Kadın reyonunda da sergilenmeli veya hedef kitlesi güncellenmeli.";
                    oncelik = 5; return;
                }
            }

            // 6) ÖLÜ STOK: neredeyse hiç denenmiyor, stok dolu
            if (ortDeneme > 0 && u.Deneme < ortDeneme * 0.15 && u.Stok >= 10)
            {
                teshis = $"ÖLÜ STOK: Sadece {u.Deneme} kez denendi (mağaza ortalaması {ortDeneme:0}), stokta {u.Stok} adet bekliyor. Müşteri ürünü fark etmiyor olabilir; vitrine veya kabin yoluna taşınmalı.";
                oncelik = 6; return;
            }

            // 7) YILDIZ ÜRÜN: çok deneniyor ve çok satıyor
            if (yeterliVeri && d >= 40 && u.Deneme >= ortDeneme)
            {
                string stokNotu = u.Stok < 20
                    ? $" Stok {u.Stok}, yakında yetmeyebilir; sipariş artırılmalı."
                    : " Stok yeterli.";
                teshis = $"YILDIZ ÜRÜN: {u.Deneme} kez denendi, %{d:0}'i satıldı. Öne çıkarılmalı.{stokNotu}";
                oncelik = 7; return;
            }

            // 8) NORMAL
            teshis = yeterliVeri ? "Normal performans" : "Yeterli veri yok (10'dan az deneme)";
            oncelik = 8;
        }

        // Mağaza genelindeki durumları bulup loga yazar
        private void MagazaBulgulari()
        {
            var bulgular = new List<string>();

            try
            {
                using (SqlConnection conn = new SqlConnection(connectionString))
                {
                    conn.Open();

                    // a) Kabin kullanımı: darboğaz ve kullanılmayan kabin
                    var kabinAdlari = new List<string>();
                    var kabinAdet = new List<int>();
                    var kabinSon = new List<DateTime?>();
                    using (var cmd = new SqlCommand(@"
                        SELECT k.KabinAdi, COUNT(o.OturumId) AS Adet, MAX(o.BaslangicZamani) AS Son
                        FROM Kabinler k
                        LEFT JOIN KabinOturumlari o ON o.KabinId = k.KabinId
                        GROUP BY k.KabinId, k.KabinAdi
                        ORDER BY k.KabinId", conn))
                    using (var dr = cmd.ExecuteReader())
                    {
                        while (dr.Read())
                        {
                            kabinAdlari.Add(dr["KabinAdi"].ToString());
                            kabinAdet.Add(Convert.ToInt32(dr["Adet"]));
                            kabinSon.Add(dr["Son"] == DBNull.Value ? (DateTime?)null : Convert.ToDateTime(dr["Son"]));
                        }
                    }

                    int toplamOturum = kabinAdet.Sum();
                    for (int i = 0; i < kabinAdlari.Count; i++)
                    {
                        if (toplamOturum > 0)
                        {
                            double pay = 100.0 * kabinAdet[i] / toplamOturum;
                            if (pay >= 30)
                                bulgular.Add($"DARBOĞAZ: {kabinAdlari[i]} tüm kabin kullanımının %{pay:0}'ini alıyor. Bu kabinin önünde sıra oluşuyor olabilir; müşteriler diğer kabinlere yönlendirilmeli.");
                        }

                        if (kabinSon[i] == null)
                            bulgular.Add($"KABİN ARIZASI?: {kabinAdlari[i]} hiç kullanılmamış. Kapı/kilit sensörü veya kabin kontrol edilmeli.");
                        else
                        {
                            int gun = (int)(DateTime.Now - kabinSon[i].Value).TotalDays;
                            if (gun >= 3)
                                bulgular.Add($"KABİN ARIZASI?: {kabinAdlari[i]} {gun} gündür hiç kullanılmamış. Kapı/kilit sensörü veya kabin kontrol edilmeli.");
                        }
                    }

                    // b) En yoğun satış saati
                    using (var cmd = new SqlCommand(@"
                        SELECT TOP 1 DATEPART(HOUR, SatisZamani) AS Saat, COUNT(*) AS Adet
                        FROM Satislar
                        GROUP BY DATEPART(HOUR, SatisZamani)
                        ORDER BY Adet DESC", conn))
                    using (var dr = cmd.ExecuteReader())
                    {
                        if (dr.Read())
                        {
                            int h = Convert.ToInt32(dr["Saat"]);
                            bulgular.Add($"EN YOĞUN SAAT: {h:00}:00-{(h + 1) % 24:00}:00 arası ({dr["Adet"]} satış). Kasa ve kabin personeli bu saatte artırılmalı.");
                        }
                    }

                    // c) Günlük yoğunluk: hafta sonu etkisi, hızlı deneme, olağandışı gün
                    var gunler = new List<DateTime>();
                    var gunOturum = new List<int>();
                    var gunHizli = new List<int>();
                    using (var cmd = new SqlCommand(@"
                        SELECT CAST(BaslangicZamani AS DATE) AS Gun, COUNT(*) AS Oturum,
                               SUM(CAST(HizliDenemeMi AS INT)) AS Hizli
                        FROM KabinOturumlari
                        GROUP BY CAST(BaslangicZamani AS DATE)", conn))
                    using (var dr = cmd.ExecuteReader())
                    {
                        while (dr.Read())
                        {
                            gunler.Add(Convert.ToDateTime(dr["Gun"]));
                            gunOturum.Add(Convert.ToInt32(dr["Oturum"]));
                            gunHizli.Add(Convert.ToInt32(dr["Hizli"]));
                        }
                    }

                    if (gunler.Count >= 7)
                    {
                        Func<DateTime, bool> haftaSonuMu = g => g.DayOfWeek == DayOfWeek.Saturday || g.DayOfWeek == DayOfWeek.Sunday;
                        var hs = Enumerable.Range(0, gunler.Count).Where(i => haftaSonuMu(gunler[i])).ToList();
                        var hi = Enumerable.Range(0, gunler.Count).Where(i => !haftaSonuMu(gunler[i])).ToList();

                        if (hs.Count > 0 && hi.Count > 0)
                        {
                            double hsMusteri = hs.Average(i => gunOturum[i]);
                            double hiMusteri = hi.Average(i => gunOturum[i]);
                            bulgular.Add($"HAFTA SONU: Günlük ortalama {hsMusteri:0} kabin kullanımı, hafta içi {hiMusteri:0} ({hsMusteri / hiMusteri:0.0} kat). Hafta sonu personel planı buna göre yapılmalı.");

                            double hsHizli = 100.0 * hs.Sum(i => gunHizli[i]) / hs.Sum(i => gunOturum[i]);
                            double hiHizli = 100.0 * hi.Sum(i => gunHizli[i]) / hi.Sum(i => gunOturum[i]);
                            if (hsHizli > hiHizli * 1.5)
                                bulgular.Add($"ACELE: Kapıyı kilitlemeden yapılan hızlı deneme oranı hafta sonu %{hsHizli:0}, hafta içi %{hiHizli:0}. Kalabalıkta müşteri acele ediyor; hafta sonu kabin önüne görevli konulmalı.");
                        }

                        double ortGun = gunOturum.Average();
                        int enYogun = Enumerable.Range(0, gunler.Count).OrderByDescending(i => gunOturum[i]).First();
                        if (gunOturum[enYogun] > ortGun * 1.6)
                            bulgular.Add($"OLAĞANDIŞI GÜN: {gunler[enYogun]:dd.MM.yyyy} günü {gunOturum[enYogun]} kabin kullanımı (günlük ortalama {ortGun:0}). Kampanya veya etkinlik etkisi incelenmeli.");
                    }

                    // d) Kamera tanıma oranı
                    using (var cmd = new SqlCommand(@"
                        SELECT COUNT(*) AS Toplam,
                               SUM(CASE WHEN MusteriCinsiyeti IN (N'Erkek', N'Kadın') THEN 1 ELSE 0 END) AS Taninan
                        FROM Satislar", conn))
                    using (var dr = cmd.ExecuteReader())
                    {
                        if (dr.Read() && Convert.ToInt32(dr["Toplam"]) > 0)
                        {
                            int toplam = Convert.ToInt32(dr["Toplam"]);
                            int taninan = Convert.ToInt32(dr["Taninan"]);
                            bulgular.Add($"KAMERA: Satışların %{100.0 * taninan / toplam:0}'inde müşteri cinsiyeti tanındı ({toplam - taninan} satış 'Bilinmiyor').");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                bulgular.Add("Mağaza analizi yapılamadı: " + ex.Message);
            }

            // Log en üste eklediği için ters sırayla yaz: başlık en üstte görünsün
            for (int i = bulgular.Count - 1; i >= 0; i--) Log("[MAĞAZA] " + bulgular[i]);
            Log("[KDS] ── Mağaza geneli bulgular ──");
        }

        private void AnalizTablosunuBicimlendir()
        {
            var g = dgvAnaliz;
            Tema.Grid(g);
            g.RowHeadersVisible = false;
            g.ReadOnly = true;
            g.AllowUserToAddRows = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            g.DefaultCellStyle.Font = new Font("Segoe UI", 9F);
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            g.ColumnHeadersHeight = 42;

            g.Columns["Öncelik"].Visible = false;

            // Sütun genişlik oranları
            g.Columns["Ürün"].FillWeight = 120;
            g.Columns["Reyon"].FillWeight = 75;
            g.Columns["Fiyat"].FillWeight = 50;
            g.Columns["Reyon Ort."].FillWeight = 50;
            g.Columns["Ortalamaya Göre"].FillWeight = 55;
            g.Columns["Stok"].FillWeight = 40;
            g.Columns["Deneme"].FillWeight = 50;
            g.Columns["Satış"].FillWeight = 42;
            g.Columns["Dönüşüm %"].FillWeight = 52;
            g.Columns["Alıcılar"].FillWeight = 80;
            g.Columns["KDS Teşhis ve Öneri"].FillWeight = 230;

            g.Columns["Fiyat"].DefaultCellStyle.Format = "N0";
            g.Columns["Reyon Ort."].DefaultCellStyle.Format = "N0";
            g.Columns["Dönüşüm %"].DefaultCellStyle.Format = "0.0";
            g.Columns["Ortalamaya Göre"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            g.Columns["KDS Teşhis ve Öneri"].DefaultCellStyle.WrapMode = DataGridViewTriState.True;

            // Teşhise göre satır rengi
            foreach (DataGridViewRow row in g.Rows)
            {
                Color arka = Color.Empty, yazi = Color.Empty;
                switch (Convert.ToInt32(row.Cells["Öncelik"].Value))
                {
                    case 1: arka = Color.FromArgb(254, 226, 226); yazi = Color.FromArgb(153, 27, 27); break;   // kritik stok - kırmızı
                    case 2: arka = Color.FromArgb(255, 237, 213); yazi = Color.FromArgb(154, 52, 18); break;   // fiyat - turuncu
                    case 3: arka = Color.FromArgb(254, 249, 195); yazi = Color.FromArgb(133, 77, 14); break;   // kalıp - sarı
                    case 4: arka = Color.FromArgb(237, 233, 254); yazi = Color.FromArgb(91, 33, 182); break;   // beden - mor
                    case 5: arka = Color.FromArgb(219, 234, 254); yazi = Color.FromArgb(30, 64, 175); break;   // cinsiyet - mavi
                    case 6: arka = Color.FromArgb(241, 245, 249); yazi = Color.FromArgb(71, 85, 105); break;   // ölü stok - gri
                    case 7: arka = Color.FromArgb(220, 252, 231); yazi = Color.FromArgb(22, 101, 52); break;   // yıldız - yeşil
                }
                if (arka != Color.Empty)
                {
                    row.DefaultCellStyle.BackColor = arka;
                    row.DefaultCellStyle.ForeColor = yazi;
                }
            }

            g.ClearSelection();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (tamponKontrolTimer != null)
                tamponKontrolTimer.Stop();

            if (Bagli) BaglantiyiKes("Durum: Kapatılıyor");
        }
    }
}