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
            // KESİN ÇÖZÜM 1: Windows'un bölge ayarlarını yoksay, programı zorla İngilizce kültürüne (nokta ondalık) ayarla.
            // Böylece virgül/nokta çakışmasından kaynaklı DataGridView hataları tamamen biter.
            System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("en-US");
            System.Threading.Thread.CurrentThread.CurrentUICulture = new CultureInfo("en-US");

            ApplicationConfiguration.Initialize();
            Application.Run(new Form1());
        }
    }

    public partial class Form1 : Form
    {
        private static readonly string DbPath = Path.Combine(Application.StartupPath, "surtas_veri.db");
        private static string ConnStr => $"Data Source={DbPath}";

        private DataGridView gridAraclar;
        private TextBox txtArama;
        private TabControl tabMain;
        private DataGridView gridRaporMarka, gridRaporTutar;

        public Form1()
        {
            InitializeComponent();
            Text = "Surtaş Otomotiv - Yedek Parça Takip Sistemi";
            Width = 1300;
            Height = 800;
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            Font = new Font("Segoe UI", 9);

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
            using var con = new SqliteConnection(ConnStr);
            con.Open();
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
                    Durum TEXT NOT NULL DEFAULT 'Bekliyor'
                );
            ";
            cmd.ExecuteNonQuery();

            try { var c = con.CreateCommand(); c.CommandText = "ALTER TABLE Siparisler ADD COLUMN Model TEXT;"; c.ExecuteNonQuery(); } catch { }
            try { var c = con.CreateCommand(); c.CommandText = "ALTER TABLE Siparisler ADD COLUMN BirimFiyat REAL DEFAULT 0;"; c.ExecuteNonQuery(); } catch { }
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
            var filtre = new Panel { Dock = DockStyle.Top, Height = 55, Padding = new Padding(10) };

            var lblA = new Label { Text = "Araç / Plaka Ara:", Left = 10, Top = 15, AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            txtArama = new TextBox { Left = 120, Top = 12, Width = 200 };
            txtArama.TextChanged += (s, e) => AraclariYukle(txtArama.Text);

            var btnYeniArac = new Button
            {
                Text = "➕ Yeni Araç ve Sipariş Ekle", Left = 340, Top = 8, Width = 200, Height = 35,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            btnYeniArac.FlatAppearance.BorderSize = 0;
            btnYeniArac.Click += (s, e) => YeniAracSiparisDialog();

            var lblBilgi = new Label { Text = "💡 Detaylar için araca ÇİFT TIKLAYIN.", Left = 560, Top = 16, AutoSize = true, ForeColor = Color.DarkRed };

            var btnListeExcel = new Button
            {
                Text = "📥 Listeyi Excel'e Aktar", Left = 820, Top = 8, Width = 170, Height = 35,
                BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnListeExcel.FlatAppearance.BorderSize = 0;
            btnListeExcel.Click += (s, e) => ExcelAktar(gridAraclar, "Arac_Listesi");

            filtre.Controls.AddRange(new Control[] { lblA, txtArama, btnYeniArac, lblBilgi, btnListeExcel });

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
                RowTemplate = { Height = 35 }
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

            var timer = new System.Windows.Forms.Timer { Interval = 15000 };
            timer.Tick += (s, e) => { AraclariYukle(txtArama.Text); RaporlariYukle(); };
            timer.Start();
        }

        private void RaporSekmeOlustur(TabPage tab)
        {
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 300 };
            
            var pnl1 = new Panel { Dock = DockStyle.Fill };
            var top1 = new Panel { Dock = DockStyle.Top, Height = 35 };
            var lblM = new Label { Text = "🚘 Marka Bazlı Araç ve Sipariş Sayıları", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold), BackColor = Color.LightSteelBlue, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(5) };
            var btnEx1 = new Button { Text = "📥 Excel'e Aktar", Dock = DockStyle.Right, Width = 120, BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnEx1.FlatAppearance.BorderSize = 0;
            
            gridRaporMarka = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, BackgroundColor = Color.White
            };

            top1.Controls.Add(btnEx1);
            top1.Controls.Add(lblM);
            pnl1.Controls.Add(gridRaporMarka);
            pnl1.Controls.Add(top1);
            split.Panel1.Controls.Add(pnl1);

            var pnl2 = new Panel { Dock = DockStyle.Fill };
            var top2 = new Panel { Dock = DockStyle.Top, Height = 35 };
            var lblT = new Label { Text = "💰 Bekleyen ve Gelen Siparişlerin Parça Tutarları", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold), BackColor = Color.LightGreen, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(5) };
            var btnEx2 = new Button { Text = "📥 Excel'e Aktar", Dock = DockStyle.Right, Width = 120, BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnEx2.FlatAppearance.BorderSize = 0;

            gridRaporTutar = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, BackgroundColor = Color.White
            };

            top2.Controls.Add(btnEx2);
            top2.Controls.Add(lblT);
            pnl2.Controls.Add(gridRaporTutar);
            pnl2.Controls.Add(top2);
            split.Panel2.Controls.Add(pnl2);

            tab.Controls.Add(split);
            
            btnEx1.Click += (s, e) => ExcelAktar(gridRaporMarka, "Marka_Raporu");
            btnEx2.Click += (s, e) => ExcelAktar(gridRaporTutar, "Tutar_Raporu");

            var timer = new System.Windows.Forms.Timer { Interval = 5000 };
            timer.Tick += (s, e) => RaporlariYukle();
            timer.Start();
        }

        private void RaporlariYukle()
        {
            if (gridRaporMarka == null || gridRaporTutar == null) return;

            using var con = new SqliteConnection(ConnStr);
            con.Open();

            var cmd1 = con.CreateCommand();
            cmd1.CommandText = @"
                SELECT Marka AS [Araç Markası], 
                       COUNT(DISTINCT Plaka) AS [Toplam Araç Sayısı],
                       COUNT(Id) AS [Toplam Sipariş (Parça)]
                FROM Siparisler 
                GROUP BY Marka";
            var dt1 = new DataTable(); using (var r = cmd1.ExecuteReader()) dt1.Load(r);
            gridRaporMarka.DataSource = dt1;

            var cmd2 = con.CreateCommand();
            cmd2.CommandText = @"
                SELECT 
                    CASE WHEN Durum = 'Geldi' THEN 'Gelen (Tamamlanan)' ELSE 'Bekleyen' END AS [Sipariş Durumu],
                    COUNT(Id) AS [Parça Adedi],
                    SUM(BirimFiyat * Adet) AS [Toplam Tutar (TL)]
                FROM Siparisler 
                GROUP BY CASE WHEN Durum = 'Geldi' THEN 'Gelen (Tamamlanan)' ELSE 'Bekleyen' END";
            var dt2 = new DataTable(); using (var r = cmd2.ExecuteReader()) dt2.Load(r);
            gridRaporTutar.DataSource = dt2;

            if (gridRaporTutar.Columns.Contains("Toplam Tutar (TL)"))
                gridRaporTutar.Columns["Toplam Tutar (TL)"]!.DefaultCellStyle.Format = "C2";
        }

        private void AraclariYukle(string arama = "")
        {
            if (gridAraclar == null) return;
            using var con = new SqliteConnection(ConnStr);
            con.Open();
            var cmd = con.CreateCommand();
            
            cmd.CommandText = @"
                SELECT Plaka, Marka, MAX(Model) AS Model, MAX(Danisman) AS Danisman, 
                       GROUP_CONCAT(DISTINCT Departman) AS Departmanlar,
                       COUNT(*) AS ToplamSiparis 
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

            gridAraclar.AutoGenerateColumns = false;
            gridAraclar.Columns.Clear();

            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plaka", DataPropertyName = "Plaka", HeaderText = "Araç Plakası" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Marka", DataPropertyName = "Marka", HeaderText = "Marka" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Model", DataPropertyName = "Model", HeaderText = "Model" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Danisman", DataPropertyName = "Danisman", HeaderText = "Danışman" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "Departmanlar", DataPropertyName = "Departmanlar", HeaderText = "Departman" });
            gridAraclar.Columns.Add(new DataGridViewTextBoxColumn { Name = "ToplamSiparis", DataPropertyName = "ToplamSiparis", HeaderText = "Toplam Sipariş" });

            gridAraclar.DataSource = dt;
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

            var panelButonlar = new Panel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(10) };
            
            var btnYeniParca = new Button
            {
                Text = "➕ Bu Araca Yeni Parça Ekle", Left = 10, Top = 8, Width = 200, Height = 32,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnYeniParca.FlatAppearance.BorderSize = 0;

            var btnGeldi = new Button
            {
                Text = "✅ Seçili Parçayı Geldi Yap", Left = 220, Top = 8, Width = 180, Height = 32,
                BackColor = Color.FromArgb(40, 160, 70), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnGeldi.FlatAppearance.BorderSize = 0;

            var btnSil = new Button
            {
                Text = "🗑️ Seçili Parçayı Sil", Left = 410, Top = 8, Width = 160, Height = 32,
                BackColor = Color.FromArgb(200, 60, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnSil.FlatAppearance.BorderSize = 0;

            var btnDetayExcel = new Button
            {
                Text = "📥 Bu Listeyi Excel'e Aktar", Left = 580, Top = 8, Width = 200, Height = 32,
                BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnDetayExcel.FlatAppearance.BorderSize = 0;

            panelButonlar.Controls.AddRange(new Control[] { btnYeniParca, btnGeldi, btnSil, btnDetayExcel });

            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, 
                ReadOnly = true, 
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false, 
                BackgroundColor = Color.White,
                AutoGenerateColumns = false
            };

            void Yukle()
            {
                // KESİN ÇÖZÜM 2: Tabloyu güncellemeden önce bağlantıyı kopar ve seçimleri sıfırla
                grid.DataSource = null;
                grid.Rows.Clear();
                grid.CurrentCell = null;

                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                
                // KESİN ÇÖZÜM 3: Sayıları ve tarihleri SQL'de doğrudan metne (String) çevir
                cmd.CommandText = @"
                    SELECT CAST(Id AS TEXT) AS Id, ParcaNo, 
                           IFNULL(ParcaAdi, '') AS ParcaAdi, 
                           CAST(Adet AS TEXT) AS Adet, 
                           PRINTF('%.2f', BirimFiyat) AS BirimFiyat, 
                           IFNULL(Danisman, '') AS Danisman, 
                           Departman, Sevkiyat, 
                           SiparisTarihi, IFNULL(GelisTarihi, '-') AS GelisTarihi, Durum
                    FROM Siparisler 
                    WHERE Plaka = @p ORDER BY Id DESC";
                cmd.Parameters.AddWithValue("@p", plaka);

                var dt = new DataTable();
                using (var r = cmd.ExecuteReader()) dt.Load(r);

                // KESİN ÇÖZÜM 4: Tüm sütunları manuel olarak TextBox tanımla
                grid.Columns.Clear();
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", DataPropertyName = "Id", HeaderText = "No", Width = 50 });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaNo", DataPropertyName = "ParcaNo", HeaderText = "Parça No" });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdi", DataPropertyName = "ParcaAdi", HeaderText = "Parça Adı" });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Adet", DataPropertyName = "Adet", HeaderText = "Adet" });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "BirimFiyat", DataPropertyName = "BirimFiyat", HeaderText = "Birim Fiyat" });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Danisman", DataPropertyName = "Danisman", HeaderText = "Danışman" });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Departman", DataPropertyName = "Departman", HeaderText = "Departman" });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sevkiyat", DataPropertyName = "Sevkiyat", HeaderText = "Sevkiyat" });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "SiparisTarihi", DataPropertyName = "SiparisTarihi", HeaderText = "Sipariş Tarihi" });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "GelisTarihi", DataPropertyName = "GelisTarihi", HeaderText = "Geliş Tarihi" });
                grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Durum", DataPropertyName = "Durum", HeaderText = "Durum" });

                grid.DataSource = dt;

                foreach (DataGridViewRow row in grid.Rows)
                {
                    var durum = row.Cells["Durum"].Value?.ToString();
                    row.DefaultCellStyle.BackColor = durum == "Geldi" ? Color.FromArgb(220, 255, 220) : Color.White;
                }
            }
            Yukle();

            btnYeniParca.Click += (s, e) => { ParcaEkleDialog(plaka, marka, model); Yukle(); };

            btnGeldi.Click += (s, e) =>
            {
                if (grid.CurrentRow == null) { MessageBox.Show("Lütfen bir parça seçin."); return; }
                int id = Convert.ToInt32(grid.CurrentRow.Cells["Id"].Value);
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "UPDATE Siparisler SET Durum='Geldi', GelisTarihi=@g WHERE Id=@i";
                cmd.Parameters.AddWithValue("@g", DateTime.Now.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@i", id);
                cmd.ExecuteNonQuery();
                Yukle(); RaporlariYukle();
            };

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
                        
                        // KÜLTÜR AYARI ÇÖZÜMÜ: Sayıları zorla ingilizce formata (nokta) çevirerek oku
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
            if (grid.DataSource == null || grid.Rows.Count == 0)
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
