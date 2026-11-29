using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Data.Sqlite;
using System.Text;

namespace SurtasYedekParca
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            
            if (!File.Exists("ayarlar.ini"))
            {
                using var setupForm = new SetupForm();
                if (setupForm.ShowDialog() != DialogResult.OK) return;
            }

            Application.Run(new Form1());
        }
    }

    // ================= MODERN KURULUM EKRANI =================
    public class SetupForm : Form
    {
        private RadioButton rbSunucu, rbKullanici;
        private TextBox txtSunucuAdi;
        private Button btnTamam;
        private Label lblBilgi, lblOrnek;

        public SetupForm()
        {
            Text = "Surtaş Otomotiv - Sistem Kurulumu";
            Width = 480; Height = 360;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Font = new Font("Segoe UI", 9);
            BackColor = Color.FromArgb(245, 246, 250);

            var pnlHeader = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.FromArgb(30, 60, 114) };
            pnlHeader.Controls.Add(new Label { Text = "SİSTEM KURULUMU", ForeColor = Color.White, Font = new Font("Segoe UI", 12, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });

            var lblSoru = new Label { Text = "Lütfen bu bilgisayarın rolünü seçin:", Left = 20, Top = 70, AutoSize = true, Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = Color.FromArgb(50, 50, 50) };
            
            rbSunucu = new RadioButton { Text = "Bu Bilgisayar SUNUCU (Verileri Tutar)", Left = 30, Top = 105, AutoSize = true, Checked = true };
            rbKullanici = new RadioButton { Text = "Bu Bilgisayar KULLANICI (Ağdan Bağlanır)", Left = 30, Top = 135, AutoSize = true };

            lblBilgi = new Label { Text = "Sunucu Bilgisayarın Adı veya IP Adresi:", Left = 30, Top = 175, AutoSize = true, Visible = false, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            txtSunucuAdi = new TextBox { Left = 30, Top = 198, Width = 400, Visible = false, Text = "SUNUCU-PC", Font = new Font("Segoe UI", 10) };
            lblOrnek = new Label { Text = "Örnek: 192.168.1.50 veya OFIS-PC", Left = 30, Top = 223, AutoSize = true, Visible = false, ForeColor = Color.Gray, Font = new Font("Segoe UI", 8, FontStyle.Italic) };

            btnTamam = new Button
            {
                Text = "KURULUMU TAMAMLA", Left = 30, Top = 260, Width = 400, Height = 40,
                BackColor = Color.FromArgb(40, 167, 69), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10, FontStyle.Bold), Cursor = Cursors.Hand
            };
            btnTamam.FlatAppearance.BorderSize = 0;

            rbKullanici.CheckedChanged += (s, e) => { bool k = rbKullanici.Checked; lblBilgi.Visible = txtSunucuAdi.Visible = lblOrnek.Visible = k; };

            btnTamam.Click += (s, e) =>
            {
                try
                {
                    if (rbSunucu.Checked)
                    {
                        File.WriteAllText("ayarlar.ini", "Rol=Sunucu");
                        MessageBox.Show("Sunucu kurulumu seçildi.\n\nLütfen 'C:\\SurtaşVeri' klasörünü oluşturup ağa paylaşıma açtığınızdan emin olun.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        if (string.IsNullOrWhiteSpace(txtSunucuAdi.Text)) { MessageBox.Show("Lütfen sunucu bilgisayarın adını girin.", "Hata"); return; }
                        File.WriteAllText("ayarlar.ini", $"Rol=Kullanici\nSunucu={txtSunucuAdi.Text.Trim()}");
                        MessageBox.Show("Kullanıcı kurulumu tamamlandı.", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    DialogResult = DialogResult.OK; Close();
                }
                catch (Exception ex) { MessageBox.Show("Ayar dosyası oluşturulamadı:\n" + ex.Message); }
            };

            Controls.Add(pnlHeader);
            Controls.AddRange(new Control[] { lblSoru, rbSunucu, rbKullanici, lblBilgi, txtSunucuAdi, lblOrnek, btnTamam });
        }
    }

    // ================= ANA PROGRAM =================
    public partial class Form1 : Form
    {
        private DataGridView gridAraclar;
        private TextBox txtArama, txtAracAciklama;
        private string ConnStr;

        // Raporlama Kontrolleri
        private DataGridView gridBekleyen, gridGelen;

        private Color RenkPrimary = Color.FromArgb(30, 60, 114);
        private Color RenkBg = Color.FromArgb(245, 246, 250);
        private Color RenkSuccess = Color.FromArgb(40, 167, 69);
        private Color RenkDanger = Color.FromArgb(220, 53, 69);
        private Color RenkAccent = Color.FromArgb(0, 123, 255);
        private Color RenkGray = Color.FromArgb(108, 117, 125);

        public Form1()
        {
            InitializeComponent();
            Text = "Surtaş Otomotiv - Yedek Parça Takip Sistemi";
            Width = 1300; Height = 800;
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            Font = new Font("Segoe UI", 9);
            BackColor = RenkBg;

            string dbPath = AyarlariOku();
            ConnStr = $"Data Source={dbPath};";
            SqliteConnection.ClearAllPools(); 

            VeritabaniOlustur();
            ArayuzOlustur();
        }

        private string AyarlariOku()
        {
            try
            {
                var lines = File.ReadAllLines("ayarlar.ini");
                string rol = "", sunucu = "";
                foreach (var line in lines)
                {
                    if (line.StartsWith("Rol=")) rol = line.Substring(4).Trim();
                    if (line.StartsWith("Sunucu=")) sunucu = line.Substring(7).Trim();
                }
                if (rol == "Sunucu")
                {
                    if (!Directory.Exists(@"C:\SurtaşVeri")) Directory.CreateDirectory(@"C:\SurtaşVeri");
                    return @"C:\SurtaşVeri\surtas_veri.db";
                }
                if (rol == "Kullanici" && !string.IsNullOrEmpty(sunucu)) return $@"\\{sunucu}\SurtaşVeri\surtas_veri.db";
            }
            catch { }
            return Path.Combine(Application.StartupPath, "surtas_veri.db");
        }

        private void InitializeComponent()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1300, 800);
            Name = "Form1";
            ResumeLayout(false);
        }

        private void VeritabaniOlustur()
        {
            try
            {
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var walCmd = con.CreateCommand(); walCmd.CommandText = "PRAGMA journal_mode=WAL;"; walCmd.ExecuteNonQuery();
                var cmd = con.CreateCommand();
                cmd.CommandText = @"
                    CREATE TABLE IF NOT EXISTS Siparisler(
                        Id INTEGER PRIMARY KEY AUTOINCREMENT, Marka TEXT NOT NULL, Model TEXT,
                        Plaka TEXT NOT NULL, ParcaNo TEXT NOT NULL, ParcaAdi TEXT,
                        Adet INTEGER NOT NULL, BirimFiyat REAL DEFAULT 0, Danisman TEXT,
                        Departman TEXT NOT NULL, Sevkiyat TEXT NOT NULL, SiparisTarihi TEXT NOT NULL,
                        GelisTarihi TEXT, Durum TEXT NOT NULL DEFAULT 'Bekliyor', Aciklama TEXT
                    );";
                cmd.ExecuteNonQuery();
                try { var c = con.CreateCommand(); c.CommandText = "ALTER TABLE Siparisler ADD COLUMN Model TEXT;"; c.ExecuteNonQuery(); } catch { }
                try { var c = con.CreateCommand(); c.CommandText = "ALTER TABLE Siparisler ADD COLUMN BirimFiyat REAL DEFAULT 0;"; c.ExecuteNonQuery(); } catch { }
                try { var c = con.CreateCommand(); c.CommandText = "ALTER TABLE Siparisler ADD COLUMN Aciklama TEXT;"; c.ExecuteNonQuery(); } catch { }
            }
            catch (Exception ex) { MessageBox.Show("Veritabanı bağlantı hatası!\n\n" + ex.Message, "Kritik Hata", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void ArayuzOlustur()
        {
            // 1. ÜST BAŞLIK
            var pnlHeader = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = RenkPrimary };
            var lblFirma = new Label { Text = "SURTAŞ OTOMOTİV", ForeColor = Color.White, Font = new Font("Segoe UI", 16, FontStyle.Bold), Dock = DockStyle.Left, Width = 300, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(20, 0, 0, 0) };
            var lblAltBaslik = new Label { Text = "Yedek Parça Sipariş ve Takip Sistemi", ForeColor = Color.FromArgb(200, 210, 230), Font = new Font("Segoe UI", 9), Dock = DockStyle.Left, Width = 350, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 20, 0, 0) };
            var lblTarih = new Label { Text = DateTime.Now.ToString("dd MMMM yyyy, dddd"), ForeColor = Color.White, Font = new Font("Segoe UI", 9), Dock = DockStyle.Right, Width = 250, TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(0, 0, 20, 0) };
            pnlHeader.Controls.AddRange(new Control[] { lblTarih, lblAltBaslik, lblFirma });

            // 2. ORTA ALAN (Sekmeler)
            var tabMain = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold), Padding = new Point(15, 6) };
            
            var tabSiparis = new TabPage("  🚗  Araçlar ve Siparişler  ");
            tabSiparis.BackColor = RenkBg;
            var tabRapor = new TabPage("  📊  Raporlama ve Analiz  ");
            tabRapor.BackColor = RenkBg;

            SiparisSekmeOlustur(tabSiparis);
            RaporSekmeOlustur(tabRapor);

            tabMain.TabPages.Add(tabSiparis);
            tabMain.TabPages.Add(tabRapor);

            // 3. ALT İMZA
            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 25, BackColor = Color.White };
            pnlBottom.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnlBottom.ClientRectangle, Color.LightGray, 0, ButtonBorderStyle.None, Color.LightGray, 1, ButtonBorderStyle.Solid, Color.LightGray, 0, ButtonBorderStyle.None, Color.LightGray, 0, ButtonBorderStyle.None);
            var lblImza = new Label { Text = "Bu Program Ömer Faruk DURAN tarafından yapılmıştır", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gray, Font = new Font("Segoe UI", 8, FontStyle.Bold) };
            pnlBottom.Controls.Add(lblImza);

            Controls.Add(tabMain);
            Controls.Add(pnlBottom);
            Controls.Add(pnlHeader);

            AraclariYukle();
        }

        private void SiparisSekmeOlustur(TabPage tab)
        {
            // ÜST KART
            var pnlUstKart = new Panel { Dock = DockStyle.Top, Height = 100, BackColor = Color.White, Padding = new Padding(10) };
            pnlUstKart.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnlUstKart.ClientRectangle, Color.LightGray, ButtonBorderStyle.Solid);

            var lblArama = new Label { Text = "Araç / Plaka Ara:", Left = 15, Top = 12, AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = RenkGray };
            txtArama = new TextBox { Left = 15, Top = 32, Width = 220, Font = new Font("Segoe UI", 10), BorderStyle = BorderStyle.FixedSingle };
            txtArama.TextChanged += (s, e) => AraclariYukle(txtArama.Text);

            var btnYeniArac = ModernButon("➕ Yeni Kayıt", 250, 31, 120, RenkSuccess);
            btnYeniArac.Click += (s, e) => YeniAracSiparisDialog();

            var btnAracSil = ModernButon("🗑️ Aracı Sil", 380, 31, 100, RenkDanger);
            btnAracSil.Click += (s, e) => AracSil();

            var btnListeExcel = ModernButon("📥 Excel", 490, 31, 80, RenkGray);
            btnListeExcel.Click += (s, e) => ExcelAktar(gridAraclar, "Arac_Listesi");

            var lblAciklama = new Label { Text = "Araç Açıklaması:", Left = 15, Top = 63, AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = RenkGray };
            txtAracAciklama = new TextBox { Left = 130, Top = 60, Width = 320, Font = new Font("Segoe UI", 10), BorderStyle = BorderStyle.FixedSingle };
            var btnAciklamaKaydet = ModernButon("💾 Kaydet", 460, 59, 100, RenkAccent);
            
            btnAciklamaKaydet.Click += (s, e) =>
            {
                if (gridAraclar.CurrentRow == null) return;
                string plaka = gridAraclar.CurrentRow.Cells["Plaka"].Value?.ToString() ?? "";
                using var con = new SqliteConnection(ConnStr); con.Open();
                var cmd = con.CreateCommand(); cmd.CommandText = "UPDATE Siparisler SET Aciklama = @a WHERE Plaka = @p";
                cmd.Parameters.AddWithValue("@a", txtAracAciklama.Text.Trim()); cmd.Parameters.AddWithValue("@p", plaka);
                cmd.ExecuteNonQuery(); AraclariYukle(); 
            };

            pnlUstKart.Controls.AddRange(new Control[] { lblArama, txtArama, btnYeniArac, btnAracSil, btnListeExcel, lblAciklama, txtAracAciklama, btnAciklamaKaydet });

            // ALT TABLO KARTI
            var pnlGridContainer = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1) };
            pnlGridContainer.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnlGridContainer.ClientRectangle, Color.LightGray, ButtonBorderStyle.Solid);

            gridAraclar = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                RowTemplate = { Height = 32 }, GridColor = Color.FromArgb(230, 230, 230),
                AutoGenerateColumns = false, EnableHeadersVisualStyles = false
            };

            gridAraclar.ColumnHeadersDefaultCellStyle.BackColor = RenkPrimary;
            gridAraclar.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            gridAraclar.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            gridAraclar.ColumnHeadersHeight = 35;

            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plaka", HeaderText = "Araç Plakası" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Marka", HeaderText = "Marka" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Model", HeaderText = "Model" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Danisman", HeaderText = "Danışman" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Departmanlar", HeaderText = "Departman" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "ToplamSiparis", HeaderText = "Sipariş Sayısı" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Aciklama", HeaderText = "Açıklama" });

            gridAraclar.SelectionChanged += (s, e) => { if (gridAraclar.CurrentRow != null) txtAracAciklama.Text = gridAraclar.CurrentRow.Cells["Aciklama"].Value?.ToString() ?? ""; };
            gridAraclar.CellDoubleClick += (s, e) => {
                if (e.RowIndex >= 0) SiparisDetayForm(
                    gridAraclar.Rows[e.RowIndex].Cells["Plaka"].Value?.ToString() ?? "",
                    gridAraclar.Rows[e.RowIndex].Cells["Marka"].Value?.ToString() ?? "",
                    gridAraclar.Rows[e.RowIndex].Cells["Model"].Value?.ToString() ?? "");
            };

            pnlGridContainer.Controls.Add(gridAraclar);

            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(10) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tlp.Controls.Add(pnlUstKart, 0, 0);
            tlp.Controls.Add(pnlGridContainer, 0, 1);
            
            tab.Controls.Add(tlp);

            var timer = new System.Windows.Forms.Timer { Interval = 5000 };
            timer.Tick += (s, e) => { AraclariYukle(txtArama.Text); };
            timer.Start();
        }

        // ================= YENİDEN TASARLANAN RAPORLAMA SEKMESİ =================
        private void RaporSekmeOlustur(TabPage tab)
        {
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 10, BackColor = RenkBg };
            
            // SOL TARAF: BEKLEYEN PARÇALAR
            var pnlBekleyen = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1) };
            pnlBekleyen.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnlBekleyen.ClientRectangle, Color.LightGray, ButtonBorderStyle.Solid);
            
            var topBekleyen = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(255, 243, 205) };
            var lblBekleyen = new Label { Text = "⏳ BEKLEYEN PARÇALAR (Hangi Araçlar?)", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.DarkOrange, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10,0,0,0) };
            var btnExBekleyen = ModernButon("📥 Excel", 0, 5, 80, RenkGray); btnExBekleyen.Dock = DockStyle.Right;
            topBekleyen.Controls.Add(btnExBekleyen); topBekleyen.Controls.Add(lblBekleyen);

            gridBekleyen = CreateModernGrid();
            gridBekleyen.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plaka", HeaderText = "Araç Plakası" });
            gridBekleyen.Columns.Add(new DataGridViewTextBoxColumn { Name = "Marka", HeaderText = "Marka" });
            gridBekleyen.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaNo", HeaderText = "Parça No" });
            gridBekleyen.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdi", HeaderText = "Parça Adı" });
            gridBekleyen.Columns.Add(new DataGridViewTextBoxColumn { Name = "Adet", HeaderText = "Adet" });
            gridBekleyen.Columns.Add(new DataGridViewTextBoxColumn { Name = "Tarih", HeaderText = "Sipariş Tarihi" });

            pnlBekleyen.Controls.Add(gridBekleyen);
            pnlBekleyen.Controls.Add(topBekleyen);
            split.Panel1.Controls.Add(pnlBekleyen);

            // SAĞ TARAF: GELEN PARÇALAR
            var pnlGelen = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1) };
            pnlGelen.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnlGelen.ClientRectangle, Color.LightGray, ButtonBorderStyle.Solid);
            
            var topGelen = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(212, 237, 218) };
            var lblGelen = new Label { Text = "✅ GELEN PARÇALAR (Hangi Araçlar?)", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = Color.DarkGreen, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10,0,0,0) };
            var btnExGelen = ModernButon("📥 Excel", 0, 5, 80, RenkGray); btnExGelen.Dock = DockStyle.Right;
            topGelen.Controls.Add(btnExGelen); topGelen.Controls.Add(lblGelen);

            gridGelen = CreateModernGrid();
            gridGelen.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plaka", HeaderText = "Araç Plakası" });
            gridGelen.Columns.Add(new DataGridViewTextBoxColumn { Name = "Marka", HeaderText = "Marka" });
            gridGelen.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaNo", HeaderText = "Parça No" });
            gridGelen.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdi", HeaderText = "Parça Adı" });
            gridGelen.Columns.Add(new DataGridViewTextBoxColumn { Name = "Adet", HeaderText = "Adet" });
            gridGelen.Columns.Add(new DataGridViewTextBoxColumn { Name = "Tarih", HeaderText = "Geliş Tarihi" });

            pnlGelen.Controls.Add(gridGelen);
            pnlGelen.Controls.Add(topGelen);
            split.Panel2.Controls.Add(pnlGelen);

            var tlpRapor = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 1, Padding = new Padding(10) };
            tlpRapor.Controls.Add(split);
            tab.Controls.Add(tlpRapor);
            
            btnExBekleyen.Click += (s, e) => ExcelAktar(gridBekleyen, "Bekleyen_Parcalar");
            btnExGelen.Click += (s, e) => ExcelAktar(gridGelen, "Gelen_Parcalar");

            var timer = new System.Windows.Forms.Timer { Interval = 5000 };
            timer.Tick += (s, e) => RaporlariYukle();
            timer.Start();
        }

        private DataGridView CreateModernGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                RowTemplate = { Height = 30 }, GridColor = Color.FromArgb(230, 230, 230),
                EnableHeadersVisualStyles = false
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = RenkPrimary;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            grid.ColumnHeadersHeight = 32;
            return grid;
        }

        private Button ModernButon(string text, int left, int top, int width, Color bgColor)
        {
            var btn = new Button
            {
                Text = text, Left = left, Top = top, Width = width, Height = 30,
                BackColor = bgColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9, FontStyle.Bold), Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void RaporlariYukle()
        {
            if (gridBekleyen == null || gridGelen == null) return;
            try
            {
                using var con = new SqliteConnection(ConnStr); con.Open();
                
                // Bekleyen Parçalar
                var cmdB = con.CreateCommand(); 
                cmdB.CommandText = "SELECT Plaka, Marka, ParcaNo, ParcaAdi, Adet, SiparisTarihi FROM Siparisler WHERE Durum != 'Geldi' ORDER BY Plaka, SiparisTarihi";
                var dtB = new DataTable(); using (var r = cmdB.ExecuteReader()) dtB.Load(r);
                gridBekleyen.Rows.Clear(); 
                foreach (DataRow row in dtB.Rows) 
                    gridBekleyen.Rows.Add(row[0], row[1], row[2], row[3], row[4], row[5]);

                // Gelen Parçalar
                var cmdG = con.CreateCommand(); 
                cmdG.CommandText = "SELECT Plaka, Marka, ParcaNo, ParcaAdi, Adet, GelisTarihi FROM Siparisler WHERE Durum = 'Geldi' ORDER BY Plaka, GelisTarihi DESC";
                var dtG = new DataTable(); using (var r = cmdG.ExecuteReader()) dtG.Load(r);
                gridGelen.Rows.Clear(); 
                foreach (DataRow row in dtG.Rows) 
                    gridGelen.Rows.Add(row[0], row[1], row[2], row[3], row[4], row[5]);
            }
            catch { }
        }

        private void AraclariYukle(string arama = "")
        {
            if (gridAraclar == null) return;
            try
            {
                using var con = new SqliteConnection(ConnStr); con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "SELECT Plaka, Marka, MAX(Model), MAX(Danisman), GROUP_CONCAT(DISTINCT Departman), COUNT(*), MAX(Aciklama) FROM Siparisler WHERE 1=1";
                if (!string.IsNullOrWhiteSpace(arama))
                {
                    cmd.CommandText += " AND (LOWER(Plaka) LIKE @q OR LOWER(Marka) LIKE @q OR LOWER(Model) LIKE @q OR LOWER(Danisman) LIKE @q)";
                    cmd.Parameters.AddWithValue("@q", "%" + arama.ToLower() + "%");
                }
                cmd.CommandText += " GROUP BY Plaka, Marka ORDER BY Plaka";

                var dt = new DataTable(); using (var r = cmd.ExecuteReader()) dt.Load(r);
                string secili = gridAraclar.CurrentRow?.Cells["Plaka"].Value?.ToString();
                gridAraclar.Rows.Clear();
                int secIndex = -1;

                foreach (DataRow row in dt.Rows)
                {
                    int rowIndex = gridAraclar.Rows.Add(row[0], row[1], row[2], row[3], row[4], row[5], row[6]);
                    string marka = row[1].ToString().ToUpper();
                    if (marka == "OPEL") gridAraclar.Rows[rowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 255, 204);
                    else if (marka == "PEUGEOT") gridAraclar.Rows[rowIndex].DefaultCellStyle.BackColor = Color.FromArgb(204, 229, 255);
                    else if (marka == "CITROEN") gridAraclar.Rows[rowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 204, 204);
                    
                    gridAraclar.Rows[rowIndex].DefaultCellStyle.SelectionBackColor = RenkPrimary;
                    gridAraclar.Rows[rowIndex].DefaultCellStyle.SelectionForeColor = Color.White;
                    if (row[0].ToString() == secili) secIndex = rowIndex;
                }
                if (secIndex >= 0) gridAraclar.CurrentCell = gridAraclar.Rows[secIndex].Cells["Plaka"];
            }
            catch { }
        }

        private void AracSil()
        {
            if (gridAraclar.CurrentRow == null) return;
            string plaka = gridAraclar.CurrentRow.Cells["Plaka"].Value?.ToString() ?? "";
            if (MessageBox.Show($"{plaka} plakalı aracı ve tüm siparişlerini silmek istiyor musunuz?", "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                using var con = new SqliteConnection(ConnStr); con.Open();
                var cmd = con.CreateCommand(); cmd.CommandText = "DELETE FROM Siparisler WHERE Plaka = @p"; cmd.Parameters.AddWithValue("@p", plaka); cmd.ExecuteNonQuery();
                AraclariYukle();
            }
        }

        private void SiparisDetayForm(string plaka, string marka, string model)
        {
            var f = new Form { Text = $"Araç Detayı: {plaka} ({marka} {model})", Width = 1100, Height = 650, StartPosition = FormStartPosition.CenterParent, WindowState = FormWindowState.Maximized, Font = new Font("Segoe UI", 9), BackColor = RenkBg };

            var pnlHeader = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = RenkPrimary };
            var lblUst = new Label { Text = $"🚗 {plaka} - {marka} {model} SİPARİŞLERİ", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, Font = new Font("Segoe UI", 12, FontStyle.Bold) };
            pnlHeader.Controls.Add(lblUst);

            var panelButonlar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.White, Padding = new Padding(10) };
            var btnYeniParca = ModernButon("➕ Yeni Parça", 10, 10, 120, RenkSuccess);
            var btnSil = ModernButon("🗑️ Sil", 140, 10, 80, RenkDanger);
            var btnDegisiklikleriKaydet = ModernButon("💾 Değişiklikleri Kaydet", 230, 10, 170, RenkAccent);
            var btnDetayExcel = ModernButon("📥 Excel", 410, 10, 80, RenkGray);
            panelButonlar.Controls.AddRange(new Control[] { btnYeniParca, btnSil, btnDegisiklikleriKaydet, btnDetayExcel });

            var grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, SelectionMode = DataGridViewSelectionMode.CellSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false, BackgroundColor = Color.White, BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, RowTemplate = { Height = 30 }, EnableHeadersVisualStyles = false, AutoGenerateColumns = false };
            grid.ColumnHeadersDefaultCellStyle.BackColor = RenkPrimary; grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White; grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold); grid.ColumnHeadersHeight = 35;

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", Visible = false });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaNo", HeaderText = "Parça No", ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdi", HeaderText = "Parça Adı", ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Adet", HeaderText = "Adet", ReadOnly = true });
            // İSTENEN ÖZELLİK: Birim Fiyat yerine Fiyat
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "BirimFiyat", HeaderText = "Fiyat" });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Danisman", HeaderText = "Danışman", ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Departman", HeaderText = "Departman", ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sevkiyat", HeaderText = "Sevkiyat", ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "SiparisTarihi", HeaderText = "Sipariş Tarihi" });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "GelisTarihi", HeaderText = "Geliş Tarihi" });
            var cmbColumn = new DataGridViewComboBoxColumn { Name = "Durum", HeaderText = "Durum", FlatStyle = FlatStyle.Flat };
            cmbColumn.Items.AddRange("Bekliyor", "Geldi"); grid.Columns.Add(cmbColumn);

            var contextMenu = new ContextMenuStrip(); var itemBugun = contextMenu.Items.Add("Bugünün Tarihi");
            grid.CellMouseClick += (s, e) => { if (e.Button == MouseButtons.Right && e.RowIndex >= 0) { grid.CurrentCell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex]; if (grid.Columns[e.ColumnIndex].Name == "SiparisTarihi" || grid.Columns[e.ColumnIndex].Name == "GelisTarihi") contextMenu.Show(grid, e.Location); } };
            itemBugun.Click += (s, e) => { grid.CurrentCell.Value = DateTime.Now.ToString("yyyy-MM-dd"); };

            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += (s, e) => { if (e.RowIndex >= 0 && grid.Columns[e.ColumnIndex].Name == "Durum") { string d = grid.Rows[e.RowIndex].Cells["Durum"].Value?.ToString() ?? ""; grid.Rows[e.RowIndex].DefaultCellStyle.BackColor = d == "Geldi" ? Color.FromArgb(212, 237, 218) : Color.FromArgb(255, 243, 205); } };

            void Yukle()
            {
                grid.Rows.Clear();
                using var con = new SqliteConnection(ConnStr); con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "SELECT Id, ParcaNo, IFNULL(ParcaAdi, ''), CAST(Adet AS TEXT), PRINTF('%.2f', BirimFiyat), IFNULL(Danisman, ''), Departman, Sevkiyat, SiparisTarihi, IFNULL(GelisTarihi, '-'), Durum FROM Siparisler WHERE Plaka = @p ORDER BY Id DESC";
                cmd.Parameters.AddWithValue("@p", plaka);
                var dt = new DataTable(); using (var r = cmd.ExecuteReader()) dt.Load(r);
                foreach (DataRow row in dt.Rows)
                {
                    int i = grid.Rows.Add(row[0], row[1], row[2], row[3], row[4], row[5], row[6], row[7], row[8], row[9], row[10]);
                    string d = row[10].ToString(); grid.Rows[i].DefaultCellStyle.BackColor = d == "Geldi" ? Color.FromArgb(212, 237, 218) : Color.FromArgb(255, 243, 205);
                }
            }
            Yukle();
            var timer = new System.Windows.Forms.Timer { Interval = 5000 }; timer.Tick += (s, e) => Yukle(); timer.Start();

            btnDegisiklikleriKaydet.Click += (s, e) =>
            {
                using var con = new SqliteConnection(ConnStr); con.Open(); var trans = con.BeginTransaction();
                try
                {
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        if (row.Cells["Id"].Value == null) continue;
                        int id = Convert.ToInt32(row.Cells["Id"].Value);
                        decimal.TryParse(row.Cells["BirimFiyat"].Value?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal f);
                        string st = row.Cells["SiparisTarihi"].Value?.ToString() ?? ""; string gt = row.Cells["GelisTarihi"].Value?.ToString() ?? ""; if (gt == "-") gt = ""; string d = row.Cells["Durum"].Value?.ToString() ?? "Bekliyor";
                        var cmd = con.CreateCommand(); cmd.Transaction = trans;
                        cmd.CommandText = "UPDATE Siparisler SET BirimFiyat=@f, SiparisTarihi=@st, GelisTarihi=@gt, Durum=@d WHERE Id=@id";
                        cmd.Parameters.AddWithValue("@f", (double)f); cmd.Parameters.AddWithValue("@st", st); cmd.Parameters.AddWithValue("@gt", gt == "" ? DBNull.Value : gt); cmd.Parameters.AddWithValue("@d", d); cmd.Parameters.AddWithValue("@id", id);
                        cmd.ExecuteNonQuery();
                    }
                    trans.Commit(); MessageBox.Show("Kaydedildi.", "Başarılı"); Yukle(); RaporlariYukle();
                }
                catch (Exception ex) { trans.Rollback(); MessageBox.Show("Hata:\n" + ex.Message); }
            };

            btnYeniParca.Click += (s, e) => { ParcaEkleDialog(plaka, marka, model); Yukle(); };
            btnSil.Click += (s, e) => { if (grid.CurrentRow == null) return; if (MessageBox.Show("Silinsin mi?", "Onay", MessageBoxButtons.YesNo) != DialogResult.Yes) return; int id = Convert.ToInt32(grid.CurrentRow.Cells["Id"].Value); using var con = new SqliteConnection(ConnStr); con.Open(); var cmd = con.CreateCommand(); cmd.CommandText = "DELETE FROM Siparisler WHERE Id=@i"; cmd.Parameters.AddWithValue("@i", id); cmd.ExecuteNonQuery(); Yukle(); RaporlariYukle(); };
            btnDetayExcel.Click += (s, e) => ExcelAktar(grid, $"Siparis_{plaka}");

            f.Controls.Add(grid); f.Controls.Add(panelButonlar); f.Controls.Add(pnlHeader);
            f.ShowDialog();
        }

        private void YeniAracSiparisDialog()
        {
            var f = new Form { Text = "Yeni Kayıt", Width = 650, Height = 580, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, Font = new Font("Segoe UI", 9), BackColor = RenkBg };
            
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = RenkPrimary };
            pnlTop.Controls.Add(new Label { Text = "YENİ ARAÇ VE SİPARİŞ GİRİŞİ", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, Font = new Font("Segoe UI", 11, FontStyle.Bold) });

            var panelUst = new Panel { Dock = DockStyle.Top, Height = 130, Padding = new Padding(10) };
            var lblMarka = new Label { Text = "Araç Markası:", Left = 20, Top = 15, AutoSize = true };
            var cmbMarka = new ComboBox { Left = 110, Top = 12, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMarka.Items.AddRange(new[] { "OPEL", "PEUGEOT", "CITROEN", "DS" }); cmbMarka.SelectedIndex = 0;
            var lblModel = new Label { Text = "Araç Modeli:", Left = 20, Top = 45, AutoSize = true };
            var cmbModel = new ComboBox { Left = 110, Top = 42, Width = 150 };
            cmbMarka.SelectedIndexChanged += (s, e) => {
                cmbModel.Items.Clear();
                switch (cmbMarka.SelectedItem?.ToString()) {
                    case "OPEL": cmbModel.Items.AddRange(new[] { "Astra", "Corsa", "Grandland", "Frontera", "Mokka", "Crossland", "Combo", "Vivaro", "Movano", "Insignia" }); break;
                    case "PEUGEOT": cmbModel.Items.AddRange(new[] { "208", "308", "408", "508", "2008", "3008", "5008", "Rifter", "Expert", "Boxer", "301" }); break;
                    case "CITROEN": cmbModel.Items.AddRange(new[] { "C3", "C3 Aircross", "C4", "C4X", "C5 Aircross", "Berlingo", "Ami", "Jumpy", "Spacetourer", "C-Elysee" }); break;
                    case "DS": cmbModel.Items.AddRange(new[] { "DS3", "DS4", "DS7", "DS9" }); break;
                }
            }; cmbMarka.SelectedIndex = -1; cmbMarka.SelectedIndex = 0;
            var lblPlaka = new Label { Text = "Plaka:", Left = 20, Top = 75, AutoSize = true };
            var txtPlaka = new TextBox { Left = 110, Top = 72, Width = 150 };
            var lblDanisman = new Label { Text = "Danışman:", Left = 300, Top = 15, AutoSize = true };
            var txtDanisman = new TextBox { Left = 380, Top = 12, Width = 150 };
            var lblDepartman = new Label { Text = "Departman:", Left = 300, Top = 45, AutoSize = true };
            var cmbDepartman = new ComboBox { Left = 380, Top = 42, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDepartman.Items.AddRange(new[] { "HASAR", "GARANTİ", "ÜCRETLİ", "AKSESUAR" }); cmbDepartman.SelectedIndex = 0;
            var lblSevkiyat = new Label { Text = "Sevkiyat:", Left = 300, Top = 75, AutoSize = true };
            var cmbSevkiyat = new ComboBox { Left = 380, Top = 72, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSevkiyat.Items.AddRange(new[] { "Yurtiçi", "Fransa" }); cmbSevkiyat.SelectedIndex = 0;
            var lblSipTar = new Label { Text = "Tarih:", Left = 300, Top = 105, AutoSize = true };
            var dtSipTar = new DateTimePicker { Left = 380, Top = 102, Width = 150, Format = DateTimePickerFormat.Short };
            panelUst.Controls.AddRange(new Control[] { lblMarka, cmbMarka, lblModel, cmbModel, lblPlaka, txtPlaka, lblDanisman, txtDanisman, lblDepartman, cmbDepartman, lblSevkiyat, cmbSevkiyat, lblSipTar, dtSipTar });

            var panelOrta = new Panel { Dock = DockStyle.Top, Height = 45, Padding = new Padding(10) };
            var lblParcaNo = new Label { Text = "Parça No:", Left = 10, Top = 12, AutoSize = true };
            var txtParcaNo = new TextBox { Left = 80, Top = 10, Width = 100 };
            var lblParcaAdi = new Label { Text = "Parça Adı:", Left = 190, Top = 12, AutoSize = true };
            var txtParcaAdi = new TextBox { Left = 260, Top = 10, Width = 130 };
            var lblAdet = new Label { Text = "Adet:", Left = 400, Top = 12, AutoSize = true };
            var numAdet = new NumericUpDown { Left = 440, Top = 10, Width = 50, Minimum = 1, Maximum = 999, Value = 1 };
            var lblFiyat = new Label { Text = "Fiyat:", Left = 500, Top = 12, AutoSize = true };
            var numFiyat = new NumericUpDown { Left = 540, Top = 10, Width = 80, DecimalPlaces = 2, Maximum = 999999 };
            panelOrta.Controls.AddRange(new Control[] { lblParcaNo, txtParcaNo, lblParcaAdi, txtParcaAdi, lblAdet, numAdet, lblFiyat, numFiyat });

            var gridYeni = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false, BackgroundColor = Color.White, EnableHeadersVisualStyles = false, RowTemplate = { Height = 30 } };
            gridYeni.ColumnHeadersDefaultCellStyle.BackColor = RenkPrimary; gridYeni.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaNo", HeaderText = "Parça No" });
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdi", HeaderText = "Parça Adı" });
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "Adet", HeaderText = "Adet" });
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fiyat", HeaderText = "Fiyat" });

            var panelAlt = new Panel { Dock = DockStyle.Bottom, Height = 50, Padding = new Padding(10) };
            var btnEkleListeye = ModernButon("⬇️ Listeye Ekle", 20, 8, 120, Color.FromArgb(52, 73, 94));
            var btnKaydet = ModernButon("💾 Tümünü Kaydet", 150, 8, 150, RenkSuccess);
            panelAlt.Controls.AddRange(new Control[] { btnEkleListeye, btnKaydet });

            f.Controls.Add(gridYeni); f.Controls.Add(panelAlt); f.Controls.Add(panelOrta); f.Controls.Add(panelUst); f.Controls.Add(pnlTop);

            btnEkleListeye.Click += (s, e) => {
                if (string.IsNullOrWhiteSpace(txtParcaNo.Text)) return;
                gridYeni.Rows.Add(txtParcaNo.Text.Trim().ToUpper(), txtParcaAdi.Text.Trim(), numAdet.Value.ToString(), numFiyat.Value.ToString("0.00"));
                txtParcaNo.Clear(); txtParcaAdi.Clear(); numAdet.Value = 1; numFiyat.Value = 0; txtParcaNo.Focus();
            };

            btnKaydet.Click += (s, e) => {
                if (string.IsNullOrWhiteSpace(txtPlaka.Text) || gridYeni.Rows.Count == 0) return;
                gridYeni.CurrentCell = null;
                using var con = new SqliteConnection(ConnStr); con.Open(); var trans = con.BeginTransaction();
                try {
                    foreach (DataGridViewRow row in gridYeni.Rows) {
                        if (row.IsNewRow) continue;
                        var cmd = con.CreateCommand(); cmd.Transaction = trans;
                        cmd.CommandText = "INSERT INTO Siparisler (Marka, Model, Plaka, ParcaNo, ParcaAdi, Adet, BirimFiyat, Danisman, Departman, Sevkiyat, SiparisTarihi, Durum) VALUES(@m, @mo, @p, @pn, @pa, @a, @f, @d, @dep, @sv, @st, 'Bekliyor')";
                        cmd.Parameters.AddWithValue("@m", cmbMarka.Text); cmd.Parameters.AddWithValue("@mo", cmbModel.Text); cmd.Parameters.AddWithValue("@p", txtPlaka.Text.ToUpper());
                        cmd.Parameters.AddWithValue("@pn", row.Cells["ParcaNo"].Value); cmd.Parameters.AddWithValue("@pa", row.Cells["ParcaAdi"].Value);
                        cmd.Parameters.AddWithValue("@a", row.Cells["Adet"].Value); cmd.Parameters.AddWithValue("@f", row.Cells["Fiyat"].Value);
                        cmd.Parameters.AddWithValue("@d", txtDanisman.Text); cmd.Parameters.AddWithValue("@dep", cmbDepartman.Text); cmd.Parameters.AddWithValue("@sv", cmbSevkiyat.Text);
                        cmd.Parameters.AddWithValue("@st", dtSipTar.Value.ToString("yyyy-MM-dd"));
                        cmd.ExecuteNonQuery();
                    }
                    trans.Commit(); f.Close(); AraclariYukle();
                } catch { trans.Rollback(); }
            };
            f.ShowDialog();
        }

        private void ParcaEkleDialog(string plaka, string marka, string model)
        {
            var f = new Form { Text = "Parça Ekle", Width = 380, Height = 350, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, Font = new Font("Segoe UI", 9) };
            var lblNo = new Label { Text = "Parça No:", Left = 20, Top = 20, AutoSize = true }; var txtNo = new TextBox { Left = 110, Top = 17, Width = 220 };
            var lblAd = new Label { Text = "Parça Adı:", Left = 20, Top = 55, AutoSize = true }; var txtAd = new TextBox { Left = 110, Top = 52, Width = 220 };
            var lblAdet = new Label { Text = "Adet:", Left = 20, Top = 90, AutoSize = true }; var numAdet = new NumericUpDown { Left = 110, Top = 87, Width = 220, Minimum = 1, Value = 1 };
            var lblFiyat = new Label { Text = "Fiyat:", Left = 20, Top = 125, AutoSize = true }; var numFiyat = new NumericUpDown { Left = 110, Top = 122, Width = 220, DecimalPlaces = 2, Maximum = 999999 };
            var lblDan = new Label { Text = "Danışman:", Left = 20, Top = 160, AutoSize = true }; var txtDan = new TextBox { Left = 110, Top = 157, Width = 220 };
            var lblDep = new Label { Text = "Departman:", Left = 20, Top = 195, AutoSize = true }; var cmbDep = new ComboBox { Left = 110, Top = 192, Width = 220, DropDownStyle = ComboBoxStyle.DropDownList }; cmbDep.Items.AddRange(new[] { "HASAR", "GARANTİ", "ÜCRETLİ", "AKSESUAR" }); cmbDep.SelectedIndex = 0;
            var lblSev = new Label { Text = "Sevkiyat:", Left = 20, Top = 230, AutoSize = true }; var cmbSev = new ComboBox { Left = 110, Top = 227, Width = 220, DropDownStyle = ComboBoxStyle.DropDownList }; cmbSev.Items.AddRange(new[] { "Yurtiçi", "Fransa" }); cmbSev.SelectedIndex = 0;
            var btn = ModernButon("Kaydet", 110, 270, 220, RenkSuccess);
            
            f.Controls.AddRange(new Control[] { lblNo, txtNo, lblAd, txtAd, lblAdet, numAdet, lblFiyat, numFiyat, lblDan, txtDan, lblDep, cmbDep, lblSev, cmbSev, btn });
            btn.Click += (s, e) => {
                using var con = new SqliteConnection(ConnStr); con.Open();
                var cmd = con.CreateCommand(); cmd.CommandText = "INSERT INTO Siparisler (Marka, Model, Plaka, ParcaNo, ParcaAdi, Adet, BirimFiyat, Danisman, Departman, Sevkiyat, SiparisTarihi, Durum) VALUES(@m, @mo, @p, @pn, @pa, @a, @f, @d, @dep, @sv, @st, 'Bekliyor')";
                cmd.Parameters.AddWithValue("@m", marka); cmd.Parameters.AddWithValue("@mo", model); cmd.Parameters.AddWithValue("@p", plaka);
                cmd.Parameters.AddWithValue("@pn", txtNo.Text.ToUpper()); cmd.Parameters.AddWithValue("@pa", txtAd.Text);
                cmd.Parameters.AddWithValue("@a", (int)numAdet.Value); cmd.Parameters.AddWithValue("@f", (double)numFiyat.Value);
                cmd.Parameters.AddWithValue("@d", txtDan.Text); cmd.Parameters.AddWithValue("@dep", cmbDep.Text); cmd.Parameters.AddWithValue("@sv", cmbSev.Text); cmd.Parameters.AddWithValue("@st", DateTime.Now.ToString("yyyy-MM-dd"));
                cmd.ExecuteNonQuery(); f.Close();
            };
            f.ShowDialog();
        }

        private void ExcelAktar(DataGridView grid, string name)
        {
            if (grid.Rows.Count == 0) return;
            using var sfd = new SaveFileDialog { Filter = "Excel CSV|*.csv", FileName = $"{name}_{DateTime.Now:yyyyMMdd}.csv" };
            if (sfd.ShowDialog() != DialogResult.OK) return;
            try {
                var sb = new StringBuilder();
                var cols = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
                sb.AppendLine(string.Join(";", cols.Select(c => c.HeaderText)));
                foreach (DataGridViewRow row in grid.Rows) {
                    var vals = cols.Select(c => { var v = row.Cells[c.Index].Value?.ToString() ?? ""; return v.Contains(";") ? $"\"{v}\"" : v; });
                    sb.AppendLine(string.Join(";", vals));
                }
                File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
                MessageBox.Show("Excel'e aktarıldı.", "Başarılı");
            } catch (Exception ex) { MessageBox.Show("Hata: " + ex.Message); }
        }
    }
}
