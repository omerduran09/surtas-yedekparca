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
            Application.Run(new Form1());
        }
    }

    public partial class Form1 : Form
    {
        // ⚠️ DİKKAT: BURASI ÇOK ÖNEMLİ! 
        // EĞER TEK BİLGİSAYAR KULLANACAKSANIZ AŞAĞIDAKİ SATIRI DEĞİŞTİRMEYİN.
        // EĞER AĞ ÜZERİNDEN (ÇOK KULLANICILI) ÇALIŞACAKSANIZ BURAYI SUNUCU YOLUNA ÇEVİRİN:
        // Örnek: private static readonly string DbPath = @"\\SUNUCU-BILGISAYAR\SurtaşVeri\surtas_veri.db";
        
        private static readonly string DbPath = Path.Combine(Application.StartupPath, "surtas_veri.db");
        
        private static string ConnStr => $"Data Source={DbPath};";

        private DataGridView gridAraclar;
        private TextBox txtArama;
        private TextBox txtAracAciklama; 
        private TabControl tabMain;
        private DataGridView gridRaporMarka, gridRaporTutar, gridRaporPlaka;

        public Form1()
        {
            InitializeComponent();
            Text = "Surtaş Otomotiv - Yedek Parça Takip Sistemi";
            Width = 1300;
            Height = 800;
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            Font = new Font("Segoe UI", 9);

            // Bağlantı havuzunu kapatıyoruz ki dosya ağda kilitlenmesin
            SqliteConnection.ClearAllPools(); 

            VeritabaniOlustur();
            AnaEkranOlustur();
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
            // Eğer ağ yolundaki klasör yoksa hata vermemesi için kontrol
            string klasor = Path.GetDirectoryName(DbPath);
            if (!string.IsNullOrEmpty(klasor) && !Directory.Exists(klasor))
            {
                try { Directory.CreateDirectory(klasor); } catch { }
            }

            using var con = new SqliteConnection(ConnStr);
            con.Open();
            // WAL modunu aktif et: Ağda aynı anda birden çok kişi okuma/yazma yapabilsin diye
            var walCmd = con.CreateCommand();
            walCmd.CommandText = "PRAGMA journal_mode=WAL;";
            walCmd.ExecuteNonQuery();

            var cmd = con.CreateCommand();
            cmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS Siparisler(
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Marka TEXT NOT NULL,
                    Model TEXT,
                    Plaka TEXT NOT NULL,
                    ParcaNo TEXT NOT NULL,
                    ParcaAdi TEXT,
                    Adet INTEGER NOT NULL,
                    BirimFiyat REAL DEFAULT 0,
                    Danisman TEXT,
                    Departman TEXT NOT NULL,
                    Sevkiyat TEXT NOT NULL,
                    SiparisTarihi TEXT NOT NULL,
                    GelisTarihi TEXT,
                    Durum TEXT NOT NULL DEFAULT 'Bekliyor',
                    Aciklama TEXT
                );
            ";
            cmd.ExecuteNonQuery();

            try { var c = con.CreateCommand(); c.CommandText = "ALTER TABLE Siparisler ADD COLUMN Model TEXT;"; c.ExecuteNonQuery(); } catch { }
            try { var c = con.CreateCommand(); c.CommandText = "ALTER TABLE Siparisler ADD COLUMN BirimFiyat REAL DEFAULT 0;"; c.ExecuteNonQuery(); } catch { }
            try { var c = con.CreateCommand(); c.CommandText = "ALTER TABLE Siparisler ADD COLUMN Aciklama TEXT;"; c.ExecuteNonQuery(); } catch { }
        }

        private void AnaEkranOlustur()
        {
            var pnlAlt = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.FromArgb(240, 244, 248) };
            var lblImza = new Label
            {
                Text = "Bu Program Ömer Faruk DURAN tarafından yapılmıştır",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            pnlAlt.Controls.Add(lblImza);

            tabMain = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10) };

            var tabSiparis = new TabPage("🚗 Araçlar ve Siparişler");
            var tabRapor = new TabPage("📊 Raporlar");

            SiparisSekmeOlustur(tabSiparis);
            RaporSekmeOlustur(tabRapor);

            tabMain.TabPages.Add(tabSiparis);
            tabMain.TabPages.Add(tabRapor);

            Controls.Add(tabMain);
            Controls.Add(pnlAlt); 

            AraclariYukle();
        }

        private void SiparisSekmeOlustur(TabPage tab)
        {
            var filtre = new Panel { Dock = DockStyle.Top, Height = 95, Padding = new Padding(10) }; 

            var lblA = new Label { Text = "Araç / Plaka Ara:", Left = 10, Top = 15, AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            txtArama = new TextBox { Left = 120, Top = 12, Width = 180 };
            txtArama.TextChanged += (s, e) => AraclariYukle(txtArama.Text);

            var btnYeniArac = new Button
            {
                Text = "➕ Yeni Araç ve Sipariş Ekle", Left = 310, Top = 8, Width = 190, Height = 35,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            btnYeniArac.FlatAppearance.BorderSize = 0;
            btnYeniArac.Click += (s, e) => YeniAracSiparisDialog();

            var btnAracSil = new Button
            {
                Text = "🗑️ Aracı Sil", Left = 510, Top = 8, Width = 110, Height = 35,
                BackColor = Color.Red, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            btnAracSil.FlatAppearance.BorderSize = 0;
            btnAracSil.Click += (s, e) => AracSil();

            var lblBilgi = new Label { Text = "💡 Detaylar için araca ÇİFT TIKLAYIN.", Left = 640, Top = 16, AutoSize = true, ForeColor = Color.DarkRed };

            var btnListeExcel = new Button
            {
                Text = "📥 Listeyi Excel'e Aktar", Left = 880, Top = 8, Width = 170, Height = 35,
                BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnListeExcel.FlatAppearance.BorderSize = 0;
            btnListeExcel.Click += (s, e) => ExcelAktar(gridAraclar, "Arac_Listesi");

            var lblAciklama = new Label { Text = "Araç Açıklaması:", Left = 10, Top = 60, AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            txtAracAciklama = new TextBox { Left = 120, Top = 57, Width = 550 };
            
            var btnAciklamaKaydet = new Button
            {
                Text = "💾 Açıklama Kaydet", Left = 680, Top = 55, Width = 140, Height = 30,
                BackColor = Color.FromArgb(30, 80, 150), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            btnAciklamaKaydet.FlatAppearance.BorderSize = 0;
            
            btnAciklamaKaydet.Click += (s, e) => 
            {
                if (gridAraclar.CurrentRow == null)
                {
                    MessageBox.Show("Lütfen listeden bir araç seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                
                string plaka = gridAraclar.CurrentRow.Cells["Plaka"].Value?.ToString() ?? "";
                if (string.IsNullOrEmpty(plaka)) return;

                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "UPDATE Siparisler SET Aciklama = @aciklama WHERE Plaka = @plaka";
                cmd.Parameters.AddWithValue("@aciklama", txtAracAciklama.Text.Trim());
                cmd.Parameters.AddWithValue("@plaka", plaka);
                cmd.ExecuteNonQuery();

                MessageBox.Show("Açıklama başarıyla kaydedildi.", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                AraclariYukle(); 
            };

            filtre.Controls.AddRange(new Control[] { lblA, txtArama, btnYeniArac, btnAracSil, lblBilgi, btnListeExcel, lblAciklama, txtAracAciklama, btnAciklamaKaydet });

            gridAraclar = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                BackgroundColor = Color.White,
                AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(245, 248, 252) },
                RowTemplate = { Height = 35 },
                AutoGenerateColumns = false
            };
            
            var headerStyle = new DataGridViewCellStyle { Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plaka", HeaderText = "Araç Plakası", HeaderCell = { Style = headerStyle } });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Marka", HeaderText = "Marka", HeaderCell = { Style = headerStyle } });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Model", HeaderText = "Model", HeaderCell = { Style = headerStyle } });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Danisman", HeaderText = "Danışman", HeaderCell = { Style = headerStyle } });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Departmanlar", HeaderText = "Departman", HeaderCell = { Style = headerStyle } });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "ToplamSiparis", HeaderText = "Toplam Sipariş", HeaderCell = { Style = headerStyle } });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Aciklama", HeaderText = "Açıklama", HeaderCell = { Style = headerStyle } });

            gridAraclar.SelectionChanged += (s, e) =>
            {
                if (gridAraclar.CurrentRow != null)
                {
                    txtAracAciklama.Text = gridAraclar.CurrentRow.Cells["Aciklama"].Value?.ToString() ?? "";
                }
            };

            gridAraclar.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0)
                {
                    string plaka = gridAraclar.Rows[e.RowIndex].Cells["Plaka"].Value?.ToString() ?? "";
                    string marka = gridAraclar.Rows[e.RowIndex].Cells["Marka"].Value?.ToString() ?? "";
                    string model = gridAraclar.Rows[e.RowIndex].Cells["Model"].Value?.ToString() ?? "";
                    SiparisDetayForm(plaka, marka, model);
                }
            };

            tab.Controls.Add(gridAraclar);
            tab.Controls.Add(filtre);

            // Anlık güncelleme için süreyi 15 saniyeden 5 saniyeye düşürdük (Daha hızlı senkron)
            var timer = new System.Windows.Forms.Timer { Interval = 5000 };
            timer.Tick += (s, e) => { AraclariYukle(txtArama.Text); RaporlariYukle(); };
            timer.Start();
        }

        private void RaporSekmeOlustur(TabPage tab)
        {
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            
            var pnl1 = new Panel { Dock = DockStyle.Fill };
            var top1 = new Panel { Dock = DockStyle.Top, Height = 35 };
            var lblM = new Label { Text = "🚘 Marka Bazlı Araç ve Sipariş Sayıları", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold), BackColor = Color.LightSteelBlue, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(5) };
            var btnEx1 = new Button { Text = "📥 Excel'e Aktar", Dock = DockStyle.Right, Width = 120, BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnEx1.FlatAppearance.BorderSize = 0;
            
            gridRaporMarka = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, BackgroundColor = Color.White,
                AutoGenerateColumns = false
            };
            gridRaporMarka.Columns.Add(new DataGridViewTextBoxColumn { Name = "Marka", HeaderText = "Araç Markası" });
            gridRaporMarka.Columns.Add(new DataGridViewTextBoxColumn { Name = "AracSayisi", HeaderText = "Toplam Araç Sayısı" });
            gridRaporMarka.Columns.Add(new DataGridViewTextBoxColumn { Name = "SiparisSayisi", HeaderText = "Toplam Sipariş (Parça)" });

            top1.Controls.Add(btnEx1);
            top1.Controls.Add(lblM);
            pnl1.Controls.Add(gridRaporMarka);
            pnl1.Controls.Add(top1);
            split.Panel1.Controls.Add(pnl1);

            var splitAlt = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            split.Panel2.Controls.Add(splitAlt);

            var pnlPlaka = new Panel { Dock = DockStyle.Fill };
            var topPlaka = new Panel { Dock = DockStyle.Top, Height = 35 };
            var lblP = new Label { Text = "🚙 Plaka Bazlı Bekleyen ve Gelen Parça Tutarları", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold), BackColor = Color.LightGoldenrodYellow, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(5) };
            var btnExPlaka = new Button { Text = "📥 Excel'e Aktar", Dock = DockStyle.Right, Width = 120, BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnExPlaka.FlatAppearance.BorderSize = 0;

            gridRaporPlaka = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, BackgroundColor = Color.White,
                AutoGenerateColumns = false
            };
            gridRaporPlaka.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plaka", HeaderText = "Araç Plakası" });
            gridRaporPlaka.Columns.Add(new DataGridViewTextBoxColumn { Name = "BekleyenAdet", HeaderText = "Bekleyen Parça Adedi" });
            gridRaporPlaka.Columns.Add(new DataGridViewTextBoxColumn { Name = "BekleyenTutar", HeaderText = "Bekleyen Toplam Tutar" });
            gridRaporPlaka.Columns.Add(new DataGridViewTextBoxColumn { Name = "GelenAdet", HeaderText = "Gelen Parça Adedi" });
            gridRaporPlaka.Columns.Add(new DataGridViewTextBoxColumn { Name = "GelenTutar", HeaderText = "Gelen Toplam Tutar" });

            topPlaka.Controls.Add(btnExPlaka);
            topPlaka.Controls.Add(lblP);
            pnlPlaka.Controls.Add(gridRaporPlaka);
            pnlPlaka.Controls.Add(topPlaka);
            splitAlt.Panel1.Controls.Add(pnlPlaka);

            var pnl2 = new Panel { Dock = DockStyle.Fill };
            var top2 = new Panel { Dock = DockStyle.Top, Height = 35 };
            var lblT = new Label { Text = "💰 Genel Bekleyen ve Gelen Sipariş Tutarları", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold), BackColor = Color.LightGreen, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(5) };
            var btnEx2 = new Button { Text = "📥 Excel'e Aktar", Dock = DockStyle.Right, Width = 120, BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnEx2.FlatAppearance.BorderSize = 0;

            gridRaporTutar = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, BackgroundColor = Color.White,
                AutoGenerateColumns = false
            };
            gridRaporTutar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Durum", HeaderText = "Sipariş Durumu" });
            gridRaporTutar.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdedi", HeaderText = "Parça Adedi" });
            gridRaporTutar.Columns.Add(new DataGridViewTextBoxColumn { Name = "ToplamTutar", HeaderText = "Toplam Tutar (TL)" });

            top2.Controls.Add(btnEx2);
            top2.Controls.Add(lblT);
            pnl2.Controls.Add(gridRaporTutar);
            pnl2.Controls.Add(top2);
            splitAlt.Panel2.Controls.Add(pnl2);

            tab.Controls.Add(split);
            
            btnEx1.Click += (s, e) => ExcelAktar(gridRaporMarka, "Marka_Raporu");
            btnEx2.Click += (s, e) => ExcelAktar(gridRaporTutar, "Genel_Tutar_Raporu");
            btnExPlaka.Click += (s, e) => ExcelAktar(gridRaporPlaka, "Plaka_Bazli_Tutar_Raporu");

            var timer = new System.Windows.Forms.Timer { Interval = 5000 };
            timer.Tick += (s, e) => RaporlariYukle();
            timer.Start();
        }

        private void RaporlariYukle()
        {
            if (gridRaporMarka == null || gridRaporTutar == null || gridRaporPlaka == null) return;

            using var con = new SqliteConnection(ConnStr);
            con.Open();

            var cmd1 = con.CreateCommand();
            cmd1.CommandText = @"
                SELECT Marka AS [Marka], 
                       COUNT(DISTINCT Plaka) AS [AracSayisi],
                       COUNT(Id) AS [SiparisSayisi]
                FROM Siparisler 
                GROUP BY Marka";
            var dt1 = new DataTable(); using (var r = cmd1.ExecuteReader()) dt1.Load(r);
            
            gridRaporMarka.Rows.Clear();
            foreach (DataRow row in dt1.Rows)
            {
                gridRaporMarka.Rows.Add(row["Marka"].ToString(), row["AracSayisi"].ToString(), row["SiparisSayisi"].ToString());
            }

            var cmdPlaka = con.CreateCommand();
            cmdPlaka.CommandText = @"
                SELECT Plaka,
                       SUM(CASE WHEN Durum != 'Geldi' THEN Adet ELSE 0 END) AS [BekleyenAdet],
                       SUM(CASE WHEN Durum != 'Geldi' THEN (BirimFiyat * Adet) ELSE 0 END) AS [BekleyenTutar],
                       SUM(CASE WHEN Durum = 'Geldi' THEN Adet ELSE 0 END) AS [GelenAdet],
                       SUM(CASE WHEN Durum = 'Geldi' THEN (BirimFiyat * Adet) ELSE 0 END) AS [GelenTutar]
                FROM Siparisler 
                GROUP BY Plaka ORDER BY Plaka";
            var dtPlaka = new DataTable(); using (var r = cmdPlaka.ExecuteReader()) dtPlaka.Load(r);

            gridRaporPlaka.Rows.Clear();
            foreach (DataRow row in dtPlaka.Rows)
            {
                string bekTutar = Convert.ToDecimal(row["BekleyenTutar"]).ToString("N2") + " TL";
                string gelTutar = Convert.ToDecimal(row["GelenTutar"]).ToString("N2") + " TL";
                
                gridRaporPlaka.Rows.Add(
                    row["Plaka"].ToString(), 
                    row["BekleyenAdet"].ToString(), 
                    bekTutar, 
                    row["GelenAdet"].ToString(), 
                    gelTutar
                );
            }

            var cmd2 = con.CreateCommand();
            cmd2.CommandText = @"
                SELECT 
                    CASE WHEN Durum = 'Geldi' THEN 'Gelen (Tamamlanan)' ELSE 'Bekleyen' END AS [Durum],
                    COUNT(Id) AS [ParcaAdedi],
                    SUM(BirimFiyat * Adet) AS [ToplamTutar]
                FROM Siparisler 
                GROUP BY CASE WHEN Durum = 'Geldi' THEN 'Gelen (Tamamlanan)' ELSE 'Bekleyen' END";
            var dt2 = new DataTable(); using (var r = cmd2.ExecuteReader()) dt2.Load(r);

            gridRaporTutar.Rows.Clear();
            foreach (DataRow row in dt2.Rows)
            {
                string tutar = Convert.ToDecimal(row["ToplamTutar"]).ToString("N2") + " TL";
                gridRaporTutar.Rows.Add(row["Durum"].ToString(), row["ParcaAdedi"].ToString(), tutar);
            }
        }

        private void AraclariYukle(string arama = "")
        {
            if (gridAraclar == null) return;
            try
            {
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                
                cmd.CommandText = @"
                    SELECT Plaka, Marka, MAX(Model) AS Model, MAX(Danisman) AS Danisman, 
                           GROUP_CONCAT(DISTINCT Departman) AS Departmanlar,
                           COUNT(*) AS ToplamSiparis,
                           MAX(Aciklama) AS Aciklama
                    FROM Siparisler 
                    WHERE 1=1";

                if (!string.IsNullOrWhiteSpace(arama))
                {
                    cmd.CommandText += " AND (LOWER(Plaka) LIKE @q OR LOWER(Marka) LIKE @q OR LOWER(Model) LIKE @q OR LOWER(Danisman) LIKE @q)";
                    cmd.Parameters.AddWithValue("@q", "%" + arama.ToLower() + "%");
                }
                cmd.CommandText += " GROUP BY Plaka, Marka ORDER BY Plaka";

                var dt = new DataTable();
                using (var r = cmd.ExecuteReader()) dt.Load(r);

                // Tabloyu güncellerken seçili satırı hafızada tut
                string seciliPlaka = gridAraclar.CurrentRow?.Cells["Plaka"].Value?.ToString();

                gridAraclar.Rows.Clear();
                int seciliIndex = -1;

                foreach (DataRow row in dt.Rows)
                {
                    int rowIndex = gridAraclar.Rows.Add(
                        row["Plaka"].ToString(),
                        row["Marka"].ToString(),
                        row["Model"].ToString(),
                        row["Danisman"].ToString(),
                        row["Departmanlar"].ToString(),
                        row["ToplamSiparis"].ToString(),
                        row["Aciklama"].ToString()
                    );

                    string marka = row["Marka"].ToString().ToUpper();
                    if (marka == "OPEL")
                        gridAraclar.Rows[rowIndex].DefaultCellStyle.BackColor = Color.Yellow;
                    else if (marka == "PEUGEOT")
                        gridAraclar.Rows[rowIndex].DefaultCellStyle.BackColor = Color.LightSkyBlue;
                    else if (marka == "CITROEN")
                        gridAraclar.Rows[rowIndex].DefaultCellStyle.BackColor = Color.LightCoral;

                    if (row["Plaka"].ToString() == seciliPlaka) seciliIndex = rowIndex;
                }

                // Seçili satırı geri yükle
                if (seciliIndex >= 0 && gridAraclar.Rows.Count > seciliIndex)
                {
                    gridAraclar.CurrentCell = gridAraclar.Rows[seciliIndex].Cells["Plaka"];
                }
            }
            catch (SqliteException ex)
            {
                // Ağda kilitlenme olursa program çökmesin, sessizce geçsin (bir sonraki timer'da tekrar dener)
            }
        }

        private void AracSil()
        {
            if (gridAraclar.CurrentRow == null)
            {
                MessageBox.Show("Lütfen silinecek aracı seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string plaka = gridAraclar.CurrentRow.Cells["Plaka"].Value?.ToString() ?? "";
            if (string.IsNullOrEmpty(plaka)) return;

            if (MessageBox.Show($"{plaka} plakalı aracı ve bu araca ait TÜM siparişleri silmek istediğinize emin misiniz?", "Araç Silme Onayı", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "DELETE FROM Siparisler WHERE Plaka = @p";
                cmd.Parameters.AddWithValue("@p", plaka);
                cmd.ExecuteNonQuery();
                
                AraclariYukle();
                RaporlariYukle();
            }
        }

        private void SiparisDetayForm(string plaka, string marka, string model)
        {
            var f = new Form
            {
                Text = $"Araç Detayı: {plaka} ({marka} {model})",
                Width = 1200, Height = 700,
                StartPosition = FormStartPosition.CenterParent,
                WindowState = FormWindowState.Maximized
            };

            var lblUst = new Label 
            { 
                Text = $"🚗 {plaka} - {marka} {model} ARACINA AİT SİPARİŞLER", 
                Dock = DockStyle.Top, Height = 40, 
                TextAlign = ContentAlignment.MiddleCenter, 
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                BackColor = Color.FromArgb(30, 80, 150),
                ForeColor = Color.White
            };

            var panelButonlar = new Panel { Dock = DockStyle.Top, Height = 55, Padding = new Padding(10) };
            
            var btnYeniParca = new Button
            {
                Text = "➕ Bu Araca Parça Ekle", Left = 10, Top = 8, Width = 170, Height = 35,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnYeniParca.FlatAppearance.BorderSize = 0;

            var btnSil = new Button
            {
                Text = "🗑️ Seçili Parçayı Sil", Left = 190, Top = 8, Width = 160, Height = 35,
                BackColor = Color.Red, ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnSil.FlatAppearance.BorderSize = 0;

            var btnDegisiklikleriKaydet = new Button
            {
                Text = "💾 Değişiklikleri Kaydet", Left = 360, Top = 8, Width = 200, Height = 35,
                BackColor = Color.FromArgb(30, 100, 200), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            btnDegisiklikleriKaydet.FlatAppearance.BorderSize = 0;

            var btnDetayExcel = new Button
            {
                Text = "📥 Excel'e Aktar", Left = 570, Top = 8, Width = 150, Height = 35,
                BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnDetayExcel.FlatAppearance.BorderSize = 0;

            panelButonlar.Controls.AddRange(new Control[] { btnYeniParca, btnSil, btnDegisiklikleriKaydet, btnDetayExcel });

            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, 
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect, 
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, 
                BackgroundColor = Color.White,
                AutoGenerateColumns = false
            };

            var headerStyle = new DataGridViewCellStyle { Font = new Font("Segoe UI", 9, FontStyle.Bold) };

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "No", Width = 50, Visible = false });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaNo", HeaderText = "Parça No", ReadOnly = true, HeaderCell = { Style = headerStyle } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdi", HeaderText = "Parça Adı", ReadOnly = true, HeaderCell = { Style = headerStyle } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Adet", HeaderText = "Adet", ReadOnly = true, HeaderCell = { Style = headerStyle } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "BirimFiyat", HeaderText = "Birim Fiyat", HeaderCell = { Style = headerStyle } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Danisman", HeaderText = "Danışman", ReadOnly = true, HeaderCell = { Style = headerStyle } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Departman", HeaderText = "Departman", ReadOnly = true, HeaderCell = { Style = headerStyle } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sevkiyat", HeaderText = "Sevkiyat", ReadOnly = true, HeaderCell = { Style = headerStyle } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "SiparisTarihi", HeaderText = "Sipariş Tarihi", HeaderCell = { Style = headerStyle } });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "GelisTarihi", HeaderText = "Geliş Tarihi", HeaderCell = { Style = headerStyle } });
            
            var cmbColumn = new DataGridViewComboBoxColumn 
            { 
                Name = "Durum", 
                HeaderText = "Durum", 
                HeaderCell = { Style = headerStyle },
                FlatStyle = FlatStyle.Flat
            };
            cmbColumn.Items.AddRange("Bekliyor", "Geldi");
            grid.Columns.Add(cmbColumn);

            var contextMenu = new ContextMenuStrip();
            var itemBugun = contextMenu.Items.Add("Bugünün Tarihi");

            grid.CellMouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
                {
                    grid.CurrentCell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                    string colName = grid.Columns[e.ColumnIndex].Name;

                    if (colName == "SiparisTarihi" || colName == "GelisTarihi")
                    {
                        contextMenu.Show(grid, e.Location);
                    }
                    else
                    {
                        contextMenu.Hide();
                    }
                }
            };
            itemBugun.Click += (s, e) => { grid.CurrentCell.Value = DateTime.Now.ToString("yyyy-MM-dd"); };

            grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell)
                {
                    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                }
            };

            grid.CellValueChanged += (s, e) =>
            {
                if (e.RowIndex >= 0 && grid.Columns[e.ColumnIndex].Name == "Durum")
                {
                    string durum = grid.Rows[e.RowIndex].Cells["Durum"].Value?.ToString() ?? "";
                    if (durum == "Geldi")
                        grid.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.LightGreen;
                    else if (durum == "Bekliyor")
                        grid.Rows[e.RowIndex].DefaultCellStyle.BackColor = Color.Orange;
                }
            };

            void Yukle()
            {
                grid.Rows.Clear();

                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                
                cmd.CommandText = @"
                    SELECT Id, ParcaNo, IFNULL(ParcaAdi, '') AS ParcaAdi, 
                           CAST(Adet AS TEXT) AS Adet, 
                           PRINTF('%.2f', BirimFiyat) AS BirimFiyat, 
                           IFNULL(Danisman, '') AS Danisman, 
                           Departman, Sevkiyat, SiparisTarihi, 
                           IFNULL(GelisTarihi, '-') AS GelisTarihi, Durum
                    FROM Siparisler 
                    WHERE Plaka = @p ORDER BY Id DESC";
                cmd.Parameters.AddWithValue("@p", plaka);

                var dt = new DataTable();
                using (var r = cmd.ExecuteReader()) dt.Load(r);

                foreach (DataRow row in dt.Rows)
                {
                    int rowIndex = grid.Rows.Add(
                        row["Id"].ToString(),
                        row["ParcaNo"].ToString(),
                        row["ParcaAdi"].ToString(),
                        row["Adet"].ToString(),
                        row["BirimFiyat"].ToString(),
                        row["Danisman"].ToString(),
                        row["Departman"].ToString(),
                        row["Sevkiyat"].ToString(),
                        row["SiparisTarihi"].ToString(),
                        row["GelisTarihi"].ToString(),
                        row["Durum"].ToString()
                    );

                    string durum = row["Durum"].ToString();
                    if (durum == "Geldi")
                        grid.Rows[rowIndex].DefaultCellStyle.BackColor = Color.LightGreen;
                    else if (durum == "Bekliyor")
                        grid.Rows[rowIndex].DefaultCellStyle.BackColor = Color.Orange;
                }
            }
            Yukle();

            // Detay ekranı için de otomatik yenileme ekleyelim (Ağdan diğer kullanıcıların girdiklerini görsünler)
            var timerDetay = new System.Windows.Forms.Timer { Interval = 5000 };
            timerDetay.Tick += (s, e) => { Yukle(); };
            timerDetay.Start();

            btnDegisiklikleriKaydet.Click += (s, e) =>
            {
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var transaction = con.BeginTransaction();

                try
                {
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        if (row.Cells["Id"].Value == null) continue;
                        int id = Convert.ToInt32(row.Cells["Id"].Value);

                        decimal.TryParse(row.Cells["BirimFiyat"].Value?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal fiyat);
                        string sipTar = row.Cells["SiparisTarihi"].Value?.ToString() ?? DateTime.Now.ToString("yyyy-MM-dd");
                        string gelTar = row.Cells["GelisTarihi"].Value?.ToString() ?? "";
                        if (gelTar == "-") gelTar = "";
                        string durum = row.Cells["Durum"].Value?.ToString() ?? "Bekliyor";

                        var cmd = con.CreateCommand();
                        cmd.Transaction = transaction;
                        cmd.CommandText = @"UPDATE Siparisler SET 
                            BirimFiyat = @f, 
                            SiparisTarihi = @st, 
                            GelisTarihi = @gt, 
                            Durum = @d 
                            WHERE Id = @id";
                        
                        cmd.Parameters.AddWithValue("@f", (double)fiyat);
                        cmd.Parameters.AddWithValue("@st", sipTar);
                        cmd.Parameters.AddWithValue("@gt", gelTar == "" ? DBNull.Value : gelTar);
                        cmd.Parameters.AddWithValue("@d", durum);
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.ExecuteNonQuery();
                    }
                    transaction.Commit();
                    MessageBox.Show("Değişiklikler başarıyla kaydedildi.", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Yukle();
                    RaporlariYukle();
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    MessageBox.Show("Kaydetme sırasında hata:\n" + ex.Message, "Hata");
                }
            };

            btnYeniParca.Click += (s, e) => { ParcaEkleDialog(plaka, marka, model); Yukle(); };

            btnSil.Click += (s, e) =>
            {
                if (grid.CurrentRow == null) return;
                if (MessageBox.Show("Bu parçayı silmek istediğinize emin misiniz?", "Onay", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                int id = Convert.ToInt32(grid.CurrentRow.Cells["Id"].Value);
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "DELETE FROM Siparisler WHERE Id=@i";
                cmd.Parameters.AddWithValue("@i", id);
                cmd.ExecuteNonQuery();
                Yukle(); RaporlariYukle();
            };

            btnDetayExcel.Click += (s, e) => ExcelAktar(grid, $"Siparis_Listesi_{plaka.Replace(" ", "")}");

            f.Controls.Add(grid);
            f.Controls.Add(panelButonlar);
            f.Controls.Add(lblUst);
            f.ShowDialog();
        }

        private void YeniAracSiparisDialog()
        {
            var f = new Form
            {
                Text = "Yeni Araç / Sipariş Girişi",
                Width = 700, Height = 620,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false
            };

            var panelUst = new Panel { Dock = DockStyle.Top, Height = 150, Padding = new Padding(10) };
            
            var lblMarka = new Label { Text = "Araç Markası:", Left = 20, Top = 20, AutoSize = true };
            var cmbMarka = new ComboBox { Left = 130, Top = 17, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMarka.Items.AddRange(new[] { "OPEL", "PEUGEOT", "CITROEN", "DS" });
            cmbMarka.SelectedIndex = 0;

            var lblModel = new Label { Text = "Araç Modeli:", Left = 20, Top = 55, AutoSize = true };
            var cmbModel = new ComboBox { Left = 130, Top = 52, Width = 150 };
            
            cmbMarka.SelectedIndexChanged += (s, e) =>
            {
                cmbModel.Items.Clear();
                switch (cmbMarka.SelectedItem?.ToString())
                {
                    case "OPEL": 
                        cmbModel.Items.AddRange(new[] { "Astra", "Corsa", "Grandland", "Frontera", "Mokka", "Crossland", "Combo", "Vivaro", "Movano", "Insignia" }); 
                        break;
                    case "PEUGEOT": 
                        cmbModel.Items.AddRange(new[] { "208", "308", "408", "508", "2008", "3008", "5008", "Rifter", "Expert", "Boxer", "301" }); 
                        break;
                    case "CITROEN": 
                        cmbModel.Items.AddRange(new[] { "C3", "C3 Aircross", "C4", "C4X", "C5 Aircross", "Berlingo", "Ami", "Jumpy", "Spacetourer", "C-Elysee" }); 
                        break;
                    case "DS": 
                        cmbModel.Items.AddRange(new[] { "DS3", "DS4", "DS7", "DS9" }); 
                        break;
                }
            };
            cmbMarka.SelectedIndex = -1;
            cmbMarka.SelectedIndex = 0;

            var lblPlaka = new Label { Text = "Plaka:", Left = 20, Top = 90, AutoSize = true };
            var txtPlaka = new TextBox { Left = 130, Top = 87, Width = 150 };

            var lblDanisman = new Label { Text = "Danışman:", Left = 310, Top = 20, AutoSize = true };
            var txtDanisman = new TextBox { Left = 400, Top = 17, Width = 150 };

            var lblDepartman = new Label { Text = "Departman:", Left = 310, Top = 55, AutoSize = true };
            var cmbDepartman = new ComboBox { Left = 400, Top = 52, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDepartman.Items.AddRange(new[] { "HASAR", "GARANTİ", "ÜCRETLİ", "AKSESUAR" });
            cmbDepartman.SelectedIndex = 0;

            var lblSevkiyat = new Label { Text = "Sevkiyat:", Left = 310, Top = 90, AutoSize = true };
            var cmbSevkiyat = new ComboBox { Left = 400, Top = 87, Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSevkiyat.Items.AddRange(new[] { "Yurtiçi", "Fransa" });
            cmbSevkiyat.SelectedIndex = 0;

            var lblSipTar = new Label { Text = "Sipariş Tarihi:", Left = 310, Top = 125, AutoSize = true };
            var dtSipTar = new DateTimePicker { Left = 400, Top = 122, Width = 150, Format = DateTimePickerFormat.Short };
            
            panelUst.Controls.AddRange(new Control[] { lblMarka, cmbMarka, lblModel, cmbModel, lblPlaka, txtPlaka, 
                lblDanisman, txtDanisman, lblDepartman, cmbDepartman, lblSevkiyat, cmbSevkiyat, lblSipTar, dtSipTar });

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

            var gridYeni = new DataGridView
            {
                Dock = DockStyle.Fill, 
                AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, 
                BackgroundColor = Color.White,
                AutoGenerateColumns = false 
            };
            
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaNo", HeaderText = "Parça No" });
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdi", HeaderText = "Parça Adı" });
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "Adet", HeaderText = "Adet" });
            gridYeni.Columns.Add(new DataGridViewTextBoxColumn { Name = "Fiyat", HeaderText = "Birim Fiyat" });

            var panelAlt = new Panel { Dock = DockStyle.Bottom, Height = 60, Padding = new Padding(10) };
            
            var btnEkleListeye = new Button
            {
                Text = "⬇️ Listeye Ekle", Left = 20, Top = 10, Width = 130, Height = 35,
                BackColor = Color.FromArgb(30, 80, 150), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnEkleListeye.FlatAppearance.BorderSize = 0;

            var btnKaydet = new Button
            {
                Text = "💾 Tümünü Kaydet", Left = 160, Top = 10, Width = 200, Height = 35,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            btnKaydet.FlatAppearance.BorderSize = 0;
            
            panelAlt.Controls.AddRange(new Control[] { btnEkleListeye, btnKaydet });

            f.Controls.Add(gridYeni);
            f.Controls.Add(panelAlt);
            f.Controls.Add(panelOrta);
            f.Controls.Add(panelUst);

            btnEkleListeye.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtParcaNo.Text)) { MessageBox.Show("Parça No giriniz."); return; }
                
                string adetStr = numAdet.Value.ToString();
                string fiyatStr = numFiyat.Value.ToString("0.00"); 
                
                gridYeni.Rows.Add(txtParcaNo.Text.Trim().ToUpper(), txtParcaAdi.Text.Trim(), adetStr, fiyatStr);
                
                txtParcaNo.Clear(); txtParcaAdi.Clear(); numAdet.Value = 1; numFiyat.Value = 0; txtParcaNo.Focus();
            };

            btnKaydet.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtPlaka.Text)) { MessageBox.Show("Plaka zorunludur."); return; }
                if (gridYeni.Rows.Count == 0) { MessageBox.Show("En az bir parça eklemelisiniz."); return; }

                gridYeni.CurrentCell = null;

                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var transaction = con.BeginTransaction();
                try
                {
                    foreach (DataGridViewRow row in gridYeni.Rows)
                    {
                        if (row.IsNewRow) continue;
                        
                        var cmd = con.CreateCommand();
                        cmd.Transaction = transaction;
                        cmd.CommandText = @"INSERT INTO Siparisler
                            (Marka, Model, Plaka, ParcaNo, ParcaAdi, Adet, BirimFiyat, Danisman, Departman, Sevkiyat, SiparisTarihi, Durum)
                            VALUES(@m, @mo, @p, @pn, @pa, @a, @f, @d, @dep, @sv, @st, 'Bekliyor')";
                        
                        cmd.Parameters.AddWithValue("@m", cmbMarka.SelectedItem!.ToString());
                        cmd.Parameters.AddWithValue("@mo", cmbModel.Text.Trim()); 
                        cmd.Parameters.AddWithValue("@p", txtPlaka.Text.Trim().ToUpper());
                        cmd.Parameters.AddWithValue("@pn", row.Cells["ParcaNo"].Value?.ToString() ?? "");
                        cmd.Parameters.AddWithValue("@pa", row.Cells["ParcaAdi"].Value?.ToString() ?? "");
                        
                        decimal.TryParse(row.Cells["Fiyat"].Value?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal fiyat);
                        int.TryParse(row.Cells["Adet"].Value?.ToString(), out int adet);
                        if (adet == 0) adet = 1; 

                        cmd.Parameters.AddWithValue("@a", adet);
                        cmd.Parameters.AddWithValue("@f", (double)fiyat);
                        cmd.Parameters.AddWithValue("@d", txtDanisman.Text.Trim());
                        cmd.Parameters.AddWithValue("@dep", cmbDepartman.SelectedItem!.ToString());
                        cmd.Parameters.AddWithValue("@sv", cmbSevkiyat.SelectedItem!.ToString());
                        cmd.Parameters.AddWithValue("@st", dtSipTar.Value.ToString("yyyy-MM-dd"));
                        
                        cmd.ExecuteNonQuery();
                    }
                    transaction.Commit();
                    MessageBox.Show($"{gridYeni.Rows.Count} adet parça başarıyla kaydedildi!", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    f.Close();
                    AraclariYukle(); RaporlariYukle();
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    MessageBox.Show("Kayıt sırasında hata oluştu:\n" + ex.Message);
                }
            };

            f.ShowDialog();
        }

        private void ParcaEkleDialog(string plaka, string marka, string model)
        {
            var f = new Form
            {
                Text = $"Araca Parça Ekle: {plaka}",
                Width = 450, Height = 420,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false
            };

            var lblParcaNo = new Label { Text = "Parça No:", Left = 20, Top = 20, AutoSize = true };
            var txtParcaNo = new TextBox { Left = 130, Top = 17, Width = 250 };

            var lblParcaAdi = new Label { Text = "Parça Adı:", Left = 20, Top = 55, AutoSize = true };
            var txtParcaAdi = new TextBox { Left = 130, Top = 52, Width = 250 };

            var lblAdet = new Label { Text = "Adet:", Left = 20, Top = 90, AutoSize = true };
            var numAdet = new NumericUpDown { Left = 130, Top = 87, Width = 250, Minimum = 1, Maximum = 999, Value = 1 };

            var lblFiyat = new Label { Text = "Birim Fiyat:", Left = 20, Top = 125, AutoSize = true };
            var numFiyat = new NumericUpDown { Left = 130, Top = 122, Width = 250, DecimalPlaces = 2, Maximum = 999999 };

            var lblDanisman = new Label { Text = "Danışman:", Left = 20, Top = 160, AutoSize = true };
            var txtDanisman = new TextBox { Left = 130, Top = 157, Width = 250 };

            var lblDepartman = new Label { Text = "Departman:", Left = 20, Top = 195, AutoSize = true };
            var cmbDepartman = new ComboBox { Left = 130, Top = 192, Width = 250, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDepartman.Items.AddRange(new[] { "HASAR", "GARANTİ", "ÜCRETLİ", "AKSESUAR" });
            cmbDepartman.SelectedIndex = 0;

            var lblSevkiyat = new Label { Text = "Sevkiyat:", Left = 20, Top = 230, AutoSize = true };
            var cmbSevkiyat = new ComboBox { Left = 130, Top = 227, Width = 250, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSevkiyat.Items.AddRange(new[] { "Yurtiçi", "Fransa" });
            cmbSevkiyat.SelectedIndex = 0;

            var btn = new Button
            {
                Text = "💾 Parçayı Kaydet", Left = 130, Top = 280, Width = 250, Height = 40,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10, FontStyle.Bold)
            };
            btn.FlatAppearance.BorderSize = 0;

            f.Controls.AddRange(new Control[] { lblParcaNo, txtParcaNo, lblParcaAdi, txtParcaAdi, lblAdet, numAdet, 
                lblFiyat, numFiyat, lblDanisman, txtDanisman, lblDepartman, cmbDepartman, lblSevkiyat, cmbSevkiyat, btn });

            btn.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtParcaNo.Text)) { MessageBox.Show("Parça No zorunludur."); return; }
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = @"INSERT INTO Siparisler
                    (Marka, Model, Plaka, ParcaNo, ParcaAdi, Adet, BirimFiyat, Danisman, Departman, Sevkiyat, SiparisTarihi, Durum)
                    VALUES(@m, @mo, @p, @pn, @pa, @a, @f, @d, @dep, @sv, @st, 'Bekliyor')";
                
                cmd.Parameters.AddWithValue("@m", marka);
                cmd.Parameters.AddWithValue("@mo", model);
                cmd.Parameters.AddWithValue("@p", plaka);
                cmd.Parameters.AddWithValue("@pn", txtParcaNo.Text.Trim().ToUpper());
                cmd.Parameters.AddWithValue("@pa", txtParcaAdi.Text.Trim());
                cmd.Parameters.AddWithValue("@a", (int)numAdet.Value);
                cmd.Parameters.AddWithValue("@f", (double)numFiyat.Value);
                cmd.Parameters.AddWithValue("@d", txtDanisman.Text.Trim());
                cmd.Parameters.AddWithValue("@dep", cmbDepartman.SelectedItem!.ToString());
                cmd.Parameters.AddWithValue("@sv", cmbSevkiyat.SelectedItem!.ToString());
                cmd.Parameters.AddWithValue("@st", DateTime.Now.ToString("yyyy-MM-dd"));
                
                cmd.ExecuteNonQuery();
                MessageBox.Show("Parça başarıyla eklendi.", "Başarılı");
                f.Close();
            };

            f.ShowDialog();
        }

        private void ExcelAktar(DataGridView grid, string varsayilanDosyaAdi)
        {
            if (grid.Rows.Count == 0)
            {
                MessageBox.Show("Aktarılacak veri bulunamadı.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "Excel CSV Dosyası|*.csv",
                FileName = $"{varsayilanDosyaAdi}_{DateTime.Now:yyyyMMdd_HHmm}.csv",
                Title = "Excel'e Aktar"
            };

            if (sfd.ShowDialog() != DialogResult.OK) return;

            try
            {
                var sb = new StringBuilder();

                var visibleColumns = grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
                var basliklar = visibleColumns.Select(c => c.HeaderText);
                sb.AppendLine(string.Join(";", basliklar));

                foreach (DataGridViewRow row in grid.Rows)
                {
                    var hucreler = new List<string>();
                    foreach (var col in visibleColumns)
                    {
                        var val = row.Cells[col.Index].Value?.ToString() ?? "";
                        if (val.Contains(";") || val.Contains("\"")) 
                            val = "\"" + val.Replace("\"", "\"\"") + "\"";
                        
                        hucreler.Add(val);
                    }
                    sb.AppendLine(string.Join(";", hucreler));
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
                MessageBox.Show($"Veriler başarıyla Excel'e aktarıldı:\n{sfd.FileName}", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Dışa aktarma sırasında hata oluştu:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
