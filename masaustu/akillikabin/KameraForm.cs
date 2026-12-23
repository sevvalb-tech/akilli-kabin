using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenCvSharp.Extensions;
using Cv = OpenCvSharp;
using CvDnn = OpenCvSharp.Dnn;

namespace akillikabin
{
    // Kameranın son kararlı sonucunu tutar. Satış kaydı buradan okur.
    public static class KameraDurumu
    {
        private static readonly object kilit = new object();
        private static string cinsiyet;
        private static float guven = -1f;
        private static DateTime zaman = DateTime.MinValue;

        public static void Guncelle(string yeni, float guvenOrani = -1f)
        {
            lock (kilit) { cinsiyet = yeni; guven = guvenOrani; zaman = DateTime.Now; }
        }

        // Son 'gecerlilik' süresi içinde kararlı bir tespit varsa "Erkek"/"Kadın", yoksa null
        public static string GuncelCinsiyet(TimeSpan gecerlilik)
        {
            lock (kilit)
            {
                if (cinsiyet != null && DateTime.Now - zaman <= gecerlilik) return cinsiyet;
                return null;
            }
        }

        // Cinsiyet ve güven oranı birlikte (güven 0..1, bilinmiyorsa -1)
        public static bool GuncelBilgi(TimeSpan gecerlilik, out string c, out float g)
        {
            lock (kilit)
            {
                if (cinsiyet != null && DateTime.Now - zaman <= gecerlilik)
                {
                    c = cinsiyet; g = guven;
                    return true;
                }
                c = null; g = -1f;
                return false;
            }
        }
    }

    public partial class KameraForm : Form
    {
        private PictureBox pbGoruntu;
        private Button btnBaslat;
        private Label lblCinsiyet, lblGuven, lblKararli, lblBilgi;

        private CancellationTokenSource iptal;
        private Task dongu;

        // Kararlı sonuç için son karelerin "erkek olasılığı" değerleri
        private readonly Queue<float> sonTahminler = new Queue<float>();
        private DateTime sonYuzZamani = DateTime.MinValue;
        private string kararliSonuc;
        private const int PencereBoyu = 30;
        private float sonOrtalama = -1f;

        private const string YuzModeli = "opencv_face_detector_uint8.pb";
        private const string YuzAyari = "opencv_face_detector.pbtxt";
        private const string CinsiyetModeli = "genderage.onnx";

        private static readonly Color ErkekRenk = Color.FromArgb(0, 145, 255);
        private static readonly Color KadinRenk = Color.FromArgb(245, 55, 155);
        private static readonly Color GriRenk = Color.FromArgb(100, 116, 139);

        private class YuzSonucu
        {
            public Rectangle Kutu;
            public string Cinsiyet;
            public float Guven;
            public int Yas;
            public float ErkekOlasilik;
        }

        public KameraForm()
        {
            Text = "Akıllı Kabin - Cinsiyet Kamerası";
            Size = new Size(1050, 620);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(241, 245, 249);

            // ---- Sağ bilgi paneli ----
            var sag = new Panel { Dock = DockStyle.Right, Width = 290, BackColor = Color.White };

            sag.Controls.Add(KucukBaslik("ANLIK TESPİT", 20));
            lblCinsiyet = new Label
            {
                Text = "—",
                Location = new Point(20, 42),
                Size = new Size(250, 50),
                Font = new Font("Segoe UI", 26F, FontStyle.Bold),
                ForeColor = GriRenk
            };
            lblGuven = new Label
            {
                Text = "Güven: —",
                Location = new Point(22, 95),
                AutoSize = true,
                Font = new Font("Segoe UI", 10F),
                ForeColor = GriRenk
            };

            sag.Controls.Add(new Label { Location = new Point(20, 130), Size = new Size(250, 1), BackColor = Color.FromArgb(226, 232, 240) });

            sag.Controls.Add(KucukBaslik("KARARLI SONUÇ (veritabanına yazılacak)", 145));
            lblKararli = new Label
            {
                Text = "Bekleniyor...",
                Location = new Point(20, 167),
                Size = new Size(250, 40),
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = GriRenk
            };

            lblBilgi = new Label
            {
                Text = "Kamera kapalı.",
                Location = new Point(22, 225),
                Size = new Size(250, 85),
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = Color.FromArgb(71, 85, 105)
            };

            btnBaslat = new Button
            {
                Text = "Kamerayı Başlat",
                Location = new Point(20, 320),
                Size = new Size(250, 42),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnBaslat.FlatAppearance.BorderSize = 0;
            btnBaslat.Click += (s, e) => BaslatDurdur();

            var lblKvkk = new Label
            {
                Text = "Görüntü kaydedilmez. Veritabanına yalnızca\n\"Erkek\" / \"Kadın\" sonucu yazılır (KVKK).",
                Location = new Point(20, 380),
                Size = new Size(250, 40),
                Font = new Font("Segoe UI", 8F),
                ForeColor = Color.FromArgb(148, 163, 184)
            };

            sag.Controls.AddRange(new Control[] { lblCinsiyet, lblGuven, lblKararli, lblBilgi, btnBaslat, lblKvkk });

            // ---- Kamera görüntüsü ----
            pbGoruntu = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.FromArgb(15, 23, 42)
            };

            Controls.Add(pbGoruntu);
            Controls.Add(sag);

            FormClosing += (s, e) => Durdur();
        }

        private void KameraForm_Load(object sender, EventArgs e) { }

        private Label KucukBaslik(string metin, int y)
        {
            return new Label
            {
                Text = metin,
                Location = new Point(22, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184)
            };
        }

        // ================== BAŞLAT / DURDUR ==================
        private void BaslatDurdur()
        {
            if (dongu != null && !dongu.IsCompleted) { Durdur(); return; }

            string klasor = Path.Combine(Application.StartupPath, "Modeller");
            string[] gerekli = { YuzModeli, YuzAyari, CinsiyetModeli };
            var eksik = gerekli.Where(f => !File.Exists(Path.Combine(klasor, f))).ToList();
            if (eksik.Count > 0)
            {
                MessageBox.Show("Model dosyaları bulunamadı:\n" + string.Join("\n", eksik) +
                                "\n\nAranan klasör:\n" + klasor +
                                "\n\n'Copy to Output Directory' ayarını kontrol edin.",
                                "Model eksik", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            sonTahminler.Clear();
            kararliSonuc = null;
            sonOrtalama = -1f;
            iptal = new CancellationTokenSource();
            CancellationToken token = iptal.Token;

            btnBaslat.Text = "Kamerayı Durdur";
            btnBaslat.BackColor = Color.FromArgb(220, 38, 38);
            lblBilgi.Text = "Kamera ve modeller yükleniyor...";

            dongu = Task.Run(() => KameraDongusu(klasor, token));
        }

        private void Durdur()
        {
            if (iptal == null) return;
            iptal.Cancel();
            try { dongu?.Wait(2000); } catch { }
            iptal = null;

            btnBaslat.Text = "Kamerayı Başlat";
            btnBaslat.BackColor = Color.FromArgb(37, 99, 235);
            lblBilgi.Text = "Kamera kapalı.";
        }

        // ================== ANA DÖNGÜ (arka planda) ==================
        private void KameraDongusu(string klasor, CancellationToken token)
        {
            try
            {
                using (var yuzAgi = CvDnn.CvDnn.ReadNetFromTensorflow(
                           Path.Combine(klasor, YuzModeli), Path.Combine(klasor, YuzAyari)))
                using (var cinsiyetAgi = CvDnn.CvDnn.ReadNetFromOnnx(Path.Combine(klasor, CinsiyetModeli)))
                using (var kamera = new Cv.VideoCapture(0))
                using (var kare = new Cv.Mat())
                {
                    if (!kamera.IsOpened())
                    {
                        UI(() => lblBilgi.Text = "Kamera açılamadı. Başka bir program (Zoom, Teams, Kamera uygulaması) kullanıyor olabilir.");
                        return;
                    }

                    var sayac = System.Diagnostics.Stopwatch.StartNew();
                    int kareSayisi = 0;
                    double fps = 0;

                    while (!token.IsCancellationRequested)
                    {
                        if (!kamera.Read(kare) || kare.Empty()) { Thread.Sleep(10); continue; }

                        Cv.Cv2.Flip(kare, kare, Cv.FlipMode.Y);   // ayna görüntü (daha doğal)

                        List<YuzSonucu> yuzler = YuzleriBul(yuzAgi, cinsiyetAgi, kare);
                        string kararli = KararliSonucuGuncelle(yuzler);

                        kareSayisi++;
                        if (sayac.ElapsedMilliseconds >= 1000)
                        {
                            fps = kareSayisi * 1000.0 / sayac.ElapsedMilliseconds;
                            kareSayisi = 0;
                            sayac.Restart();
                        }

                        Bitmap bmp = BitmapConverter.ToBitmap(kare);
                        Ciz(bmp, yuzler);

                        YuzSonucu enBuyuk = EnBuyukYuz(yuzler);
                        int adet = yuzler.Count;
                        double hiz = fps;
                        float ort = sonOrtalama;

                        bool gitti = UI(() =>
                        {
                            Image eski = pbGoruntu.Image;
                            pbGoruntu.Image = bmp;
                            eski?.Dispose();

                            if (enBuyuk != null)
                            {
                                lblCinsiyet.Text = enBuyuk.Cinsiyet;
                                lblCinsiyet.ForeColor = Renk(enBuyuk.Cinsiyet);
                                lblGuven.Text = $"Güven: %{enBuyuk.Guven * 100:0}   ·   Tahmini yaş: ~{enBuyuk.Yas}";
                            }
                            else
                            {
                                lblCinsiyet.Text = "Yüz yok";
                                lblCinsiyet.ForeColor = GriRenk;
                                lblGuven.Text = "Güven: —";
                            }

                            lblKararli.Text = kararli ?? "Bekleniyor...";
                            lblKararli.ForeColor = kararli != null ? Renk(kararli) : GriRenk;

                            string ortYazi = ort < 0 ? "—" : (ort >= 0.5f ? $"Erkek %{ort * 100:0}" : $"Kadın %{(1 - ort) * 100:0}");
                            lblBilgi.Text = $"Kamera açık\nTespit edilen yüz: {adet}\nHız: {hiz:0.0} kare/sn\nSon 30 kare ortalaması: {ortYazi}";
                        });

                        if (!gitti) bmp.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                UI(() => lblBilgi.Text = "Hata: " + ex.Message);
            }
            finally
            {
                UI(() =>
                {
                    btnBaslat.Text = "Kamerayı Başlat";
                    btnBaslat.BackColor = Color.FromArgb(37, 99, 235);
                });
            }
        }

        // ================== YÜZ + CİNSİYET ==================
        private List<YuzSonucu> YuzleriBul(CvDnn.Net yuzAgi, CvDnn.Net cinsiyetAgi, Cv.Mat kare)
        {
            var sonuc = new List<YuzSonucu>();
            int w = kare.Cols, h = kare.Rows;

            using (var blob = CvDnn.CvDnn.BlobFromImage(kare, 1.0, new Cv.Size(300, 300),
                                                        new Cv.Scalar(104, 117, 123), true, false))
            {
                yuzAgi.SetInput(blob);
                using (var cikti = yuzAgi.Forward())
                using (var tespitler = Cv.Mat.FromPixelData(cikti.Size(2), cikti.Size(3), Cv.MatType.CV_32F, cikti.Ptr(0)))
                {
                    for (int i = 0; i < tespitler.Rows; i++)
                    {
                        float guven = tespitler.At<float>(i, 2);
                        if (guven < 0.7f) continue;   // emin olmadığı yüzleri atla

                        int x1 = Math.Max(0, (int)(tespitler.At<float>(i, 3) * w));
                        int y1 = Math.Max(0, (int)(tespitler.At<float>(i, 4) * h));
                        int x2 = Math.Min(w - 1, (int)(tespitler.At<float>(i, 5) * w));
                        int y2 = Math.Min(h - 1, (int)(tespitler.At<float>(i, 6) * h));
                        if (x2 - x1 < 40 || y2 - y1 < 40) continue;   // çok küçük / uzak yüz

                        float kadin, erkek, yas;
                        CinsiyetTahminEt(cinsiyetAgi, kare, x1, y1, x2, y2, out kadin, out erkek, out yas);

                        sonuc.Add(new YuzSonucu
                        {
                            Kutu = new Rectangle(x1, y1, x2 - x1, y2 - y1),
                            Cinsiyet = erkek >= kadin ? "Erkek" : "Kadın",
                            Guven = Math.Max(erkek, kadin),
                            Yas = (int)Math.Round(yas),
                            ErkekOlasilik = erkek
                        });
                    }
                }
            }
            return sonuc;
        }

        // InsightFace genderage: yüz merkezli, yüz boyunun 1.5 katı büyüklükte 96x96 kare
        private void CinsiyetTahminEt(CvDnn.Net ag, Cv.Mat kare, int x1, int y1, int x2, int y2,
                                      out float kadin, out float erkek, out float yas)
        {
            double cx = (x1 + x2) / 2.0;
            double cy = (y1 + y2) / 2.0;
            double olcek = 96.0 / (Math.Max(x2 - x1, y2 - y1) * 1.5);

            using (var M = new Cv.Mat(2, 3, Cv.MatType.CV_64FC1))
            using (var hizali = new Cv.Mat())
            {
                M.Set<double>(0, 0, olcek); M.Set<double>(0, 1, 0); M.Set<double>(0, 2, 48 - cx * olcek);
                M.Set<double>(1, 0, 0); M.Set<double>(1, 1, olcek); M.Set<double>(1, 2, 48 - cy * olcek);
                Cv.Cv2.WarpAffine(kare, hizali, M, new Cv.Size(96, 96));

                using (var blob = CvDnn.CvDnn.BlobFromImage(hizali, 1.0, new Cv.Size(96, 96),
                                                            new Cv.Scalar(0, 0, 0), true, false))
                {
                    ag.SetInput(blob);
                    using (var tahmin = ag.Forward())
                    {
                        // Çıktı: [0] kadın, [1] erkek, [2] yaş/100
                        kadin = tahmin.At<float>(0, 0);
                        erkek = tahmin.At<float>(0, 1);
                        yas = tahmin.At<float>(0, 2) * 100f;
                    }
                }
            }

            // Ham skorları olasılığa çevir (softmax)
            bool zatenOlasilik = kadin >= 0 && erkek >= 0 && Math.Abs(kadin + erkek - 1f) < 0.05f;
            if (!zatenOlasilik)
            {
                double m = Math.Max(kadin, erkek);
                double ek = Math.Exp(kadin - m), ee = Math.Exp(erkek - m);
                kadin = (float)(ek / (ek + ee));
                erkek = (float)(ee / (ek + ee));
            }
        }

        // Son 30 karenin erkek olasılığı ortalamasına bakar; karar verildikten sonra
        // fikir değiştirmek için çok daha güçlü kanıt ister (titremeyi önler)
        private string KararliSonucuGuncelle(List<YuzSonucu> yuzler)
        {
            YuzSonucu enBuyuk = EnBuyukYuz(yuzler);

            if (enBuyuk == null)
            {
                if ((DateTime.Now - sonYuzZamani).TotalSeconds > 1.5)
                {
                    sonTahminler.Clear();     // kişi gitti, yeni müşteri temiz başlasın
                    kararliSonuc = null;
                    sonOrtalama = -1f;
                }
                return kararliSonuc;
            }

            sonYuzZamani = DateTime.Now;
            sonTahminler.Enqueue(enBuyuk.ErkekOlasilik);
            while (sonTahminler.Count > PencereBoyu) sonTahminler.Dequeue();

            if (sonTahminler.Count < 10) return kararliSonuc;   // yeterli kare yok

            float ort = sonTahminler.Average();
            sonOrtalama = ort;

            if (kararliSonuc == null)
            {
                if (ort >= 0.65f) kararliSonuc = "Erkek";
                else if (ort <= 0.35f) kararliSonuc = "Kadın";
            }
            else if (kararliSonuc == "Erkek" && ort <= 0.25f)
            {
                kararliSonuc = "Kadın";
            }
            else if (kararliSonuc == "Kadın" && ort >= 0.75f)
            {
                kararliSonuc = "Erkek";
            }

            if (kararliSonuc != null) KameraDurumu.Guncelle(kararliSonuc, kararliSonuc == "Erkek" ? ort : 1f - ort);
            return kararliSonuc;
        }

        private static YuzSonucu EnBuyukYuz(List<YuzSonucu> yuzler)
        {
            return yuzler.OrderByDescending(y => y.Kutu.Width * y.Kutu.Height).FirstOrDefault();
        }

        // ================== ÇİZİM ==================
        private void Ciz(Bitmap bmp, List<YuzSonucu> yuzler)
        {
            using (Graphics g = Graphics.FromImage(bmp))
            using (var font = new Font("Segoe UI", 12F, FontStyle.Bold))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                foreach (var y in yuzler)
                {
                    Color renk = Renk(y.Cinsiyet);
                    using (var pen = new Pen(renk, 3)) g.DrawRectangle(pen, y.Kutu);

                    string yazi = $"{y.Cinsiyet}  %{y.Guven * 100:0}  ·  ~{y.Yas} yaş";
                    SizeF boyut = g.MeasureString(yazi, font);
                    var etiket = new RectangleF(y.Kutu.X - 1.5f, y.Kutu.Y - boyut.Height - 4, boyut.Width + 10, boyut.Height + 4);
                    if (etiket.Y < 0) etiket.Y = y.Kutu.Bottom + 2;

                    using (var b = new SolidBrush(renk)) g.FillRectangle(b, etiket);
                    g.DrawString(yazi, font, Brushes.White, etiket.X + 5, etiket.Y + 2);
                }
            }
        }

        private static Color Renk(string cinsiyet)
        {
            return cinsiyet == "Erkek" ? ErkekRenk : KadinRenk;
        }

        // Arka plan iş parçacığından arayüzü güvenle güncelle
        private bool UI(Action islem)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated) return false;
                BeginInvoke(islem);
                return true;
            }
            catch { return false; }
        }
    }
}