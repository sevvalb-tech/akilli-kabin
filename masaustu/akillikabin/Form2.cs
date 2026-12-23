using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace akillikabin
{
    public partial class Form2 : UserControl
    {
        private DateTimePicker dtpTarih;
        private Button btnTemizle;
        private Label lblBilgi;
        private Panel pnlHarita;

        // ---------- Plan nesneleri ----------
        private class Askilik
        {
            public string Ad; public Rectangle Alan;
            public Askilik(string ad, int x, int y, int w) { Ad = ad; Alan = new Rectangle(x, y, w, 26); }
        }

        private class Masa
        {
            public string Ad; public Point Merkez; public int R;
            public Masa(string ad, int x, int y, int r) { Ad = ad; Merkez = new Point(x, y); R = r; }
        }

        private class ReyonBolgesi
        {
            public int ReyonId;
            public string Ad;
            public Rectangle Alan;
            public List<Askilik> Askiliklar = new List<Askilik>();
            public List<Masa> Masalar = new List<Masa>();
            public List<Point> Mankenler = new List<Point>();

            public Rectangle Baslik { get { return new Rectangle(Alan.X + 20, Alan.Y + 10, Alan.Width - 40, 34); } }
            public Point SisMerkezi { get { return new Point(Alan.X + Alan.Width / 2, Alan.Y + Alan.Height / 2 + 10); } }
        }

        private class GunlukYogunluk
        {
            public int ErkekSayisi { get; set; }
            public int KadinSayisi { get; set; }
        }

        private List<ReyonBolgesi> bolgeler = new List<ReyonBolgesi>();
        private Dictionary<int, GunlukYogunluk> aktifGunVerisi = null;

        // Harita mantıksal boyutu (pencereye göre ölçeklenir)
        private const float TuvalG = 1100f;
        private const float TuvalY = 700f;
        private static readonly Rectangle Magaza = new Rectangle(40, 40, 1020, 600);

        // Siyah-beyaz plan paleti (renk sadece sis bulutlarında)
        private static readonly Color Gri1 = Color.FromArgb(51, 65, 85);     // en koyu
        private static readonly Color Gri2 = Color.FromArgb(100, 116, 139);
        private static readonly Color Gri3 = Color.FromArgb(148, 163, 184);
        private static readonly Color Gri4 = Color.FromArgb(203, 213, 225);
        private static readonly Color Gri5 = Color.FromArgb(226, 232, 240);  // en açık

        private readonly Font fBaslik = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        private readonly Font fKabin = new Font("Segoe UI", 8F, FontStyle.Bold);
        private readonly Font fSayi = new Font("Segoe UI", 8F, FontStyle.Bold);
        private readonly Font fKucuk = new Font("Segoe UI", 7.5F);
        private readonly Font fKucukKalin = new Font("Segoe UI", 7.5F, FontStyle.Bold);

        public Form2()
        {
            this.BackColor = Color.FromArgb(245, 246, 248);
            this.Dock = DockStyle.Fill;

            ArayuzuOlustur();
            MagazaPlaniniTanimla();
            GuvenliYukle(DateTime.Today);
        }

        // ================== ÜST PANEL ==================
        private void ArayuzuOlustur()
        {
            Panel ustPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(15, 12, 15, 12)
            };

            Label lblSecim = new Label
            {
                Text = "Analiz Tarihi Seçin:",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 19)
            };

            dtpTarih = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Font = new Font("Segoe UI", 10F),
                Width = 140,
                Location = new Point(165, 16),
                ShowCheckBox = true,
                Checked = true,
                Value = DateTime.Today
            };
            dtpTarih.ValueChanged += DtpTarih_ValueChanged;

            btnTemizle = new Button
            {
                Text = "Planı Sıfırla (Renksiz)",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                BackColor = Color.FromArgb(90, 98, 106),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(165, 32),
                Location = new Point(320, 14)
            };
            btnTemizle.Click += (s, e) =>
            {
                dtpTarih.Checked = false;
                aktifGunVerisi = null;
                lblBilgi.Text = "Durum: Tarih seçimi kaldırıldı. Kat planı nötr modda.";
                pnlHarita.Invalidate();
            };

            lblBilgi = new Label
            {
                Text = "Veritabanından yükleniyor...",
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = Color.FromArgb(60, 60, 60),
                AutoSize = true,
                Location = new Point(505, 20)
            };

            ustPanel.Controls.Add(lblSecim);
            ustPanel.Controls.Add(dtpTarih);
            ustPanel.Controls.Add(btnTemizle);
            ustPanel.Controls.Add(lblBilgi);

            pnlHarita = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(238, 240, 243)
            };

            typeof(Panel).InvokeMember("DoubleBuffered",
                System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, pnlHarita, new object[] { true });

            pnlHarita.Paint += PnlHarita_Paint;
            pnlHarita.Resize += (s, e) => pnlHarita.Invalidate();

            this.Controls.Add(pnlHarita);
            this.Controls.Add(ustPanel);
        }

        // ================== MAĞAZA PLANI ==================
        private void MagazaPlaniniTanimla()
        {
            // ReyonId'ler veritabanıyla aynı (1: Kadın, 2: Erkek, 3: Dış, 4: İç, 5: Çocuk)

            var erkek = new ReyonBolgesi { ReyonId = 2, Ad = "Reyon 2: Erkek Giyim", Alan = new Rectangle(90, 100, 280, 200) };
            erkek.Askiliklar.Add(new Askilik("Gömlek", 110, 158, 112));
            erkek.Askiliklar.Add(new Askilik("Pantolon", 238, 158, 112));
            erkek.Askiliklar.Add(new Askilik("Tişört & Polo", 110, 196, 240));
            erkek.Mankenler.AddRange(new[] { new Point(128, 252), new Point(162, 252), new Point(196, 252) });
            erkek.Masalar.Add(new Masa("Kazak", 300, 250, 24));

            var dis = new ReyonBolgesi { ReyonId = 3, Ad = "Reyon 3: Dış Giyim", Alan = new Rectangle(90, 330, 280, 200) };
            dis.Askiliklar.Add(new Askilik("Mont", 110, 388, 112));
            dis.Askiliklar.Add(new Askilik("Kaban", 238, 388, 112));
            dis.Askiliklar.Add(new Askilik("Ceket & Blazer", 110, 426, 240));
            dis.Mankenler.AddRange(new[] { new Point(128, 482), new Point(162, 482) });
            dis.Masalar.Add(new Masa("Atkı", 300, 480, 24));

            var cocuk = new ReyonBolgesi { ReyonId = 5, Ad = "Reyon 5: Çocuk Giyim", Alan = new Rectangle(430, 250, 240, 200) };
            cocuk.Masalar.Add(new Masa("Bebek", 495, 345, 30));
            cocuk.Masalar.Add(new Masa("Kız", 605, 345, 30));
            cocuk.Mankenler.Add(new Point(550, 345));
            cocuk.Askiliklar.Add(new Askilik("Erkek Çocuk", 450, 398, 200));

            var kadin = new ReyonBolgesi { ReyonId = 1, Ad = "Reyon 1: Kadın Giyim", Alan = new Rectangle(730, 100, 300, 200) };
            kadin.Askiliklar.Add(new Askilik("Elbise", 750, 158, 122));
            kadin.Askiliklar.Add(new Askilik("Bluz & Gömlek", 888, 158, 122));
            kadin.Askiliklar.Add(new Askilik("Etek", 750, 196, 122));
            kadin.Askiliklar.Add(new Askilik("Triko", 888, 196, 122));
            kadin.Mankenler.AddRange(new[] { new Point(768, 252), new Point(802, 252), new Point(836, 252) });
            kadin.Masalar.Add(new Masa("Takı", 930, 250, 20));
            kadin.Masalar.Add(new Masa("Çanta", 985, 250, 24));

            var ic = new ReyonBolgesi { ReyonId = 4, Ad = "Reyon 4: İç Giyim", Alan = new Rectangle(730, 330, 300, 200) };
            ic.Askiliklar.Add(new Askilik("Pijama", 750, 388, 122));
            ic.Askiliklar.Add(new Askilik("Çorap", 888, 388, 122));
            ic.Askiliklar.Add(new Askilik("İç Çamaşırı", 750, 426, 260));
            ic.Masalar.Add(new Masa("Spor", 790, 482, 22));
            ic.Masalar.Add(new Masa("Mayo", 870, 482, 22));
            ic.Mankenler.AddRange(new[] { new Point(960, 482), new Point(994, 482) });

            bolgeler.AddRange(new[] { erkek, dis, cocuk, kadin, ic });
        }

        // ================== VERİ ==================
        private void GuvenliYukle(DateTime gun)
        {
            try { VeritabanindanYukle(gun); }
            catch (Exception ex)
            {
                aktifGunVerisi = null;
                lblBilgi.Text = "Veritabanına bağlanılamadı: " + ex.Message;
                pnlHarita.Invalidate();
            }
        }

        private void VeritabanindanYukle(DateTime secilenGun)
        {
            string sql = @"
                SELECT 
                    u.ReyonId,
                    SUM(CASE WHEN s.MusteriCinsiyeti = N'Erkek' THEN 1 ELSE 0 END) AS ErkekSayisi,
                    SUM(CASE WHEN s.MusteriCinsiyeti = N'Kadın' THEN 1 ELSE 0 END) AS KadinSayisi
                FROM Satislar s
                INNER JOIN Urunler u ON s.RFID_UID = u.RFID_UID
                WHERE s.SatisZamani >= @gun AND s.SatisZamani < DATEADD(day, 1, @gun)
                GROUP BY u.ReyonId;";

            var sonuc = new Dictionary<int, GunlukYogunluk>();
            using (SqlConnection conn = new SqlConnection(DbAyar.Baglanti))
            using (SqlCommand cmd = new SqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@gun", secilenGun.Date);
                conn.Open();
                using (SqlDataReader dr = cmd.ExecuteReader())
                {
                    while (dr.Read())
                    {
                        int reyonId = Convert.ToInt32(dr["ReyonId"]);
                        sonuc[reyonId] = new GunlukYogunluk
                        {
                            ErkekSayisi = Convert.ToInt32(dr["ErkekSayisi"]),
                            KadinSayisi = Convert.ToInt32(dr["KadinSayisi"])
                        };
                    }
                }
            }

            if (sonuc.Count > 0)
            {
                aktifGunVerisi = sonuc;
                lblBilgi.Text = $"Seçili Tarih: {secilenGun:dd.MM.yyyy} — SQL Server canlı reyona göre cinsiyet yoğunlukları aktif.";
            }
            else
            {
                aktifGunVerisi = null;
                lblBilgi.Text = $"Seçili Tarih: {secilenGun:dd.MM.yyyy} — Bu tarihte satış kaydı bulunamadı.";
            }

            pnlHarita.Invalidate();
        }

        private void DtpTarih_ValueChanged(object sender, EventArgs e)
        {
            if (!dtpTarih.Checked)
            {
                aktifGunVerisi = null;
                lblBilgi.Text = "Durum: Tarih seçilmedi. Kat planı renksiz modda.";
                pnlHarita.Invalidate();
            }
            else
            {
                GuvenliYukle(dtpTarih.Value.Date);
            }
        }

        // ================== ÇİZİM ==================
        private void PnlHarita_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            float olcek = Math.Min(pnlHarita.ClientSize.Width / TuvalG, pnlHarita.ClientSize.Height / TuvalY);
            if (olcek <= 0) return;
            olcek = Math.Min(olcek, 1.3f);
            g.TranslateTransform((pnlHarita.ClientSize.Width - TuvalG * olcek) / 2f,
                                 (pnlHarita.ClientSize.Height - TuvalY * olcek) / 2f);
            g.ScaleTransform(olcek, olcek);

            ZeminVeKoridorlar(g);
            BolgeAlanlari(g);
            if (aktifGunVerisi != null) Sisler(g);
            DuvarRaflari(g);
            Kabinler(g);
            foreach (var b in bolgeler) BolgeDetaylari(g, b);
            KampanyaMasasi(g);
            KasaVeSira(g);
            Bitkiler(g);
            Rozetler(g);
            DuvarVeGiris(g);
            Lejant(g);
        }

        private void ZeminVeKoridorlar(Graphics g)
        {
            using (SolidBrush zemin = new SolidBrush(Color.FromArgb(250, 250, 252)))
                g.FillRectangle(zemin, Magaza);

            using (Pen karoPen = new Pen(Color.FromArgb(232, 235, 240), 1))
            {
                for (int x = Magaza.Left + 45; x < Magaza.Right; x += 45)
                    g.DrawLine(karoPen, x, Magaza.Top, x, Magaza.Bottom);
                for (int y = Magaza.Top + 45; y < Magaza.Bottom; y += 45)
                    g.DrawLine(karoPen, Magaza.Left, y, Magaza.Right, y);
            }

            // Ana koridorlar
            using (SolidBrush kor = new SolidBrush(Color.FromArgb(150, 236, 239, 243)))
            {
                g.FillRectangle(kor, Magaza.Left, 540, Magaza.Width, 36);
                g.FillRectangle(kor, 380, 120, 40, 420);
                g.FillRectangle(kor, 680, 120, 40, 420);
            }
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var b = new SolidBrush(Gri3))
                g.DrawString("A N A    K O R İ D O R", fKucukKalin, b, new RectangleF(420, 540, 260, 36), sf);
        }

        private void BolgeAlanlari(Graphics g)
        {
            using (var fill = new SolidBrush(Color.FromArgb(12, 15, 23, 42)))
            using (var pen = new Pen(Gri3, 1.5f) { DashStyle = DashStyle.Dash })
            {
                foreach (var b in bolgeler)
                {
                    g.FillRectangle(fill, b.Alan);
                    g.DrawRectangle(pen, b.Alan);
                }
            }
        }

        private void Sisler(Graphics g)
        {
            g.SetClip(Magaza);
            foreach (var b in bolgeler)
            {
                if (!aktifGunVerisi.TryGetValue(b.ReyonId, out GunlukYogunluk veri)) continue;
                Point m = b.SisMerkezi;
                if (veri.ErkekSayisi > 0)
                    SisBulutuCiz(g, new Point(m.X - 18, m.Y), veri.ErkekSayisi, Color.FromArgb(0, 145, 255));
                if (veri.KadinSayisi > 0)
                    SisBulutuCiz(g, new Point(m.X + 18, m.Y), veri.KadinSayisi, Color.FromArgb(245, 55, 155));
            }
            g.ResetClip();
        }

        private void SisBulutuCiz(Graphics g, Point merkez, int yogunlukSayisi, Color anaRenk)
        {
            int yaricap = Math.Min(140, Math.Max(65, 60 + (yogunlukSayisi * 18)));
            int alfa = Math.Min(210, Math.Max(95, 85 + (yogunlukSayisi * 25)));

            Rectangle bulutAlani = new Rectangle(merkez.X - yaricap, merkez.Y - yaricap, yaricap * 2, yaricap * 2);

            using (GraphicsPath yol = new GraphicsPath())
            {
                yol.AddEllipse(bulutAlani);
                using (PathGradientBrush sisFircasi = new PathGradientBrush(yol))
                {
                    sisFircasi.CenterPoint = new PointF(merkez.X, merkez.Y);
                    sisFircasi.CenterColor = Color.FromArgb(alfa, anaRenk);
                    sisFircasi.SurroundColors = new Color[] { Color.FromArgb(0, anaRenk) };
                    g.FillPath(sisFircasi, yol);
                }
            }
        }

        private void DuvarRaflari(Graphics g)
        {
            AskilikCiz(g, new Askilik("Aksesuar Duvarı", 60, 46, 260));
            AskilikCiz(g, new Askilik("Ayakkabı Duvarı", 800, 46, 240));

            DikeyRafCiz(g, new Rectangle(48, 110, 24, 420), "ÇANTA & KEMER");
            DikeyRafCiz(g, new Rectangle(1032, 110, 22, 420), "GÖZLÜK & SAAT");
        }

        private void DikeyRafCiz(Graphics g, Rectangle r, string ad)
        {
            using (var fill = new SolidBrush(Gri5))
            using (var pen = new Pen(Gri2, 1.2f))
            {
                g.FillRectangle(fill, r);
                g.DrawRectangle(pen, r);
            }

            // Raftaki ürün kutucukları
            Color[] tonlar = { Gri3, Gri4, Gri2 };
            int i = 0;
            for (int y = r.Y + 6; y < r.Bottom - 10; y += 16, i++)
            {
                if (y > r.Y + r.Height / 2 - 55 && y < r.Y + r.Height / 2 + 55) continue;   // yazıya yer bırak
                using (var b = new SolidBrush(tonlar[i % tonlar.Length]))
                    g.FillRectangle(b, r.X + 5, y, r.Width - 10, 9);
            }

            GraphicsState st = g.Save();
            g.TranslateTransform(r.X + r.Width / 2f, r.Y + r.Height / 2f);
            g.RotateTransform(-90);
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var b = new SolidBrush(Gri1))
                g.DrawString(ad, fKucukKalin, b, new RectangleF(-60, -10, 120, 20), sf);
            g.Restore(st);
        }

        private void Kabinler(Graphics g)
        {
            using (SolidBrush kabinBrush = new SolidBrush(Color.FromArgb(228, 232, 238)))
            using (Pen duvarPen = new Pen(Color.FromArgb(75, 85, 99), 2.5f))
            using (Pen perdePen = new Pen(Gri3, 2f) { DashStyle = DashStyle.Dash })
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                for (int i = 0; i < 5; i++)
                {
                    Rectangle kabin = new Rectangle(400 + (i * 64), 42, 64, 72);
                    g.FillRectangle(kabinBrush, kabin);
                    g.DrawRectangle(duvarPen, kabin);
                    g.DrawLine(perdePen, kabin.X + 6, kabin.Bottom - 8, kabin.Right - 6, kabin.Bottom - 8);
                    g.DrawString($"KABİN {i + 1}", fKabin, Brushes.DimGray, new RectangleF(kabin.X, kabin.Y, kabin.Width, kabin.Height - 12), sf);
                }

                // Bekleme bankı
                using (var bank = new SolidBrush(Gri4))
                    g.FillRectangle(bank, 470, 128, 180, 12);
                using (var pen = new Pen(Gri2, 1))
                    g.DrawRectangle(pen, 470, 128, 180, 12);
                g.DrawString("Bekleme Alanı", fKucuk, Brushes.Gray, new RectangleF(470, 142, 180, 14), sf);
            }
        }

        private void BolgeDetaylari(Graphics g, ReyonBolgesi b)
        {
            // Reyon başlık plakası
            Rectangle h = b.Baslik;
            using (SolidBrush rafBrush = new SolidBrush(Color.FromArgb(220, 224, 230)))
            using (Pen rafPen = new Pen(Color.FromArgb(80, 90, 105), 2))
            using (SolidBrush rafYaziBrush = new SolidBrush(Color.FromArgb(45, 55, 72)))
            using (SolidBrush serit = new SolidBrush(Gri1))
            {
                g.FillRectangle(rafBrush, h);
                g.FillRectangle(serit, h.X, h.Y, 6, h.Height);
                g.DrawRectangle(rafPen, h);
                g.DrawString(b.Ad, fBaslik, rafYaziBrush, h.X + 14, h.Y + 10);
            }

            foreach (var a in b.Askiliklar) AskilikCiz(g, a);
            foreach (var m in b.Masalar) MasaCiz(g, m);
            foreach (var p in b.Mankenler) MankenCiz(g, p);
        }

        private void AskilikCiz(Graphics g, Askilik a)
        {
            Rectangle r = a.Alan;
            using (var fill = new SolidBrush(Color.FromArgb(240, 242, 245)))
            using (var pen = new Pen(Gri3, 1.2f))
            using (var boru = new Pen(Gri2, 1.5f))
            {
                g.FillRectangle(fill, r);
                g.DrawRectangle(pen, r);
                g.DrawLine(boru, r.X + 4, r.Y + 14, r.Right - 4, r.Y + 14);   // askı borusu
            }

            // Asılı kıyafetler (gri tonlar)
            Color[] tonlar = { Gri1, Gri3, Gri2, Gri4, Color.FromArgb(71, 85, 105) };
            Pen[] kalemler = new Pen[tonlar.Length];
            for (int k = 0; k < tonlar.Length; k++) kalemler[k] = new Pen(tonlar[k], 3f);

            int i = 0;
            for (int x = r.X + 6; x < r.Right - 4; x += 5, i++)
                g.DrawLine(kalemler[(i * 3 + i / 4) % kalemler.Length], x, r.Y + 14, x, r.Bottom - 2);

            foreach (var k in kalemler) k.Dispose();

            using (var b = new SolidBrush(Gri1))
                g.DrawString(a.Ad, fKucukKalin, b, r.X + 4, r.Y);
        }

        private void MasaCiz(Graphics g, Masa m)
        {
            var r = new Rectangle(m.Merkez.X - m.R, m.Merkez.Y - m.R, m.R * 2, m.R * 2);
            using (var fill = new SolidBrush(Gri5))
            using (var pen = new Pen(Gri2, 1.5f))
            {
                g.FillEllipse(fill, r);
                g.DrawEllipse(pen, r);
            }

            // Masadaki katlanmış ürünler
            using (var b1 = new SolidBrush(Gri2))
            using (var b2 = new SolidBrush(Gri3))
            {
                g.FillRectangle(b1, m.Merkez.X - 11, m.Merkez.Y - m.R + 6, 9, 6);
                g.FillRectangle(b2, m.Merkez.X + 2, m.Merkez.Y - m.R + 6, 9, 6);
            }

            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var b = new SolidBrush(Gri1))
                g.DrawString(m.Ad, fKucukKalin, b, new RectangleF(r.X - 10, r.Y + 6, r.Width + 20, r.Height), sf);
        }

        private void MankenCiz(Graphics g, Point p)
        {
            using (var govde = new SolidBrush(Gri4))
            using (var bas = new SolidBrush(Gri3))
            using (var pen = new Pen(Gri2, 1))
            {
                g.FillEllipse(govde, p.X - 11, p.Y - 7, 22, 14);   // omuzlar
                g.DrawEllipse(pen, p.X - 11, p.Y - 7, 22, 14);
                g.FillEllipse(bas, p.X - 5, p.Y - 5, 10, 10);       // baş
            }
        }

        private void KampanyaMasasi(Graphics g)
        {
            var r = new Rectangle(450, 468, 200, 40);
            using (var fill = new SolidBrush(Color.White))
            using (var pen = new Pen(Gri1, 2))
            {
                g.FillRectangle(fill, r);
                g.DrawRectangle(pen, r);
            }
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var b = new SolidBrush(Gri1))
                g.DrawString("★  YENİ SEZON / KAMPANYA  ★", fKucukKalin, b, r, sf);
        }

        private void KasaVeSira(Graphics g)
        {
            // Sıra bariyeri
            Point[] direkler = { new Point(745, 592), new Point(795, 592), new Point(745, 626), new Point(795, 626) };
            using (var ip = new Pen(Gri2, 2))
            {
                g.DrawLine(ip, direkler[0], direkler[1]);
                g.DrawLine(ip, direkler[2], direkler[3]);
            }
            using (var d = new SolidBrush(Gri1))
                foreach (var p in direkler) g.FillEllipse(d, p.X - 4, p.Y - 4, 8, 8);
            g.DrawString("SIRA", fKucukKalin, Brushes.Gray, 754, 603);

            // Kasa
            Rectangle kasaAlani = new Rectangle(830, 585, 200, 42);
            using (SolidBrush kasaBrush = new SolidBrush(Color.FromArgb(215, 222, 230)))
            using (Pen kasaPen = new Pen(Color.FromArgb(90, 100, 115), 2))
            using (SolidBrush kasaYaziBrush = new SolidBrush(Color.FromArgb(55, 65, 81)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.FillRectangle(kasaBrush, kasaAlani);
                g.DrawRectangle(kasaPen, kasaAlani);
                g.DrawString("KASA / SELF-CHECKOUT", fBaslik, kasaYaziBrush, kasaAlani, sf);
            }
        }

        private void Bitkiler(Graphics g)
        {
            Point[] yerler = { new Point(360, 64), new Point(760, 64), new Point(66, 612), new Point(1040, 560) };
            using (var dis = new SolidBrush(Gri4))
            using (var ic = new SolidBrush(Gri3))
            using (var saksi = new Pen(Gri2, 2))
            {
                foreach (var p in yerler)
                {
                    g.DrawEllipse(saksi, p.X - 13, p.Y - 13, 26, 26);
                    g.FillEllipse(dis, p.X - 11, p.Y - 11, 22, 22);
                    g.FillEllipse(ic, p.X - 6, p.Y - 8, 10, 10);
                    g.FillEllipse(ic, p.X - 2, p.Y - 1, 9, 9);
                }
            }
        }

        private void Rozetler(Graphics g)
        {
            if (aktifGunVerisi == null) return;

            foreach (var b in bolgeler)
            {
                if (!aktifGunVerisi.TryGetValue(b.ReyonId, out GunlukYogunluk veri)) continue;

                string etiket = $"Erkek: {veri.ErkekSayisi} | Kadın: {veri.KadinSayisi}";
                SizeF boyut = g.MeasureString(etiket, fSayi);
                float cx = b.SisMerkezi.X;
                float cy = b.Alan.Bottom - 12;
                RectangleF rozet = new RectangleF(cx - (boyut.Width / 2) - 5, cy - 10, boyut.Width + 10, 20);

                using (SolidBrush rozetBg = new SolidBrush(Color.FromArgb(240, 255, 255, 255)))
                using (Pen rozetSinir = new Pen(Color.FromArgb(180, 190, 200), 1))
                {
                    g.FillRectangle(rozetBg, rozet);
                    g.DrawRectangle(rozetSinir, rozet.X, rozet.Y, rozet.Width, rozet.Height);
                }
                g.DrawString(etiket, fSayi, Brushes.Black, rozet.X + 5, rozet.Y + 3);
            }
        }

        private void DuvarVeGiris(Graphics g)
        {
            using (Pen anaDuvarPen = new Pen(Color.FromArgb(55, 65, 81), 5))
                g.DrawRectangle(anaDuvarPen, Magaza);

            // Giriş boşluğu
            using (SolidBrush kapiBosluk = new SolidBrush(Color.FromArgb(250, 250, 252)))
                g.FillRectangle(kapiBosluk, 180, Magaza.Bottom - 5, 120, 10);

            // Açılan çift kapı
            using (Pen kapiPen = new Pen(Gri2, 1.5f) { DashStyle = DashStyle.Dash })
            {
                g.DrawLine(kapiPen, 180, Magaza.Bottom, 180, Magaza.Bottom - 60);
                g.DrawLine(kapiPen, 300, Magaza.Bottom, 300, Magaza.Bottom - 60);
                g.DrawArc(kapiPen, 120, Magaza.Bottom - 60, 120, 120, 270, 90);
                g.DrawArc(kapiPen, 240, Magaza.Bottom - 60, 120, 120, 180, 90);
            }

            // Güvenlik (alarm) kapıları
            using (var guv = new SolidBrush(Gri2))
            {
                g.FillRectangle(guv, 166, Magaza.Bottom - 38, 8, 34);
                g.FillRectangle(guv, 306, Magaza.Bottom - 38, 8, 34);
            }

            g.DrawString("MAĞAZA GİRİŞİ", fBaslik, Brushes.DimGray, 192, Magaza.Bottom + 8);
        }

        private void Lejant(Graphics g)
        {
            float y = Magaza.Bottom + 30;
            using (SolidBrush mavi = new SolidBrush(Color.FromArgb(180, 0, 145, 255)))
            using (SolidBrush pembe = new SolidBrush(Color.FromArgb(180, 245, 55, 155)))
            {
                g.FillEllipse(mavi, 640, y, 14, 14);
                g.DrawString("Erkek Müşteri Yoğunluğu", fBaslik, Brushes.DimGray, 660, y - 1);

                g.FillEllipse(pembe, 840, y, 14, 14);
                g.DrawString("Kadın Müşteri Yoğunluğu", fBaslik, Brushes.DimGray, 860, y - 1);
            }
        }
    }
}