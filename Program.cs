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
            Width = 520; Height = 380;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.FromArgb(240, 244, 248);

            var pnlHeader = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = Color.FromArgb(30, 60, 114) };
            pnlHeader.Controls.Add(new Label { Text = "SİSTEM KURULUMU", ForeColor = Color.White, Font = new Font("Segoe UI", 14, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });

            var lblSoru = new Label { Text = "Lütfen bu bilgisayarın rolünü seçin:", Left = 20, Top = 80, AutoSize = true, Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = Color.FromArgb(50, 50, 50) };
            
            rbSunucu = new RadioButton { Text = "Bu Bilgisayar SUNUCU (Verileri Tutar)", Left = 30, Top = 115, AutoSize = true, Checked = true };
            rbKullanici = new RadioButton { Text = "Bu Bilgisayar KULLANICI (Ağdan Bağlanır)", Left = 30, Top = 145, AutoSize = true };

            lblBilgi = new Label { Text = "Sunucu Bilgisayarın Adı veya IP Adresi:", Left = 30, Top = 185, AutoSize = true, Visible = false, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            txtSunucuAdi = new TextBox { Left = 30, Top = 210, Width = 440, Visible = false, Text = "SUNUCU-PC", Font = new Font("Segoe UI", 10) };
            lblOrnek = new Label { Text = "Örnek: 192.168.1.50 veya OFIS-PC", Left = 30, Top = 235, AutoSize = true, Visible = false, ForeColor = Color.Gray, Font = new Font("Segoe UI", 8, FontStyle.Italic) };

            btnTamam = new Button
            {
                Text = "KURULUMU TAMAMLA", Left = 30, Top = 270, Width = 440, Height = 45,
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
        private DataGridView gridRaporMarka, gridRaporTutar, gridRaporPlaka;
        private TextBox txtArama, txtAracAciklama;
        private string ConnStr;

        // Renk Paleti (Kurumsal)
        private Color RenkPrimary = Color.FromArgb(30, 60, 114);    // Koyu Lacivert
        private Color RenkBg = Color.FromArgb(240, 244, 248);       // Açık Gri
        private Color RenkSuccess = Color.FromArgb(40, 167, 69);    // Yeşil
        private Color RenkDanger = Color.FromArgb(220, 53, 69);     // Kırmızı
        private Color RenkAccent = Color.FromArgb(0, 123, 255);     // Mavi
        private Color RenkGray = Color.FromArgb(108, 117, 125);     // Gri

        public Form1()
        {
            InitializeComponent();
            Text = "Surtaş Otomotiv - Yedek Parça Takip Sistemi";
            Width = 1400; Height = 850;
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            Font = new Font("Segoe UI", 10);
            BackColor = RenkBg;

            string dbPath = AyarlariOku();
            ConnStr = $"Data Source={dbPath};";
            SqliteConnection.ClearAllPools(); 

            VeritabaniOlustur();
            UstDuzeyArayuzOlustur();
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
            ClientSize = new Size(1400, 850);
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

        private void UstDuzeyArayuzOlustur()
        {
            // 1. ÜST BAŞLIK (Header) ve LOGO
            var pnlHeader = new Panel { Dock = DockStyle.Top, Height = 80, BackColor = RenkPrimary };
            
            // LOGO EKLENTİSİ
            var picLogo = new PictureBox
            {
                Dock = DockStyle.Left,
                Width = 200,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Padding = new Padding(10)
            };
            // Eğer klasörde logo.png varsa yükle
            if (File.Exists("logo.png"))
            {
                picLogo.Image = Image.FromFile("logo.png");
            }

            var lblFirma = new Label { Text = "SURTAŞ OTOMOTİV", ForeColor = Color.White, Font = new Font("Segoe UI", 18, FontStyle.Bold), Dock = DockStyle.Left, Width = 250, TextAlign = ContentAlignment.MiddleLeft };
            var lblAltBaslik = new Label { Text = "Yedek Parça Sipariş ve Takip Sistemi", ForeColor = Color.FromArgb(200, 210, 230), Font = new Font("Segoe UI", 10), Dock = DockStyle.Left, Width = 350, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 30, 0, 0) };
            
            var lblTarih = new Label { Text = DateTime.Now.ToString("dd MMMM yyyy, dddd"), ForeColor = Color.White, Font = new Font("Segoe UI", 10), Dock = DockStyle.Right, Width = 300, TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(0, 0, 30, 0) };
            
            // Ters sırayla eklenir ki Dock düzgün çalışsın
            pnlHeader.Controls.Add(lblTarih);
            pnlHeader.Controls.Add(lblAltBaslik);
            pnlHeader.Controls.Add(lblFirma);
            pnlHeader.Controls.Add(picLogo);

            // 2. ORTA ALAN (Sekmeler)
            var tabMain = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11, FontStyle.Bold), Padding = new Point(20, 8) };
            
            var tabSiparis = new TabPage("  🚗  Araçlar ve Siparişler  ");
            tabSiparis.BackColor = RenkBg;
            var tabRapor = new TabPage("  📊  Raporlama ve Analiz  ");
            tabRapor.BackColor = RenkBg;

            SiparisSekmeOlustur(tabSiparis);
            RaporSekmeOlustur(tabRapor);

            tabMain.TabPages.Add(tabSiparis);
            tabMain.TabPages.Add(tabRapor);

            // 3. ALT İMZA
            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.White };
            pnlBottom.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnlBottom.ClientRectangle, Color.LightGray, 0, ButtonBorderStyle.None, Color.LightGray, 1, ButtonBorderStyle.Solid, Color.LightGray, 0, ButtonBorderStyle.None, Color.LightGray, 0, ButtonBorderStyle.None);
            var lblImza = new Label { Text = "Bu Program Ömer Faruk DURAN tarafından yapılmıştır", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gray, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            pnlBottom.Controls.Add(lblImza);

            Controls.Add(tabMain);
            Controls.Add(pnlBottom);
            Controls.Add(pnlHeader);

            AraclariYukle();
        }

        private void SiparisSekmeOlustur(TabPage tab)
        {
            // ÜST KART (Arama ve Butonlar)
            var pnlUstKart = new Panel { Dock = DockStyle.Top, Height = 110, BackColor = Color.White, Padding = new Padding(15), Margin = new Padding(0,0,0,10) };
            pnlUstKart.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnlUstKart.ClientRectangle, Color.FromArgb(220, 220, 220), ButtonBorderStyle.Solid);

            var lblArama = new Label { Text = "Araç / Plaka Ara:", Left = 20, Top = 15, AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = RenkGray };
            txtArama = new TextBox { Left = 20, Top = 38, Width = 250, Font = new Font("Segoe UI", 11), BorderStyle = BorderStyle.FixedSingle };
            txtArama.TextChanged += (s, e) => AraclariYukle(txtArama.Text);

            var btnYeniArac = ModernButon("➕ Yeni Araç / Sipariş", 290, 36, 180, RenkSuccess);
            btnYeniArac.Click += (s, e) => YeniAracSiparisDialog();

            var btnAracSil = ModernButon("🗑️ Aracı Sil", 480, 36, 120, RenkDanger);
            btnAracSil.Click += (s, e) => AracSil();

            var btnListeExcel = ModernButon("📥 Excel'e Aktar", 610, 36, 140, RenkGray);
            btnListeExcel.Click += (s, e) => ExcelAktar(gridAraclar, "Arac_Listesi");

            // Açıklama Kısmı
            var lblAciklama = new Label { Text = "Seçili Araç Açıklaması:", Left = 20, Top = 70, AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold), ForeColor = RenkGray };
            txtAracAciklama = new TextBox { Left = 170, Top = 68, Width = 420, Font = new Font("Segoe UI", 10), BorderStyle = BorderStyle.FixedSingle };
            var btnAciklamaKaydet = ModernButon("💾 Açıklamayı Kaydet", 600, 66, 150, RenkAccent);
            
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
            pnlGridContainer.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnlGridContainer.ClientRectangle, Color.FromArgb(220, 220, 220), ButtonBorderStyle.Solid);

            gridAraclar = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                RowTemplate = { Height = 40 }, GridColor = Color.FromArgb(230, 230, 230),
                AutoGenerateColumns = false, EnableHeadersVisualStyles = false
            };

            gridAraclar.ColumnHeadersDefaultCellStyle.BackColor = RenkPrimary;
            gridAraclar.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            gridAraclar.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            gridAraclar.ColumnHeadersHeight = 45;

            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plaka", HeaderText = "Araç Plakası", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Marka", HeaderText = "Marka", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Model", HeaderText = "Model", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Danisman", HeaderText = "Danışman", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Departmanlar", HeaderText = "Departman", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "ToplamSiparis", HeaderText = "Toplam Sipariş", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Aciklama", HeaderText = "Açıklama", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });

            gridAraclar.SelectionChanged += (s, e) => { if (gridAraclar.CurrentRow != null) txtAracAciklama.Text = gridAraclar.CurrentRow.Cells["Aciklama"].Value?.ToString() ?? ""; };
            gridAraclar.CellDoubleClick += (s, e) => {
                if (e.RowIndex >= 0) SiparisDetayForm(
                    gridAraclar.Rows[e.RowIndex].Cells["Plaka"].Value?.ToString() ?? "",
                    gridAraclar.Rows[e.RowIndex].Cells["Marka"].Value?.ToString() ?? "",
                    gridAraclar.Rows[e.RowIndex].Cells["Model"].Value?.ToString() ?? "");
            };

            pnlGridContainer.Controls.Add(gridAraclar);

            // Layout Düzenlemesi
            var tlp = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(15) };
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tlp.Controls.Add(pnlUstKart, 0, 0);
            tlp.Controls.Add(pnlGridContainer, 0, 1);
            
            tab.Controls.Add(tlp);

            var timer = new System.Windows.Forms.Timer { Interval = 5000 };
            timer.Tick += (s, e) => { AraclariYukle(txtArama.Text); };
            timer.Start();
        }

        private void RaporSekmeOlustur(TabPage tab)
        {
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 15, BackColor = RenkBg };
            
            var tlp1 = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(15) };
            tlp1.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            tlp1.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var pnl1Head = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var lblM = new Label { Text = "🚘 MARKA BAZLI ARAÇ VE SİPARİŞ SAYILARI", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = RenkPrimary, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10,0,0,0) };
            var btnEx1 = ModernButon("📥 Excel", 0, 8, 100, RenkGray); btnEx1.Dock = DockStyle.Right;
            pnl1Head.Controls.Add(btnEx1); pnl1Head.Controls.Add(lblM);

            var pnl1Grid = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1) };
            pnl1Grid.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnl1Grid.ClientRectangle, Color.FromArgb(220, 220, 220), ButtonBorderStyle.Solid);

            gridRaporMarka = CreateModernGrid();
            gridRaporMarka.Columns.Add(new DataGridViewTextBoxColumn { Name = "Marka", HeaderText = "Araç Markası" });
            gridRaporMarka.Columns.Add(new DataGridViewTextBoxColumn { Name = "AracSayisi", HeaderText = "Toplam Araç" });
            gridRaporMarka.Columns.Add(new DataGridViewTextBoxColumn { Name = "SiparisSayisi", HeaderText = "Toplam Parça" });
            pnl1Grid.Controls.Add(gridRaporMarka);

            tlp1.Controls.Add(pnl1Head, 0, 0);
            tlp1.Controls.Add(pnl1Grid, 0, 1);
            split.Panel1.Controls.Add(tlp1);

            var splitAlt = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 15, BackColor = RenkBg };
            split.Panel2.Controls.Add(splitAlt);

            // PLAKA BAZLI RAPOR
            var tlp2 = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(15, 0, 15, 15) };
            tlp2.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            tlp2.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var pnlPHead = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var lblP = new Label { Text = "🚙 PLAKA BAZLI PARÇA TUTARLARI", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = RenkPrimary, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10,0,0,0) };
            var btnExP = ModernButon("📥 Excel", 0, 8, 100, RenkGray); btnExP.Dock = DockStyle.Right;
            pnlPHead.Controls.Add(btnExP); pnlPHead.Controls.Add(lblP);

            var pnlPGrid = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1) };
            pnlPGrid.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnlPGrid.ClientRectangle, Color.FromArgb(220, 220, 220), ButtonBorderStyle.Solid);
            gridRaporPlaka = CreateModernGrid();
            gridRaporPlaka.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plaka", HeaderText = "Araç Plakası" });
            gridRaporPlaka.Columns.Add(new DataGridViewTextBoxColumn { Name = "BekleyenAdet", HeaderText = "Bekleyen Adet" });
            gridRaporPlaka.Columns.Add(new DataGridViewTextBoxColumn { Name = "BekleyenTutar", HeaderText = "Bekleyen Tutar" });
            gridRaporPlaka.Columns.Add(new DataGridViewTextBoxColumn { Name = "GelenAdet", HeaderText = "Gelen Adet" });
            gridRaporPlaka.Columns.Add(new DataGridViewTextBoxColumn { Name = "GelenTutar", HeaderText = "Gelen Tutar" });
            pnlPGrid.Controls.Add(gridRaporPlaka);

            tlp2.Controls.Add(pnlPHead, 0, 0);
            tlp2.Controls.Add(pnlPGrid, 0, 1);
            splitAlt.Panel1.Controls.Add(tlp2);

            // GENEL TUTAR RAPORU
            var tlp3 = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(15, 0, 15, 15) };
            tlp3.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            tlp3.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var pnlTHead = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var lblT = new Label { Text = "💰 GENEL DURUM TUTARLARI", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold), ForeColor = RenkPrimary, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10,0,0,0) };
            var btnExT = ModernButon("📥 Excel", 0, 8, 100, RenkGray); btnExT.Dock = DockStyle.Right;
            pnlTHead.Controls.Add(btnExT); pnlTHead.Controls.Add(lblT);

            var pnlTGrid = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(1) };
            pnlTGrid.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, pnlTGrid.ClientRectangle, Color.FromArgb(220, 220, 220), ButtonBorderStyle.Solid);
            gridRaporTutar = CreateModernGrid();
            gridRaporTutar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Durum", HeaderText = "Durum" });
            gridRaporTutar.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdedi", HeaderText = "Parça Adedi" });
            gridRaporTutar.Columns.Add(new DataGridViewTextBoxColumn { Name = "ToplamTutar", HeaderText = "Toplam Tutar (TL)" });
            pnlTGrid.Controls.Add(gridRaporTutar);

            tlp3.Controls.Add(pnlTHead, 0, 0);
            tlp3.Controls.Add(pnlTGrid, 0, 1);
            splitAlt.Panel2.Controls.Add(tlp3);

            tab.Controls.Add(split);
            
            btnEx1.Click += (s, e) => ExcelAktar(gridRaporMarka, "Marka_Raporu");
            btnExT.Click += (s, e) => ExcelAktar(gridRaporTutar, "Genel_Tutar_Raporu");
            btnExP.Click += (s, e) => ExcelAktar(gridRaporPlaka, "Plaka_Bazli_Tutar_Raporu");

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
                RowTemplate = { Height = 35 }, GridColor = Color.FromArgb(230, 230, 230),
                EnableHeadersVisualStyles = false
            };
            grid.ColumnHeadersDefaultCellStyle.BackColor = RenkPrimary;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            grid.ColumnHeadersHeight = 35;
            return grid;
        }

        private Button ModernButon(string text, int left, int top, int width, Color bgColor)
        {
            var btn = new Button
            {
                Text = text, Left = left, Top = top, Width = width, Height = 34,
                BackColor = bgColor, ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9, FontStyle.Bold), Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void RaporlariYukle()
        {
            if (gridRaporMarka == null || gridRaporTutar == null || gridRaporPlaka == null) return;
            try
            {
                using var con = new SqliteConnection(ConnStr); con.Open();
                var cmd1 = con.CreateCommand(); cmd1.CommandText = "SELECT Marka, COUNT(DISTINCT Plaka), COUNT(Id) FROM Siparisler GROUP BY Marka";
                var dt1 = new DataTable(); using (var r = cmd1.ExecuteReader()) dt1.Load(r);
                gridRaporMarka.Rows.Clear(); foreach (DataRow row in dt1.Rows) gridRaporMarka.Rows.Add(row[0], row[1], row[2]);

                var cmdP = con.CreateCommand(); cmdP.CommandText = "SELECT Plaka, SUM(CASE WHEN Durum != 'Geldi' THEN Adet ELSE 0 END), SUM(CASE WHEN Durum != 'Geldi' THEN (BirimFiyat * Adet) ELSE 0 END), SUM(CASE WHEN Durum = 'Geldi' THEN Adet ELSE 0 END), SUM(CASE WHEN Durum = 'Geldi' THEN (BirimFiyat * Adet) ELSE 0 END) FROM Siparisler GROUP BY Plaka ORDER BY Plaka";
                var dtP = new DataTable(); using (var r = cmdP.ExecuteReader()) dtP.Load(r);
                gridRaporPlaka.Rows.Clear();
                foreach (DataRow row in dtP.Rows) gridRaporPlaka.Rows.Add(row[0], row[1], Convert.ToDecimal(row[2]).ToString("N2") + " TL", row[3], Convert.ToDecimal(row[4]).ToString("N2") + " TL");

                var cmd2 = con.CreateCommand(); cmd2.CommandText = "SELECT CASE WHEN Durum = 'Geldi' THEN 'Gelen (Tamamlanan)' ELSE 'Bekleyen' END, COUNT(Id), SUM(BirimFiyat * Adet) FROM Siparisler GROUP BY CASE WHEN Durum = 'Geldi' THEN 'Gelen (Tamamlanan)' ELSE 'Bekleyen' END";
                var dt2 = new DataTable(); using (var r = cmd2.ExecuteReader()) dt2.Load(r);
                gridRaporTutar.Rows.Clear(); foreach (DataRow row in dt2.Rows) gridRaporTutar.Rows.Add(row[0], row[1], Convert.ToDecimal(row[2]).ToString("N2") + " TL");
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
                    if (marka == "OPEL") gridAraclar.Rows[rowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 255, 204); // Yumuşak Sarı
                    else if (marka == "PEUGEOT") gridAraclar.Rows[rowIndex].DefaultCellStyle.BackColor = Color.FromArgb(204, 229, 255); // Yumuşak Mavi
                    else if (marka == "CITROEN") gridAraclar.Rows[rowIndex].DefaultCellStyle.BackColor = Color.FromArgb(255, 204, 204); // Yumuşak Kırmızı
                    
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
            var f = new Form { Text = $"Araç Detayı: {plaka} ({marka} {model})", Width = 1200, Height = 700, StartPosition = FormStartPosition.CenterParent, WindowState = FormWindowState.Maximized, Font = new Font("Segoe UI", 10), BackColor = RenkBg };

            var pnlHeader = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = RenkPrimary };
            var lblUst = new Label { Text = $"🚗 {plaka} - {marka} {model} SİPARİŞLERİ", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, Font = new Font("Segoe UI", 14, FontStyle.Bold) };
            pnlHeader.Controls.Add(lblUst);

            var panelButonlar = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = Color.White, Padding = new Padding(10) };
            var btnYeniParca = ModernButon("➕ Yeni Parça Ekle", 10, 12, 160, RenkSuccess);
            var btnSil = ModernButon("🗑️ Seçili Parçayı Sil", 180, 12, 160, RenkDanger);
            var btnDegisiklikleriKaydet = ModernButon("💾 Değişiklikleri Kaydet", 350, 12, 200, RenkAccent);
            var btnDetayExcel = ModernButon("📥 Excel'e Aktar", 560, 12, 150, RenkGray);
            panelButonlar.Controls.AddRange(new Control[] { btnYeniParca, btnSil, btnDegisiklikleriKaydet, btnDetayExcel });

            var grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, SelectionMode = DataGridViewSelectionMode.CellSelect, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false, BackgroundColor = Color.White, BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, RowTemplate = { Height = 35 }, EnableHeadersVisualStyles = false, AutoGenerateColumns = false };
            grid.ColumnHeadersDefaultCellStyle.BackColor = RenkPrimary; grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White; grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9, FontStyle.Bold); grid.ColumnHeadersHeight = 35;

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", Visible = false });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaNo", HeaderText = "Parça No", ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdi", HeaderText = "Parça Adı", ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Adet", HeaderText = "Adet", ReadOnly = true });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "BirimFiyat", HeaderText = "Birim Fiyat" });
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
            var f = new Form { Text = "Yeni Kayıt", Width = 700, Height = 620, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, Font = new Font("Segoe UI", 10), BackColor = RenkBg };
            
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = RenkPrimary };
            pnlTop.Controls.Add(new Label { Text = "YENİ ARAÇ VE SİPARİŞ GİRİŞİ", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, Font = new Font("Segoe UI", 12, FontStyle.Bold) });

            var panelUst = new Panel { Dock = DockStyle.Top, Height = 150, Padding = new Padding(10) };
            var lblMarka = new Label { Text = "Araç Markası:", Left = 20, Top = 20, AutoSize = true };
            var cmbMarka = new ComboBox { Left = 130, Top = 17, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMarka.Items.AddRange(new[] { "OPEL", "PEUGEOT", "CITROEN", "DS" }); cmbMarka.SelectedIndex = 0;
            var lblModel = new Label { Text = "Araç Modeli:", Left = 20, Top = 55, AutoSize = true };
            var cmbModel = new ComboBox { Left = 130, Top = 52, Width = 150 };
            cmbMarka.SelectedIndexChanged += (s, e) => {
                cmbModel.Items.Clear();
                switch (cmbMarka.SelectedItem?.ToString()) {
                    case "OPEL": cmbModel.Items.AddRange(new[] { "Astra", "Corsa", "Grandland", "Frontera", "Mokka", "Crossland", "Combo", "Vivaro", "Movano", "Insignia" }); break;
                    case "PEUGEOT": cmbModel.Items.AddRange(new[] { "208", "308", "408", "508", "2008", "3008", "5008", "Rifter", "Expert", "Boxer", "301" }); break;
                    case "CITROEN": cmbModel.Items.AddRange(new[] { "C3", "C3 Aircross", "C4", "C4X", "C5 Aircross", "Berlingo", "Ami", "Jumpy", "Spacetourer", "C-Elysee" }); break;
                    case "DS": cmbModel.Items.AddRange(new[] { "DS3", "DS4", "DS7", "DS9" }); break;
                }
            }; cmbMarka.SelectedIndex = -1; cmbMarka.SelectedIndex = 0;
            var lblPlaka = new Label { Text = "Plaka:", Left = 20, Top = 90, AutoSize = true };
            var txtPlaka = new TextBox { Left = 130, Top = 87, Width = 150 };
            var lblDanisman = new Label { Text = "Danışman:", Left = 310, Top = 20, AutoSize = true };
            var txtDanisman = new TextBox { Left = 400, Top = 17, Width = 150 };
            var lblDepartman = new Label { Text = "Departman:", Left = 310, Top = 55, AutoSize = true };
            var cmbDepartman = new ComboBox { Left = 400, Top = 52, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDepartman.Items.AddRange(new[] { "HASAR", "GARANTİ", "ÜCRETLİ", "AKSESUAR" }); cmbDepartman.SelectedIndex = 0;
            var lblSevkiyat = new Label { Text = "Sevkiyat:", Left = 310, Top = 90, AutoSize = true };
            var cmbSevkiyat = new ComboBox { Left = 400, Top = 87, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSevkiyat.Items.AddRange(new[] { "Yurtiçi", "Fransa" }); cmbSevkiyat.SelectedIndex = 0;
            var lblSipTar = new Label { Text = "Tarih:", Left = 310, Top = 125, AutoSize = true };
            var dtSipTar = new DateTimePicker { Left = 400, Top = 122, Width = 150, Format = DateTimePickerFormat.Short };
            panelUst.Controls.AddRange(new Control[] { lblMarka, cmbMarka, lblModel, cmbModel, lblPlaka, txtPlaka, lblDanisman, txtDanisman, lblDepartman, cmbDepartman, lblSevkiyat, cmbSevkiyat, lblSipTar, dtSipTar });

            var panelOrta = new Panel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(10) };
            var lblParcaNo = new Label { Text = "Parça No:", Left = 20, Top = 15, AutoSize = true };
            var txtParcaNo = new TextBox { Left = 100, Top = 12, Width = 100 };
            var lblParcaAdi = new Label { Text = "Parça Adı:", Left = 220, Top = 15, AutoSize = true };
            var txtParcaAdi = new TextBox { Left = 290, Top = 12, Width = 130 };
            var lblAdet = new Label { Text = "Adet:", Left = 440, Top = 15, AutoSize = true };
            var numAdet = new NumericUpDown { Left = 480, Top = 12, Width = 50, Minimum = 1, Maximum = 999, Value = 1 };
            var lblFiyat = new Label { Text = "B. Fiyat:", Left = 550, Top = 15, AutoSize = true };
            var numFiyat = new NumericUpDown { Left = 600, Top = 12, Width = 80, DecimalPlaces = 2, Maximum = 999999 };
            panelOrta.Controls.AddRange(new Control[] { lblParcaNo, txtParcaNo, lblParcaAdi, txtParcaAdi, lblAdet, numAdet, lblFiyat, numFiyat });

            var gridYeni = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false, BackgroundColor = Color.White, EnableHeadersVisualStyles = false };
            gridYeni.ColumnHeadersDefaultCellStyle.BackColor = RenkPrimary; gridYeni.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaNo", HeaderText = "Parça No" });
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdi", HeaderText = "Parça Adı" });
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "Adet", HeaderText = "Adet" });
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fiyat", HeaderText = "Birim Fiyat" });

            var panelAlt = new Panel { Dock = DockStyle.Bottom, Height = 60, Padding = new Padding(10) };
            var btnEkleListeye = ModernButon("⬇️ Listeye Ekle", 20, 10, 130, Color.FromArgb(52, 73, 94));
            var btnKaydet = ModernButon("💾 Tümünü Kaydet", 160, 10, 200, RenkSuccess);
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
            var f = new Form { Text = "Parça Ekle", Width = 400, Height = 380, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, Font = new Font("Segoe UI", 10) };
            var lblNo = new Label { Text = "Parça No:", Left = 20, Top = 20, AutoSize = true }; var txtNo = new TextBox { Left = 120, Top = 17, Width = 240 };
            var lblAd = new Label { Text = "Parça Adı:", Left = 20, Top = 55, AutoSize = true }; var txtAd = new TextBox { Left = 120, Top = 52, Width = 240 };
            var lblAdet = new Label { Text = "Adet:", Left = 20, Top = 90, AutoSize = true }; var numAdet = new NumericUpDown { Left = 120, Top = 87, Width = 240, Minimum = 1, Value = 1 };
            var lblFiyat = new Label { Text = "Birim Fiyat:", Left = 20, Top = 125, AutoSize = true }; var numFiyat = new NumericUpDown { Left = 120, Top = 122, Width = 240, DecimalPlaces = 2, Maximum = 999999 };
            var lblDan = new Label { Text = "Danışman:", Left = 20, Top = 160, AutoSize = true }; var txtDan = new TextBox { Left = 120, Top = 157, Width = 240 };
            var lblDep = new Label { Text = "Departman:", Left = 20, Top = 195, AutoSize = true }; var cmbDep = new ComboBox { Left = 120, Top = 192, Width = 240, DropDownStyle = ComboBoxStyle.DropDownList }; cmbDep.Items.AddRange(new[] { "HASAR", "GARANTİ", "ÜCRETLİ", "AKSESUAR" }); cmbDep.SelectedIndex = 0;
            var lblSev = new Label { Text = "Sevkiyat:", Left = 20, Top = 230, AutoSize = true }; var cmbSev = new ComboBox { Left = 120, Top = 227, Width = 240, DropDownStyle = ComboBoxStyle.DropDownList }; cmbSev.Items.AddRange(new[] { "Yurtiçi", "Fransa" }); cmbSev.SelectedIndex = 0;
            var btn = ModernButon("Kaydet", 120, 280, 240, RenkSuccess);
            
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
