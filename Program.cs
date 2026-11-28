using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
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
        private static readonly string DbPath = Path.Combine(Application.StartupPath, "surtas_veri.db");
        private static string ConnStr => $"Data Source={DbPath}";

        private DataGridView gridSiparis;
        private TabControl tabMain;

        public Form1()
        {
            InitializeComponent();
            Text = "Surtaş Otomotiv - Yedek Parça Takip Sistemi";
            Width = 1300;
            Height = 780;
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
            ClientSize = new Size(1300, 780);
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
                    Plaka TEXT NOT NULL,
                    ParcaNo TEXT NOT NULL,
                    ParcaAdi TEXT,
                    Adet INTEGER NOT NULL,
                    Danisman TEXT,
                    Departman TEXT NOT NULL,
                    Sevkiyat TEXT NOT NULL,
                    SiparisTarihi TEXT NOT NULL,
                    GelisTarihi TEXT,
                    Durum TEXT NOT NULL DEFAULT 'Bekliyor'
                );
            ";
            cmd.ExecuteNonQuery();
        }

        private void AnaEkranOlustur()
        {
            tabMain = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10) };
            var tabSiparis = new TabPage("📦 Sipariş Takip");
            
            SiparisSekmeOlustur(tabSiparis);
            tabMain.TabPages.Add(tabSiparis);

            Controls.Add(tabMain);
            SiparisYukle();
        }

        private void SiparisSekmeOlustur(TabPage tab)
        {
            var filtre = new Panel { Dock = DockStyle.Top, Height = 55, Padding = new Padding(10) };

            var lblA = new Label { Text = "Arama:", Left = 10, Top = 15, AutoSize = true };
            var txtArama = new TextBox { Left = 60, Top = 12, Width = 200 };
            txtArama.TextChanged += (s, e) => SiparisYukle(txtArama.Text);

            var btnYeni = new Button
            {
                Text = "➕ Yeni Sipariş (Çoklu Parça)", Left = 280, Top = 8, Width = 200, Height = 35,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnYeni.FlatAppearance.BorderSize = 0;
            btnYeni.Click += (s, e) => YeniSiparisDialog();

            var btnGeldi = new Button
            {
                Text = "✅ Geldi Yap", Left = 490, Top = 8, Width = 120, Height = 35,
                BackColor = Color.FromArgb(40, 160, 70), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnGeldi.FlatAppearance.BorderSize = 0;
            btnGeldi.Click += (s, e) => DurumDegistir("Geldi");

            var btnSil = new Button
            {
                Text = "🗑️ Seçili Satırı Sil", Left = 620, Top = 8, Width = 140, Height = 35,
                BackColor = Color.FromArgb(200, 60, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnSil.FlatAppearance.BorderSize = 0;
            btnSil.Click += (s, e) => SiparisSil();

            var btnExcel = new Button
            {
                Text = "📥 Excel'den İçe Aktar", Left = 770, Top = 8, Width = 160, Height = 35,
                BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnExcel.FlatAppearance.BorderSize = 0;
            btnExcel.Click += (s, e) => ExcelAktar();

            filtre.Controls.AddRange(new Control[] { lblA, txtArama, btnYeni, btnGeldi, btnSil, btnExcel });

            gridSiparis = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                BackgroundColor = Color.White,
                AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(245, 248, 252) }
            };
            
            // İstenen özellik: Üzerine çift tıklandığında detayları aç
            gridSiparis.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0)
                {
                    SiparisDetayForm(Convert.ToInt32(gridSiparis.Rows[e.RowIndex].Cells["Id"].Value));
                }
            };

            tab.Controls.Add(gridSiparis);
            tab.Controls.Add(filtre);

            var timer = new System.Windows.Forms.Timer { Interval = 15000 };
            timer.Tick += (s, e) => SiparisYukle(txtArama.Text);
            timer.Start();
        }

        private void SiparisYukle(string arama = "")
        {
            if (gridSiparis == null) return;
            using var con = new SqliteConnection(ConnStr);
            con.Open();
            var cmd = con.CreateCommand();
            cmd.CommandText = @"
                SELECT Id, Marka, Plaka, ParcaNo, ParcaAdi, Adet, 
                       Danisman, Departman, Sevkiyat, 
                       IFNULL(SiparisTarihi, '') AS SiparisTarihi, 
                       IFNULL(GelisTarihi, '') AS GelisTarihi, 
                       Durum
                FROM Siparisler WHERE 1=1";

            if (!string.IsNullOrWhiteSpace(arama))
            {
                cmd.CommandText += " AND (LOWER(Plaka) LIKE @q OR LOWER(ParcaNo) LIKE @q OR LOWER(ParcaAdi) LIKE @q OR LOWER(Danisman) LIKE @q)";
                cmd.Parameters.AddWithValue("@q", "%" + arama.ToLower() + "%");
            }
            cmd.CommandText += " ORDER BY Id DESC";

            var dt = new DataTable();
            using (var r = cmd.ExecuteReader()) dt.Load(r);
            
            if (dt.Columns.Contains("SiparisTarihi")) dt.Columns["SiparisTarihi"].DataType = typeof(string);
            if (dt.Columns.Contains("GelisTarihi")) dt.Columns["GelisTarihi"].DataType = typeof(string);

            gridSiparis.AutoGenerateColumns = false;
            gridSiparis.Columns.Clear();

            // İstenen özellik: ID yerine NO yazılması
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", DataPropertyName = "Id", HeaderText = "No", Width = 50 });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Marka", DataPropertyName = "Marka", HeaderText = "Marka" });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plaka", DataPropertyName = "Plaka", HeaderText = "Plaka" });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaNo", DataPropertyName = "ParcaNo", HeaderText = "Parça No" });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "ParcaAdi", DataPropertyName = "ParcaAdi", HeaderText = "Parça Adı" });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Adet", DataPropertyName = "Adet", HeaderText = "Adet" });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Danisman", DataPropertyName = "Danisman", HeaderText = "Danışman" });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Departman", DataPropertyName = "Departman", HeaderText = "Departman" });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sevkiyat", DataPropertyName = "Sevkiyat", HeaderText = "Sevkiyat" });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "SiparisTarihi", DataPropertyName = "SiparisTarihi", HeaderText = "Sipariş Tarihi" });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "GelisTarihi", DataPropertyName = "GelisTarihi", HeaderText = "Geliş Tarihi" });
            gridSiparis.Columns.Add(new DataGridViewTextBoxColumn { Name = "Durum", DataPropertyName = "Durum", HeaderText = "Durum" });

            gridSiparis.DataSource = dt;

            foreach (DataGridViewRow row in gridSiparis.Rows)
            {
                var durum = row.Cells["Durum"].Value?.ToString();
                row.DefaultCellStyle.BackColor = durum == "Geldi" ? Color.FromArgb(220, 255, 220) : Color.White;
            }
        }

        // İstenen özellik: Çift tıklanan siparişin detay ve düzenleme ekranı
        private void SiparisDetayForm(int siparisId)
        {
            var f = new Form
            {
                Text = $"Sipariş Detayı ve Düzenleme (No: {siparisId})",
                Width = 500, Height = 480,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false
            };

            // Kontroller
            var lblMarka = new Label { Text = "Marka:", Left = 20, Top = 20, AutoSize = true };
            var cmbMarka = new ComboBox { Left = 150, Top = 17, Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMarka.Items.AddRange(new[] { "OPEL", "PEUGEOT", "CITROEN", "DS" });

            var lblPlaka = new Label { Text = "Plaka:", Left = 20, Top = 55, AutoSize = true };
            var txtPlaka = new TextBox { Left = 150, Top = 52, Width = 300 };

            var lblDanisman = new Label { Text = "Danışman:", Left = 20, Top = 90, AutoSize = true };
            var txtDanisman = new TextBox { Left = 150, Top = 87, Width = 300 };

            var lblDepartman = new Label { Text = "Departman:", Left = 20, Top = 125, AutoSize = true };
            var cmbDepartman = new ComboBox { Left = 150, Top = 122, Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDepartman.Items.AddRange(new[] { "HASAR", "GARANTİ", "MÜŞTERİ ÖDEMELİ" });

            var lblSevkiyat = new Label { Text = "Sevkiyat:", Left = 20, Top = 160, AutoSize = true };
            var cmbSevkiyat = new ComboBox { Left = 150, Top = 157, Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSevkiyat.Items.AddRange(new[] { "Yurtiçi", "Fransa" });

            var lblSipTar = new Label { Text = "Sipariş Tarihi:", Left = 20, Top = 195, AutoSize = true };
            var dtSipTar = new DateTimePicker { Left = 150, Top = 192, Width = 300, Format = DateTimePickerFormat.Short };

            var lblParcaNo = new Label { Text = "Parça No:", Left = 20, Top = 230, AutoSize = true };
            var txtParcaNo = new TextBox { Left = 150, Top = 227, Width = 300 };

            var lblParcaAdi = new Label { Text = "Parça Adı:", Left = 20, Top = 265, AutoSize = true };
            var txtParcaAdi = new TextBox { Left = 150, Top = 262, Width = 300 };

            var lblAdet = new Label { Text = "Adet:", Left = 20, Top = 300, AutoSize = true };
            var numAdet = new NumericUpDown { Left = 150, Top = 297, Width = 300, Minimum = 1, Maximum = 9999 };

            // DURUM DÜZENLEME ALANI
            var lblDurum = new Label { Text = "Sipariş Durumu:", Left = 20, Top = 335, AutoSize = true, Font = new Font("Segoe UI", 9, FontStyle.Bold) };
            var cmbDurum = new ComboBox { Left = 150, Top = 332, Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDurum.Items.AddRange(new[] { "Bekliyor", "Geldi" });

            var lblGelisTar = new Label { Text = "Geliş Tarihi:", Left = 20, Top = 370, AutoSize = true };
            var dtGelisTar = new DateTimePicker { Left = 150, Top = 367, Width = 300, Format = DateTimePickerFormat.Short, ShowCheckBox = true };

            var btnKaydet = new Button
            {
                Text = "💾 Değişiklikleri Kaydet", Left = 150, Top = 400, Width = 300, Height = 35,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnKaydet.FlatAppearance.BorderSize = 0;

            f.Controls.AddRange(new Control[] { lblMarka, cmbMarka, lblPlaka, txtPlaka, lblDanisman, txtDanisman, 
                lblDepartman, cmbDepartman, lblSevkiyat, cmbSevkiyat, lblSipTar, dtSipTar, 
                lblParcaNo, txtParcaNo, lblParcaAdi, txtParcaAdi, lblAdet, numAdet,
                lblDurum, cmbDurum, lblGelisTar, dtGelisTar, btnKaydet });

            // Veritabanından Mevcut Verileri Çek
            using (var con = new SqliteConnection(ConnStr))
            {
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "SELECT * FROM Siparisler WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", siparisId);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    cmbMarka.SelectedItem = r["Marka"].ToString();
                    txtPlaka.Text = r["Plaka"].ToString();
                    txtDanisman.Text = r["Danisman"].ToString();
                    cmbDepartman.SelectedItem = r["Departman"].ToString();
                    cmbSevkiyat.SelectedItem = r["Sevkiyat"].ToString();
                    
                    if (DateTime.TryParse(r["SiparisTarihi"].ToString(), out DateTime sTar)) dtSipTar.Value = sTar;
                    
                    txtParcaNo.Text = r["ParcaNo"].ToString();
                    txtParcaAdi.Text = r["ParcaAdi"].ToString();
                    numAdet.Value = Convert.ToDecimal(r["Adet"]);

                    cmbDurum.SelectedItem = r["Durum"].ToString();

                    if (r["GelisTarihi"] != DBNull.Value && DateTime.TryParse(r["GelisTarihi"].ToString(), out DateTime gTar))
                    {
                        dtGelisTar.Value = gTar;
                        dtGelisTar.Checked = true;
                    }
                    else
                    {
                        dtGelisTar.Checked = false;
                    }
                }
            }

            btnKaydet.Click += (s, e) =>
            {
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = @"UPDATE Siparisler SET 
                    Marka=@m, Plaka=@p, Danisman=@d, Departman=@dep, Sevkiyat=@sv, 
                    SiparisTarihi=@st, ParcaNo=@pn, ParcaAdi=@pa, Adet=@a, 
                    Durum=@dur, GelisTarihi=@gt 
                    WHERE Id=@id";
                
                cmd.Parameters.AddWithValue("@m", cmbMarka.SelectedItem?.ToString() ?? "");
                cmd.Parameters.AddWithValue("@p", txtPlaka.Text.Trim().ToUpper());
                cmd.Parameters.AddWithValue("@d", txtDanisman.Text.Trim());
                cmd.Parameters.AddWithValue("@dep", cmbDepartman.SelectedItem?.ToString() ?? "");
                cmd.Parameters.AddWithValue("@sv", cmbSevkiyat.SelectedItem?.ToString() ?? "");
                cmd.Parameters.AddWithValue("@st", dtSipTar.Value.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@pn", txtParcaNo.Text.Trim().ToUpper());
                cmd.Parameters.AddWithValue("@pa", txtParcaAdi.Text.Trim());
                cmd.Parameters.AddWithValue("@a", (int)numAdet.Value);
                cmd.Parameters.AddWithValue("@dur", cmbDurum.SelectedItem?.ToString() ?? "Bekliyor");
                
                if (dtGelisTar.Checked)
                    cmd.Parameters.AddWithValue("@gt", dtGelisTar.Value.ToString("yyyy-MM-dd"));
                else
                    cmd.Parameters.AddWithValue("@gt", DBNull.Value);

                cmd.Parameters.AddWithValue("@id", siparisId);
                
                cmd.ExecuteNonQuery();
                MessageBox.Show("Sipariş başarıyla güncellendi.", "Başarılı");
                f.Close();
                SiparisYukle(); // Listeyi yenile
            };

            f.ShowDialog();
        }

        private void YeniSiparisDialog()
        {
            var f = new Form
            {
                Text = "Yeni Sipariş Girişi",
                Width = 900, Height = 600,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false
            };

            var panelUst = new Panel { Dock = DockStyle.Top, Height = 120, Padding = new Padding(10) };
            
            var lblMarka = new Label { Text = "Araç Markası:", Left = 20, Top = 15, AutoSize = true };
            var cmbMarka = new ComboBox { Left = 120, Top = 12, Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMarka.Items.AddRange(new[] { "OPEL", "PEUGEOT", "CITROEN", "DS" });
            cmbMarka.SelectedIndex = 0;

            var lblPlaka = new Label { Text = "Plaka:", Left = 260, Top = 15, AutoSize = true };
            var txtPlaka = new TextBox { Left = 310, Top = 12, Width = 100 };

            var lblDanisman = new Label { Text = "Danışman:", Left = 430, Top = 15, AutoSize = true };
            var txtDanisman = new TextBox { Left = 500, Top = 12, Width = 120 };

            var lblDepartman = new Label { Text = "Departman:", Left = 640, Top = 15, AutoSize = true };
            var cmbDepartman = new ComboBox { Left = 720, Top = 12, Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDepartman.Items.AddRange(new[] { "HASAR", "GARANTİ", "MÜŞTERİ ÖDEMELİ" });
            cmbDepartman.SelectedIndex = 0;

            var lblSevkiyat = new Label { Text = "Sevkiyat:", Left = 20, Top = 55, AutoSize = true };
            var cmbSevkiyat = new ComboBox { Left = 120, Top = 52, Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbSevkiyat.Items.AddRange(new[] { "Yurtiçi", "Fransa" });
            cmbSevkiyat.SelectedIndex = 0;

            var lblSipTar = new Label { Text = "Sipariş Tarihi:", Left = 260, Top = 55, AutoSize = true };
            var dtSipTar = new DateTimePicker { Left = 350, Top = 52, Width = 120, Format = DateTimePickerFormat.Short };

            var lblGelisTar = new Label { Text = "Geliş Tarihi:", Left = 490, Top = 55, AutoSize = true };
            var dtGelisTar = new DateTimePicker { Left = 570, Top = 52, Width = 120, Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false };
            
            panelUst.Controls.AddRange(new Control[] { lblMarka, cmbMarka, lblPlaka, txtPlaka, lblDanisman, txtDanisman, lblDepartman, cmbDepartman, lblSevkiyat, cmbSevkiyat, lblSipTar, dtSipTar, lblGelisTar, dtGelisTar });

            var panelOrta = new Panel { Dock = DockStyle.Top, Height = 45, Padding = new Padding(10) };
            var lblParcaNo = new Label { Text = "Parça No:", Left = 20, Top = 15, AutoSize = true };
            var txtParcaNo = new TextBox { Left = 100, Top = 12, Width = 120 };
            var lblParcaAdi = new Label { Text = "Parça Adı:", Left = 240, Top = 15, AutoSize = true };
            var txtParcaAdi = new TextBox { Left = 310, Top = 12, Width = 200 };
            var lblAdet = new Label { Text = "Adet:", Left = 530, Top = 15, AutoSize = true };
            var numAdet = new NumericUpDown { Left = 570, Top = 12, Width = 60, Minimum = 1, Maximum = 999, Value = 1 };
            var btnEkleListeye = new Button
            {
                Text = "➕ Listeye Ekle", Left = 650, Top = 8, Width = 120, Height = 30,
                BackColor = Color.FromArgb(30, 80, 150), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnEkleListeye.FlatAppearance.BorderSize = 0;
            panelOrta.Controls.AddRange(new Control[] { lblParcaNo, txtParcaNo, lblParcaAdi, txtParcaAdi, lblAdet, numAdet, btnEkleListeye });

            var gridYeni = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                BackgroundColor = Color.White
            };
            gridYeni.Columns.Add("ParcaNo", "Parça No");
            gridYeni.Columns.Add("ParcaAdi", "Parça Adı");
            gridYeni.Columns.Add("Adet", "Adet");

            var panelAlt = new Panel { Dock = DockStyle.Bottom, Height = 60, Padding = new Padding(10) };
            var btnKaydet = new Button
            {
                Text = "💾 Tümünü Veritabanına Kaydet", Left = 20, Top = 10, Width = 250, Height = 40,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10, FontStyle.Bold)
            };
            btnKaydet.FlatAppearance.BorderSize = 0;
            
            var btnSilListeden = new Button
            {
                Text = "Seçili Parçayı Listeden Çıkar", Left = 280, Top = 10, Width = 200, Height = 40,
                BackColor = Color.FromArgb(200, 100, 100), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnSilListeden.FlatAppearance.BorderSize = 0;
            btnSilListeden.Click += (s, e) => { if (gridYeni.CurrentRow != null) gridYeni.Rows.Remove(gridYeni.CurrentRow); };

            panelAlt.Controls.AddRange(new Control[] { btnKaydet, btnSilListeden });

            f.Controls.Add(gridYeni);
            f.Controls.Add(panelAlt);
            f.Controls.Add(panelOrta);
            f.Controls.Add(panelUst);

            btnEkleListeye.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtParcaNo.Text)) { MessageBox.Show("Parça No giriniz."); return; }
                gridYeni.Rows.Add(txtParcaNo.Text.Trim().ToUpper(), txtParcaAdi.Text.Trim(), (int)numAdet.Value);
                txtParcaNo.Clear(); txtParcaAdi.Clear(); numAdet.Value = 1; txtParcaNo.Focus();
            };

            btnKaydet.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtPlaka.Text)) { MessageBox.Show("Plaka zorunludur."); return; }
                if (gridYeni.Rows.Count == 0) { MessageBox.Show("En az bir parça eklemelisiniz."); return; }

                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var transaction = con.BeginTransaction();
                try
                {
                    foreach (DataGridViewRow row in gridYeni.Rows)
                    {
                        var cmd = con.CreateCommand();
                        cmd.Transaction = transaction;
                        cmd.CommandText = @"INSERT INTO Siparisler
                            (Marka, Plaka, ParcaNo, ParcaAdi, Adet, Danisman, Departman, Sevkiyat, SiparisTarihi, GelisTarihi, Durum)
                            VALUES(@m, @p, @pn, @pa, @a, @d, @dep, @sv, @st, @gt, @dur)";
                        
                        cmd.Parameters.AddWithValue("@m", cmbMarka.SelectedItem!.ToString());
                        cmd.Parameters.AddWithValue("@p", txtPlaka.Text.Trim().ToUpper());
                        cmd.Parameters.AddWithValue("@pn", row.Cells[0].Value?.ToString() ?? "");
                        cmd.Parameters.AddWithValue("@pa", row.Cells[1].Value?.ToString() ?? "");
                        cmd.Parameters.AddWithValue("@a", Convert.ToInt32(row.Cells[2].Value));
                        cmd.Parameters.AddWithValue("@d", txtDanisman.Text.Trim());
                        cmd.Parameters.AddWithValue("@dep", cmbDepartman.SelectedItem!.ToString());
                        cmd.Parameters.AddWithValue("@sv", cmbSevkiyat.SelectedItem!.ToString());
                        cmd.Parameters.AddWithValue("@st", dtSipTar.Value.ToString("yyyy-MM-dd"));
                        
                        if (dtGelisTar.Checked)
                        {
                            cmd.Parameters.AddWithValue("@gt", dtGelisTar.Value.ToString("yyyy-MM-dd"));
                            cmd.Parameters.AddWithValue("@dur", "Geldi");
                        }
                        else
                        {
                            cmd.Parameters.AddWithValue("@gt", DBNull.Value);
                            cmd.Parameters.AddWithValue("@dur", "Bekliyor");
                        }
                        cmd.ExecuteNonQuery();
                    }
                    transaction.Commit();
                    MessageBox.Show($"{gridYeni.Rows.Count} adet parça başarıyla kaydedildi!", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    f.Close();
                    SiparisYukle();
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    MessageBox.Show("Kayıt sırasında hata oluştu:\n" + ex.Message);
                }
            };

            f.ShowDialog();
        }

        private int? SeciliSiparisId()
        {
            if (gridSiparis?.CurrentRow == null) return null;
            var v = gridSiparis.CurrentRow.Cells["Id"].Value;
            return v == null ? null : Convert.ToInt32(v);
        }

        private void DurumDegistir(string yeni)
        {
            var id = SeciliSiparisId();
            if (id == null) { MessageBox.Show("Lütfen bir sipariş seçin."); return; }
            using var con = new SqliteConnection(ConnStr);
            con.Open();
            var cmd = con.CreateCommand();
            cmd.CommandText = "UPDATE Siparisler SET Durum=@d, GelisTarihi=@g WHERE Id=@i";
            cmd.Parameters.AddWithValue("@d", yeni);
            cmd.Parameters.AddWithValue("@g", yeni == "Geldi" ? DateTime.Now.ToString("yyyy-MM-dd") : (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@i", id.Value);
            cmd.ExecuteNonQuery();
            SiparisYukle();
        }

        private void SiparisSil()
        {
            var id = SeciliSiparisId();
            if (id == null) return;
            if (MessageBox.Show("Silmek istediğinize emin misiniz?", "Onay", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            using var con = new SqliteConnection(ConnStr);
            con.Open();
            var cmd = con.CreateCommand();
            cmd.CommandText = "DELETE FROM Siparisler WHERE Id=@i";
            cmd.Parameters.AddWithValue("@i", id.Value);
            cmd.ExecuteNonQuery();
            SiparisYukle();
        }

        private void ExcelAktar()
        {
            using var ofd = new OpenFileDialog { Filter = "Excel/CSV Dosyası|*.csv;*.txt", Title = "Excel'den Kaydedilmiş CSV Dosyasını Seçin" };
            if (ofd.ShowDialog() != DialogResult.OK) return;

            try
            {
                var lines = File.ReadAllLines(ofd.FileName, Encoding.UTF8);
                if (lines.Length < 2) { MessageBox.Show("Dosya boş veya geçersiz."); return; }

                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var transaction = con.BeginTransaction();
                int sayac = 0;

                for (int i = 1; i < lines.Length; i++) 
                {
                    var parts = lines[i].Split(';'); 
                    if (parts.Length < 5) continue; 

                    var cmd = con.CreateCommand();
                    cmd.Transaction = transaction;
                    cmd.CommandText = @"INSERT INTO Siparisler
                        (Marka, Plaka, ParcaNo, ParcaAdi, Adet, Danisman, Departman, Sevkiyat, SiparisTarihi, Durum)
                        VALUES(@m, @p, @pn, @pa, @a, @d, @dep, @sv, @st, 'Bekliyor')";
                    
                    cmd.Parameters.AddWithValue("@m", parts.Length > 0 ? parts[0].Trim() : "BİLİNMEYEN");
                    cmd.Parameters.AddWithValue("@p", parts.Length > 1 ? parts[1].Trim() : "-");
                    cmd.Parameters.AddWithValue("@pn", parts.Length > 2 ? parts[2].Trim() : "-");
                    cmd.Parameters.AddWithValue("@pa", parts.Length > 3 ? parts[3].Trim() : "");
                    cmd.Parameters.AddWithValue("@a", parts.Length > 4 && int.TryParse(parts[4], out int a) ? a : 1);
                    cmd.Parameters.AddWithValue("@d", parts.Length > 5 ? parts[5].Trim() : "");
                    cmd.Parameters.AddWithValue("@dep", parts.Length > 6 ? parts[6].Trim() : "HASAR");
                    cmd.Parameters.AddWithValue("@sv", parts.Length > 7 ? parts[7].Trim() : "Yurtiçi");
                    cmd.Parameters.AddWithValue("@st", parts.Length > 8 ? parts[8].Trim() : DateTime.Now.ToString("yyyy-MM-dd"));
                    
                    cmd.ExecuteNonQuery();
                    sayac++;
                }
                transaction.Commit();
                MessageBox.Show($"{sayac} adet kayıt başarıyla içe aktarıldı!", "Başarılı");
                SiparisYukle();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Excel aktarımı sırasında hata:\n" + ex.Message, "Hata");
            }
        }
    }
}
