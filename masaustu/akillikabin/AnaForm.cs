using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace akillikabin
{
    public static class DbAyar
    {
        public static readonly string Baglanti = @"Server=.\SQLEXPRESS;Database=Akilli_Kabin;Trusted_Connection=True;TrustServerCertificate=True;";
    }

    public partial class AnaForm : Form
    {
        private TabControl tabs;

        public AnaForm()
        {
            Text = "Akıllı Kabin & Reyon Analitiği - Yönetici Karar Destek Sistemi";
            Size = new Size(1240, 800);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(241, 245, 249);

            // Üst Modern Başlık Şeridi
            Panel header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(20, 0, 20, 0)
            };

            Label lblBaslik = new Label
            {
                Text = "AKILLI KABİN & MAĞAZA ANALİTİK PANELİ",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 16)
            };

            Label lblAltBaslik = new Label
            {
                Text = "Canlı Veritabanı: Akilli_Kabin",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("Segoe UI", 9.5F),
                AutoSize = true,
                Location = new Point(980, 19)
            };

            header.Controls.Add(lblBaslik);
            header.Controls.Add(lblAltBaslik);

            tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Padding = new Point(16, 8)
            };

            tabs.TabPages.Add(SekmeOlustur("1. Kabin Kullanımı", new KabinKullanimPaneli()));
            tabs.TabPages.Add(SekmeOlustur("2. Ürün Performansı", new UrunPerformansPaneli()));
            tabs.TabPages.Add(SekmeOlustur("3. Satış Saatleri", new SatisSaatPaneli()));
            tabs.TabPages.Add(SekmeOlustur("4. Reyon Yoğunluğu (Isı Haritası)", ReyonHaritasiOlustur()));

            Controls.Add(tabs);
            Controls.Add(header);
        }

        private void AnaForm_Load(object sender, EventArgs e) { }

        // Form2 açılışta veritabanına bağlanıyor; SQL kapalıysa tüm panel çökmesin
        private Control ReyonHaritasiOlustur()
        {
            try
            {
                return new Form2();
            }
            catch (Exception ex)
            {
                return new Label
                {
                    Text = "Reyon haritası yüklenemedi:\n" + ex.Message,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 11F),
                    ForeColor = Color.FromArgb(153, 27, 27)
                };
            }
        }

        private TabPage SekmeOlustur(string baslik, Control icerik)
        {
            var sayfa = new TabPage(baslik) { BackColor = Color.FromArgb(241, 245, 249), Padding = new Padding(10) };
            icerik.Dock = DockStyle.Fill;
            sayfa.Controls.Add(icerik);
            return sayfa;
        }
    }

    // ===================== ORTAK TABAN SINIF =====================
    public abstract class AnalizPaneliTaban : UserControl
    {
        protected DateTimePicker dtp;
        protected Label lblOzet;
        protected DataGridView grid;
        protected Chart grafik;

        private FlowLayoutPanel kartlar;
        private Label lblBos;
        private Label lblCanli;
        private System.Windows.Forms.Timer canliTimer;
        private bool yukleniyor, bekleyen;
        private readonly Color ozetRengi = Color.FromArgb(71, 85, 105);

        private const int CanliYenilemeMs = 5000;   // bugünün verisi 5 sn'de bir yenilenir

        protected AnalizPaneliTaban(string baslikMetni)
        {
            BackColor = Color.FromArgb(241, 245, 249);

            var ust = new Panel
            {
                Dock = DockStyle.Top,
                Height = 62,
                BackColor = Color.White,
                Padding = new Padding(15)
            };

            var lbl = new Label
            {
                Text = "Analiz Tarihi:",
                AutoSize = true,
                Location = new Point(18, 20),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            dtp = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 135,
                Location = new Point(120, 16),
                Font = new Font("Segoe UI", 10F),
                Value = DateTime.Today
            };
            dtp.ValueChanged += (s, e) => { CanliGostergesiniGuncelle(); Yenile(); };

            var btnYenile = new Button
            {
                Text = "Yenile",
                Size = new Size(90, 30),
                Location = new Point(268, 15),
                FlatStyle = FlatStyle.Flat,
                BackColor = Tema.Vurgu,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnYenile.FlatAppearance.BorderSize = 0;
            btnYenile.Click += (s, e) => Yenile();

            lblOzet = new Label
            {
                Text = baslikMetni,
                AutoSize = true,
                Location = new Point(375, 20),
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                ForeColor = ozetRengi
            };

            // Canlı göstergesi (sağ üst)
            lblCanli = new Label
            {
                Dock = DockStyle.Right,
                Width = 150,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(22, 163, 74),
                Text = ""
            };

            ust.Controls.AddRange(new Control[] { lbl, dtp, btnYenile, lblOzet, lblCanli });

            // Özet kartlar şeridi
            kartlar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 88,
                Padding = new Padding(0, 12, 0, 0),
                BackColor = Color.FromArgb(241, 245, 249),
                WrapContents = false
            };

            var icerikDuzeni = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(0, 4, 0, 0)
            };
            icerikDuzeni.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            icerikDuzeni.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
            icerikDuzeni.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                EnableHeadersVisualStyles = false,
                RowTemplate = { Height = 34 },
                Font = new Font("Segoe UI", 9.5F),
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Tema.Cizgi
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 41, 59);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(30, 41, 59);
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 38;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(30, 41, 59);

            grafik = new Chart { Dock = DockStyle.Fill, BackColor = Color.White };
            ChartArea alan = new ChartArea("AnaAlan");
            alan.BackColor = Color.White;
            alan.AxisX.MajorGrid.Enabled = false;
            alan.AxisX.Interval = 1;                                   // tüm etiketler görünsün
            alan.AxisX.LabelAutoFitStyle = LabelAutoFitStyles.DecreaseFont | LabelAutoFitStyles.WordWrap;   // iki satıra kaymasın
            alan.AxisX.LineColor = Tema.Cizgi;
            alan.AxisY.LineColor = Tema.Cizgi;
            alan.AxisY.MajorGrid.LineColor = Color.FromArgb(226, 232, 240);
            alan.AxisX.LabelStyle.Font = new Font("Segoe UI", 9F);
            alan.AxisY.LabelStyle.Font = new Font("Segoe UI", 9F);
            grafik.ChartAreas.Add(alan);

            Legend leg = new Legend { Docking = Docking.Top, Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
            grafik.Legends.Add(leg);

            // Veri yokken grafiğin üstünde görünen yazı
            lblBos = new Label
            {
                Text = "Seçilen tarihte kayıt bulunmuyor",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 12F),
                ForeColor = Tema.Gri,
                BackColor = Color.White,
                Visible = false
            };
            grafik.Controls.Add(lblBos);

            icerikDuzeni.Controls.Add(grid, 0, 0);
            icerikDuzeni.Controls.Add(grafik, 1, 0);

            Controls.Add(icerikDuzeni);
            Controls.Add(kartlar);
            Controls.Add(ust);

            // Sekme ilk kez görününce yüklenir (gizli sekmeler açılışta sorgu atmaz)
            Load += (s, e) => { CanliGostergesiniGuncelle(); Yenile(); };

            // Canlı yenileme: sadece bugün seçiliyse ve sekme ekranda açıksa
            canliTimer = new System.Windows.Forms.Timer { Interval = CanliYenilemeMs };
            canliTimer.Tick += (s, e) =>
            {
                if (Visible && dtp.Value.Date == DateTime.Today && !yukleniyor)
                    Yenile(true);
            };
            canliTimer.Start();
            Disposed += (s, e) => canliTimer.Dispose();
        }

        private void CanliGostergesiniGuncelle()
        {
            lblCanli.Visible = dtp.Value.Date == DateTime.Today;
        }

        // SQL arka planda çalışır, pencere donmaz; hata olursa program çökmez
        // sessiz = true -> otomatik yenileme (bekleme imleci yok, kaydırma korunur)
        public async void Yenile(bool sessiz = false)
        {
            if (yukleniyor) { if (!sessiz) bekleyen = true; return; }
            yukleniyor = true;
            if (!sessiz) UseWaitCursor = true;
            DateTime gun = dtp.Value.Date;

            int kaydirma = -1;
            try { if (grid.RowCount > 0) kaydirma = grid.FirstDisplayedScrollingRowIndex; } catch { }

            try
            {
                DataTable dt = await Task.Run(() => VeriGetir(gun));

                lblOzet.ForeColor = ozetRengi;
                grid.DataSource = dt;
                kartlar.Controls.Clear();
                grafik.Series.Clear();

                bool bos = BosMu(dt);
                lblBos.Visible = bos;

                if (bos)
                {
                    lblOzet.Text = $"{gun:dd.MM.yyyy} — Bu tarihte kayıt bulunmuyor";
                }
                else
                {
                    Goster(dt, gun);
                    GrafigiDuzenle();
                }

                if (sessiz && kaydirma >= 0 && kaydirma < grid.RowCount)
                {
                    try { grid.FirstDisplayedScrollingRowIndex = kaydirma; } catch { }
                }

                if (gun == DateTime.Today)
                    lblCanli.Text = $"● CANLI  {DateTime.Now:HH:mm:ss}";
            }
            catch (Exception ex)
            {
                lblOzet.ForeColor = Color.FromArgb(185, 28, 28);
                lblOzet.Text = "Veri yüklenemedi: " + ex.Message;
            }
            finally
            {
                UseWaitCursor = false;
                yukleniyor = false;
            }

            if (bekleyen) { bekleyen = false; Yenile(); }
        }

        // Ekseni veriye göre yeniden ölçekle, sıfır etiketlerini gizle
        // Ekseni veriye göre yeniden ölçekle, sadece sıfırdan büyük değerlerin etiketini göster
        private void GrafigiDuzenle()
        {
            double maxY = 0;
            foreach (Series s in grafik.Series)
            {
                bool etiketIstendi = s.IsValueShownAsLabel;
                s.IsValueShownAsLabel = false;          // seri geneli kapalı, noktaya tek tek karar veriyoruz

                foreach (DataPoint p in s.Points)
                {
                    double y = p.YValues.Length > 0 ? p.YValues[0] : 0;
                    if (y > maxY) maxY = y;
                    p.Label = (etiketIstendi && y > 0) ? "#VALY" : "";   // "0" kalabalığını kaldır
                }
            }

            var ay = grafik.ChartAreas[0].AxisY;
            ay.Minimum = 0;
            ay.Maximum = Math.Max(1, Math.Ceiling(maxY * 1.15));   // üstte değer etiketi için boşluk
            ay.Interval = ay.Maximum <= 12 ? 1 : double.NaN;      // küçük sayılarda tam sayı adımlar
            ay.LabelStyle.Format = "#,0";
        }

        protected abstract DataTable VeriGetir(DateTime gun);        // sadece SQL (arka planda)
        protected abstract void Goster(DataTable dt, DateTime gun);   // sadece ekran

        protected virtual bool BosMu(DataTable dt) => dt.Rows.Count == 0;

        protected DataTable Sorgu(string sql, DateTime gun)
        {
            var dt = new DataTable();
            using (var conn = new SqlConnection(DbAyar.Baglanti))
            using (var da = new SqlDataAdapter(sql, conn))
            {
                da.SelectCommand.Parameters.AddWithValue("@gun", gun);
                da.Fill(dt);
            }
            return dt;
        }

        protected void KartEkle(string baslik, string deger, Color vurgu)
        {
            var kart = new Panel { Size = new Size(235, 66), BackColor = Color.White, Margin = new Padding(0, 0, 12, 0) };
            kart.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 5, BackColor = vurgu });
            kart.Controls.Add(new Label
            {
                Text = baslik,
                Location = new Point(16, 9),
                Size = new Size(212, 18),
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 9F),
                ForeColor = Tema.Gri
            });
            kart.Controls.Add(new Label
            {
                Text = deger,
                Location = new Point(16, 29),
                Size = new Size(210, 30),
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 15F, FontStyle.Bold),
                ForeColor = Tema.Koyu
            });
            kartlar.Controls.Add(kart);
        }

        protected Series SeriEkle(string ad, Color renk, bool degerGoster)
        {
            var s = grafik.Series.Add(ad);
            s.ChartType = SeriesChartType.Column;
            s.Color = renk;
            s["PointWidth"] = "0.65";
            s.IsValueShownAsLabel = degerGoster;
            s.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            return s;
        }
    }

    // ===================== SEKME 1: KABİN KULLANIMI =====================
    public class KabinKullanimPaneli : AnalizPaneliTaban
    {
        public KabinKullanimPaneli() : base("Kilitli kabin oturumları ve kapı kapatılmadan yapılan hızlı denemeler") { }

        protected override DataTable VeriGetir(DateTime gun)
        {
            return Sorgu(@"
                SELECT 
                    k.KabinAdi AS [Kabin],
                    SUM(CASE WHEN o.OturumId IS NOT NULL AND o.HizliDenemeMi = 0 THEN 1 ELSE 0 END) AS [Kilitli Oturum],
                    SUM(CASE WHEN o.HizliDenemeMi = 1 THEN 1 ELSE 0 END) AS [Hızlı Deneme (Kapı Açık)],
                    COUNT(o.OturumId) AS [Toplam Kullanım]
                FROM Kabinler k
                LEFT JOIN KabinOturumlari o
                    ON o.KabinId = k.KabinId
                   AND o.BaslangicZamani >= @gun
                   AND o.BaslangicZamani <  DATEADD(day, 1, @gun)
                GROUP BY k.KabinId, k.KabinAdi
                ORDER BY k.KabinId;", gun);
        }

        // Kabinler tablosu hep satır döndürür; hepsi 0 ise "veri yok" say
        protected override bool BosMu(DataTable dt)
        {
            foreach (DataRow r in dt.Rows)
                if (Convert.ToInt32(r["Toplam Kullanım"]) > 0) return false;
            return true;
        }

        protected override void Goster(DataTable dt, DateTime gun)
        {
            var sOturum = SeriEkle("Kilitli Oturum", Color.FromArgb(37, 99, 235), true);
            var sHizli = SeriEkle("Hızlı Deneme (Kapı Açık)", Color.FromArgb(14, 165, 233), true);

            int toplam = 0, kilitli = 0, hizli = 0, max = -1;
            string enYogun = "-";

            foreach (DataRow r in dt.Rows)
            {
                int k = Convert.ToInt32(r["Kilitli Oturum"]);
                int h = Convert.ToInt32(r["Hızlı Deneme (Kapı Açık)"]);
                int t = Convert.ToInt32(r["Toplam Kullanım"]);

                sOturum.Points.AddXY(r["Kabin"].ToString(), k);
                sHizli.Points.AddXY(r["Kabin"].ToString(), h);

                kilitli += k; hizli += h; toplam += t;
                if (t > max) { max = t; enYogun = r["Kabin"].ToString(); }
            }

            KartEkle("Toplam kabin kullanımı", toplam.ToString(), Tema.Vurgu);
            KartEkle("Kilitli oturum", kilitli.ToString(), Color.FromArgb(37, 99, 235));
            KartEkle("Hızlı deneme (kapı açık)", hizli.ToString(), Color.FromArgb(14, 165, 233));
            KartEkle("En yoğun kabin", enYogun, Color.FromArgb(249, 115, 22));

            lblOzet.Text = $"{gun:dd.MM.yyyy} — Toplam kabin etkileşimi: {toplam} müşteri";
        }
    }

    // ===================== SEKME 2: ÜRÜN PERFORMANSI =====================
    public class UrunPerformansPaneli : AnalizPaneliTaban
    {
        public UrunPerformansPaneli() : base("Ürün bazlı kabin deneme, kasa satış ve cinsiyet dağılımı")
        {
            grid.DataBindingComplete += (s, e) => SatirlariRenklendir();
            grafik.ChartAreas[0].AxisX.LabelStyle.Angle = -35;   // uzun ürün adları sığsın
        }

        protected override DataTable VeriGetir(DateTime gun)
        {
            return Sorgu(@"
                SELECT 
                    u.UrunAdi AS [Ürün Adı],
                    u.Beden AS [Beden],
                    u.StokAdedi AS [Stok],
                    ISNULL(d.DenemeSayisi, 0) AS [Deneme],
                    ISNULL(s.SatisSayisi, 0) AS [Satış],
                    CASE WHEN ISNULL(d.DenemeSayisi, 0) = 0 THEN 0.0 
                         ELSE CAST(ROUND(ISNULL(s.SatisSayisi, 0) * 100.0 / d.DenemeSayisi, 1) AS DECIMAL(5,1)) 
                    END AS [Dönüşüm %],
                    ISNULL(s.ErkekSayisi, 0) AS [Erkek],
                    ISNULL(s.KadinSayisi, 0) AS [Kadın]
                FROM Urunler u
                LEFT JOIN (
                    SELECT RFID_UID, COUNT(*) AS DenemeSayisi
                    FROM KabinDenemeLoglari
                    WHERE OkumaZamani >= @gun AND OkumaZamani < DATEADD(day, 1, @gun)
                    GROUP BY RFID_UID
                ) d ON u.RFID_UID = d.RFID_UID
                LEFT JOIN (
                    SELECT RFID_UID, 
                           COUNT(*) AS SatisSayisi,
                           SUM(CASE WHEN MusteriCinsiyeti = N'Erkek' THEN 1 ELSE 0 END) AS ErkekSayisi,
                           SUM(CASE WHEN MusteriCinsiyeti = N'Kadın' THEN 1 ELSE 0 END) AS KadinSayisi
                    FROM Satislar
                    WHERE SatisZamani >= @gun AND SatisZamani < DATEADD(day, 1, @gun)
                    GROUP BY RFID_UID
                ) s ON u.RFID_UID = s.RFID_UID
                WHERE ISNULL(d.DenemeSayisi, 0) > 0 OR ISNULL(s.SatisSayisi, 0) > 0
                ORDER BY [Deneme] DESC, [Satış] DESC;", gun);
        }

        protected override void Goster(DataTable dt, DateTime gun)
        {
            var dSeri = SeriEkle("Kabin Deneme", Color.FromArgb(99, 102, 241), false);
            var sSeri = SeriEkle("Kasa Satış", Color.FromArgb(16, 185, 129), false);

            int toplamDeneme = 0, toplamSatis = 0;

            // Hiç satılmayanlar içinde en çok denenen
            string hicSatilmayan = null;
            int hicSatilmayanDeneme = 0;

            // Yedek: en az 3 kez denenmişler içinde en düşük dönüşüm
            string dusukDonusum = null;
            double enDusukOran = double.MaxValue;

            for (int i = 0; i < dt.Rows.Count; i++)
            {
                DataRow r = dt.Rows[i];
                int deneme = Convert.ToInt32(r["Deneme"]);
                int satis = Convert.ToInt32(r["Satış"]);
                string ad = r["Ürün Adı"] + " (" + r["Beden"] + ")";

                toplamDeneme += deneme;
                toplamSatis += satis;

                if (satis == 0 && deneme > hicSatilmayanDeneme)
                {
                    hicSatilmayanDeneme = deneme;
                    hicSatilmayan = ad;
                }

                if (deneme >= 3)
                {
                    double oran = (double)satis / deneme;
                    if (oran < enDusukOran) { enDusukOran = oran; dusukDonusum = ad; }
                }

                if (i < 10)   // grafikte en çok denenen ilk 10 ürün
                {
                    dSeri.Points.AddXY(ad, deneme);
                    sSeri.Points.AddXY(ad, satis);
                }
            }

            string donusum = toplamDeneme > 0 ? "%" + (100.0 * toplamSatis / toplamDeneme).ToString("0.#") : "-";

            KartEkle("Toplam deneme", toplamDeneme.ToString(), Color.FromArgb(99, 102, 241));
            KartEkle("Toplam satış", toplamSatis.ToString(), Color.FromArgb(16, 185, 129));
            KartEkle("Dönüşüm oranı", donusum, Tema.Vurgu);

            if (hicSatilmayan != null)
                KartEkle($"Denenip hiç satılmayan ({hicSatilmayanDeneme} deneme)", hicSatilmayan, Color.FromArgb(220, 38, 38));
            else if (dusukDonusum != null)
                KartEkle($"En düşük dönüşüm (%{enDusukOran * 100:0})", dusukDonusum, Color.FromArgb(234, 88, 12));
            else
                KartEkle("Denenip hiç satılmayan", "-", Color.FromArgb(220, 38, 38));

            lblOzet.Text = $"{gun:dd.MM.yyyy} — {dt.Rows.Count} ürün (Kırmızı: denenip satılmayan, Turuncu: dönüşüm %20 altı)";
        }

        private void SatirlariRenklendir()
        {
            if (!grid.Columns.Contains("Deneme")) return;

            foreach (DataGridViewRow row in grid.Rows)
            {
                int deneme = Convert.ToInt32(row.Cells["Deneme"].Value);
                int satis = Convert.ToInt32(row.Cells["Satış"].Value);
                double donusum = Convert.ToDouble(row.Cells["Dönüşüm %"].Value);

                if (deneme >= 2 && satis == 0)
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(254, 226, 226);
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(153, 27, 27);
                }
                else if (deneme > 0 && donusum < 20)
                {
                    row.DefaultCellStyle.BackColor = Color.FromArgb(255, 237, 213);
                    row.DefaultCellStyle.ForeColor = Color.FromArgb(154, 52, 18);
                }
            }
        }
    }

    // ===================== SEKME 3: SATIŞ SAATLERİ =====================
    public class SatisSaatPaneli : AnalizPaneliTaban
    {
        public SatisSaatPaneli() : base("Saatlik kasa satış yoğunluğu ve en yüksek ciro saatleri") { }

        protected override DataTable VeriGetir(DateTime gun)
        {
            DataTable ham = Sorgu(@"
                SELECT DATEPART(HOUR, SatisZamani) AS Saat,
                       COUNT(*) AS Adet,
                       ISNULL(SUM(SatisTutari), 0) AS Ciro
                FROM Satislar
                WHERE SatisZamani >= @gun AND SatisZamani < DATEADD(day, 1, @gun)
                GROUP BY DATEPART(HOUR, SatisZamani);", gun);

            var dt = new DataTable();
            dt.Columns.Add("Saat Aralığı", typeof(string));
            dt.Columns.Add("Satış Adedi", typeof(int));
            dt.Columns.Add("Toplam Ciro (₺)", typeof(decimal));
            if (ham.Rows.Count == 0) return dt;

            // Satış olmayan saatler de 0 olarak görünsün (grafikte boşluk kaybolmasın)
            var adet = new Dictionary<int, int>();
            var ciro = new Dictionary<int, decimal>();
            int ilk = 23, son = 0;
            foreach (DataRow r in ham.Rows)
            {
                int h = Convert.ToInt32(r["Saat"]);
                adet[h] = Convert.ToInt32(r["Adet"]);
                ciro[h] = Convert.ToDecimal(r["Ciro"]);
                ilk = Math.Min(ilk, h);
                son = Math.Max(son, h);
            }

            for (int h = ilk; h <= son; h++)
            {
                string aralik = h.ToString("00") + ":00 - " + ((h + 1) % 24).ToString("00") + ":00";
                dt.Rows.Add(aralik,
                            adet.ContainsKey(h) ? adet[h] : 0,
                            ciro.ContainsKey(h) ? ciro[h] : 0m);
            }
            return dt;
        }

        protected override void Goster(DataTable dt, DateTime gun)
        {
            grid.Columns["Toplam Ciro (₺)"].DefaultCellStyle.Format = "N2";
            grafik.Legends[0].Enabled = false;

            var s = SeriEkle("Satış Adedi", Color.FromArgb(59, 130, 246), true);

            int maxSatis = 0, toplamAdet = 0;
            decimal toplamCiro = 0;
            string zirveSaat = "-";

            foreach (DataRow r in dt.Rows)
            {
                int a = Convert.ToInt32(r["Satış Adedi"]);
                toplamAdet += a;
                toplamCiro += Convert.ToDecimal(r["Toplam Ciro (₺)"]);
                if (a > maxSatis) { maxSatis = a; zirveSaat = r["Saat Aralığı"].ToString(); }
            }

            foreach (DataRow r in dt.Rows)
            {
                int a = Convert.ToInt32(r["Satış Adedi"]);
                int idx = s.Points.AddXY(r["Saat Aralığı"].ToString(), a);
                if (a == maxSatis && maxSatis > 0)
                    s.Points[idx].Color = Color.FromArgb(249, 115, 22);   // en yoğun saat turuncu
            }

            KartEkle("Toplam satış", toplamAdet.ToString(), Color.FromArgb(59, 130, 246));
            KartEkle("Toplam ciro", "₺" + toplamCiro.ToString("N0"), Color.FromArgb(16, 185, 129));
            KartEkle("En yoğun saat", zirveSaat, Color.FromArgb(249, 115, 22));

            lblOzet.Text = $"{gun:dd.MM.yyyy} — En yoğun satış saati: {zirveSaat} ({maxSatis} adet)";
        }
    }
}