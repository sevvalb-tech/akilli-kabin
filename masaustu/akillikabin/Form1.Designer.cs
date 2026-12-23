namespace akillikabin
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.btnBaglan = new System.Windows.Forms.Button();
            this.lblDurum = new System.Windows.Forms.Label();
            this.lblAdres = new System.Windows.Forms.Label();
            this.txtBaglanti = new System.Windows.Forms.TextBox();
            this.lstCanliLoglar = new System.Windows.Forms.ListBox();
            this.btnAnalizEt = new System.Windows.Forms.Button();
            this.btnPanel = new System.Windows.Forms.Button();
            this.btnKamera = new System.Windows.Forms.Button();
            this.btnSatis = new System.Windows.Forms.Button();
            this.dgvAnaliz = new System.Windows.Forms.DataGridView();
            ((System.ComponentModel.ISupportInitialize)(this.dgvAnaliz)).BeginInit();
            this.SuspendLayout();

            // btnBaglan
            this.btnBaglan.BackColor = System.Drawing.Color.SeaGreen;
            this.btnBaglan.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnBaglan.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold);
            this.btnBaglan.ForeColor = System.Drawing.Color.White;
            this.btnBaglan.Location = new System.Drawing.Point(20, 15);
            this.btnBaglan.Name = "btnBaglan";
            this.btnBaglan.Size = new System.Drawing.Size(140, 35);
            this.btnBaglan.Text = "Bağlan";
            this.btnBaglan.Click += new System.EventHandler(this.btnBaglan_Click);

            // btnSatis
            this.btnSatis.BackColor = System.Drawing.Color.FromArgb(217, 119, 6);
            this.btnSatis.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnSatis.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold);
            this.btnSatis.ForeColor = System.Drawing.Color.White;
            this.btnSatis.Location = new System.Drawing.Point(175, 15);
            this.btnSatis.Name = "btnSatis";
            this.btnSatis.Size = new System.Drawing.Size(200, 35);
            this.btnSatis.Text = "Satış Modunu Aç";
            this.btnSatis.Click += new System.EventHandler(this.btnSatis_Click);

            // btnAnalizEt
            this.btnAnalizEt.BackColor = System.Drawing.Color.RoyalBlue;
            this.btnAnalizEt.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnAnalizEt.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold);
            this.btnAnalizEt.ForeColor = System.Drawing.Color.White;
            this.btnAnalizEt.Location = new System.Drawing.Point(490, 15);
            this.btnAnalizEt.Name = "btnAnalizEt";
            this.btnAnalizEt.Size = new System.Drawing.Size(160, 35);
            this.btnAnalizEt.Text = "KDS Analizi Yap";
            this.btnAnalizEt.Click += new System.EventHandler(this.btnAnalizEt_Click);

            // btnPanel
            this.btnPanel.BackColor = System.Drawing.Color.FromArgb(30, 41, 59);
            this.btnPanel.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnPanel.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold);
            this.btnPanel.ForeColor = System.Drawing.Color.White;
            this.btnPanel.Location = new System.Drawing.Point(665, 15);
            this.btnPanel.Name = "btnPanel";
            this.btnPanel.Size = new System.Drawing.Size(160, 35);
            this.btnPanel.Text = "Yönetici Paneli";
            this.btnPanel.Click += new System.EventHandler(this.btnPanel_Click);

            // btnKamera
            this.btnKamera.BackColor = System.Drawing.Color.FromArgb(124, 58, 237);
            this.btnKamera.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnKamera.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold);
            this.btnKamera.ForeColor = System.Drawing.Color.White;
            this.btnKamera.Location = new System.Drawing.Point(840, 15);
            this.btnKamera.Name = "btnKamera";
            this.btnKamera.Size = new System.Drawing.Size(160, 35);
            this.btnKamera.Text = "Cinsiyet Kamerası";
            this.btnKamera.Click += new System.EventHandler(this.btnKamera_Click);

            // lstCanliLoglar
            this.lstCanliLoglar.Font = new System.Drawing.Font("Consolas", 9F);
            this.lstCanliLoglar.FormattingEnabled = true;
            this.lstCanliLoglar.ItemHeight = 14;
            this.lstCanliLoglar.Location = new System.Drawing.Point(20, 65);
            this.lstCanliLoglar.Name = "lstCanliLoglar";
            this.lstCanliLoglar.HorizontalScrollbar = true;
            this.lstCanliLoglar.Size = new System.Drawing.Size(450, 466);

            // dgvAnaliz
            this.dgvAnaliz.AllowUserToAddRows = false;
            this.dgvAnaliz.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.dgvAnaliz.BackgroundColor = System.Drawing.Color.White;
            this.dgvAnaliz.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this.dgvAnaliz.Location = new System.Drawing.Point(490, 65);
            this.dgvAnaliz.Name = "dgvAnaliz";
            this.dgvAnaliz.ReadOnly = true;
            this.dgvAnaliz.Size = new System.Drawing.Size(600, 466);

            // lblAdres
            this.lblAdres.AutoSize = true;
            this.lblAdres.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold);
            this.lblAdres.Location = new System.Drawing.Point(20, 548);
            this.lblAdres.Name = "lblAdres";
            this.lblAdres.Text = "COM veya IP:";

            // txtBaglanti
            this.txtBaglanti.Font = new System.Drawing.Font("Segoe UI", 10F);
            this.txtBaglanti.Location = new System.Drawing.Point(125, 544);
            this.txtBaglanti.Name = "txtBaglanti";
            this.txtBaglanti.Size = new System.Drawing.Size(150, 25);
            this.txtBaglanti.Text = "COM3";

            // lblDurum
            this.lblDurum.AutoSize = true;
            this.lblDurum.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold);
            this.lblDurum.Location = new System.Drawing.Point(295, 547);
            this.lblDurum.Name = "lblDurum";
            this.lblDurum.Text = "Durum: Bağlı Değil";

            // Form1
            this.ClientSize = new System.Drawing.Size(1110, 580);
            this.Controls.Add(this.dgvAnaliz);
            this.Controls.Add(this.btnKamera);
            this.Controls.Add(this.btnPanel);
            this.Controls.Add(this.btnAnalizEt);
            this.Controls.Add(this.btnSatis);
            this.Controls.Add(this.lstCanliLoglar);
            this.Controls.Add(this.lblDurum);
            this.Controls.Add(this.txtBaglanti);
            this.Controls.Add(this.lblAdres);
            this.Controls.Add(this.btnBaglan);
            this.Name = "Form1";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Akıllı Kabin ve Karar Destek Sistemi";
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.Form1_FormClosing);
            ((System.ComponentModel.ISupportInitialize)(this.dgvAnaliz)).EndInit();
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private System.Windows.Forms.Button btnBaglan;
        private System.Windows.Forms.Label lblDurum;
        private System.Windows.Forms.Label lblAdres;
        private System.Windows.Forms.TextBox txtBaglanti;
        private System.Windows.Forms.ListBox lstCanliLoglar;
        private System.Windows.Forms.Button btnAnalizEt;
        private System.Windows.Forms.Button btnPanel;
        private System.Windows.Forms.Button btnKamera;
        private System.Windows.Forms.Button btnSatis;
        private System.Windows.Forms.DataGridView dgvAnaliz;
    }
}