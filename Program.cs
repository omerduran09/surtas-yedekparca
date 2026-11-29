using System;
using System.Data;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Data.Sqlite;
using System.Text;

namespace YedekParcaTakipSistemi
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new AnaForm());
        }
    }

    public class AnaForm : Form
    {
        private DataGridView gridAraclar;
        private string ConnStr;

        public AnaForm()
        {
            Text = "Yedek Parça Takip Sistemi";
            Width = 1000;
            Height = 600;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.WhiteSmoke;

            // Veritabanı Yolu
            string dbPath = Path.Combine(Application.StartupPath, "yedekparca.db");
            ConnStr = $"Data Source={dbPath};";

            VeritabaniOlustur();
            ArayuzOlustur();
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
                    BirimFiyat REAL DEFAULT 0,
                    SiparisTarihi TEXT NOT NULL,
                    Durum TEXT NOT NULL DEFAULT 'Bekliyor',
                    Danisman TEXT
                );";
            cmd.ExecuteNonQuery();
        }

        private void ArayuzOlustur()
        {
            // Üst Başlık
            var pnlHeader = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = Color.FromArgb(41, 53, 65) };
            var lblBaslik = new Label { Text = "YEDEK PARÇA TAKİP SİSTEMİ", ForeColor = Color.White, Font = new Font("Segoe UI", 16, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
            pnlHeader.Controls.Add(lblBaslik);

            // Butonlar Paneli
            var pnlButonlar = new Panel { Dock = DockStyle.Top, Height = 60, Padding = new Padding(10) };
            var btnYeniArac = new Button
            {
                Text = "➕ Yeni Araç ve Sipariş Ekle", Left = 10, Top = 12, Width = 220, Height = 36,
                BackColor = Color.FromArgb(40, 167, 69), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10, FontStyle.Bold), Cursor = Cursors.Hand
            };
            btnYeniArac.FlatAppearance.BorderSize = 0;
            btnYeniArac.Click += (s, e) => YeniKayitForm();

            var lblBilgi = new Label { Text = "💡 Parça detaylarını görmek için listedeki araça ÇİFT TIKLAYIN.", Left = 250, Top = 20, AutoSize = true, ForeColor = Color.DarkRed, Font = new Font("Segoe UI", 10) };

            pnlButonlar.Controls.AddRange(new Control[] { btnYeniArac, lblBilgi });

            // Ana Tablo (Araç Listesi)
            gridAraclar = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                EnableHeadersVisualStyles = false,
                RowTemplate = { Height = 40 }
            };

            // Tablo Tasarımı
            gridAraclar.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(41, 53, 65);
            gridAraclar.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            gridAraclar.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            gridAraclar.ColumnHeadersHeight = 40;

            // Çift Tıklama Olayı
            gridAraclar.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0)
                {
                    string marka = gridAraclar.Rows[e.RowIndex].Cells["Marka"].Value?.ToString() ?? "";
                    string plaka = gridAraclar.Rows[e.RowIndex].Cells["Plaka"].Value?.ToString() ?? "";
                    DetayForm(marka, plaka);
                }
            };

            var pnlContent = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
            pnlContent.Controls.Add(gridAraclar);

            Controls.Add(pnlContent);
            Controls.Add(pnlButonlar);
            Controls.Add(pnlHeader);

            AraclariYukle();
        }

        // ANA EKRANDAKİ ARAÇLARI LİSTELE
        private void AraclariYukle()
        {
            try
            {
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                // Farklı plakaları gruplayarak getir
                cmd.CommandText = "SELECT Marka, Plaka, COUNT(Id) AS ToplamParca FROM Siparisler GROUP BY Marka, Plaka ORDER BY Marka, Plaka";

                var dt = new DataTable();
                using var r = cmd.ExecuteReader();
                dt.Load(r);

                gridAraclar.DataSource = null;
                gridAraclar.Columns.Clear();
                gridAraclar.DataSource = dt;

                // Başlıkları düzenle
                gridAraclar.Columns["Marka"].HeaderText = "Araç Markası";
                gridAraclar.Columns["Plaka"].HeaderText = "Araç Plakası";
                gridAraclar.Columns["ToplamParca"].HeaderText = "Kayıtlı Parça Sayısı";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Liste yüklenirken hata: " + ex.Message);
            }
        }

        // ARAÇ DETAY EKRANI (Çift tıklayınca açılır)
        private void DetayForm(string marka, string plaka)
        {
            var f = new Form
            {
                Text = $"{marka} - {plaka} | Parça Sipariş Detayları",
                Width = 1100,
                Height = 600,
                StartPosition = FormStartPosition.CenterParent,
                Font = new Font("Segoe UI", 10),
                BackColor = Color.WhiteSmoke
            };

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.FromArgb(41, 53, 65) };
            pnlTop.Controls.Add(new Label { Text = $"🚗 {marka} / {plaka} PARÇA SİPARİŞLERİ", ForeColor = Color.White, Font = new Font("Segoe UI", 14, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });

            var gridDetay = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                EnableHeadersVisualStyles = false,
                RowTemplate = { Height = 35 }
            };

            gridDetay.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(41, 53, 65);
            gridDetay.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            gridDetay.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            gridDetay.ColumnHeadersHeight = 35;

            var pnlContent = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
            pnlContent.Controls.Add(gridDetay);

            // Detay Verilerini Çek
            using (var con = new SqliteConnection(ConnStr))
            {
                con.Open();
                var cmd = con.CreateCommand();
                // Sadece istenen alanları seçiyoruz
                cmd.CommandText = @"
                    SELECT ParcaNo, ParcaAdi, Adet, BirimFiyat, SiparisTarihi, Durum, Danisman 
                    FROM Siparisler 
                    WHERE Marka = @m AND Plaka = @p ORDER BY Id DESC";
                cmd.Parameters.AddWithValue("@m", marka);
                cmd.Parameters.AddWithValue("@p", plaka);

                var dt = new DataTable();
                using var r = cmd.ExecuteReader();
                dt.Load(r);

                gridDetay.DataSource = dt;

                // Başlıkları düzenle
                gridDetay.Columns["ParcaNo"].HeaderText = "Parça No";
                gridDetay.Columns["ParcaAdi"].HeaderText = "Parça Adı";
                gridDetay.Columns["Adet"].HeaderText = "Adet";
                gridDetay.Columns["BirimFiyat"].HeaderText = "Birim Fiyatı";
                gridDetay.Columns["SiparisTarihi"].HeaderText = "Sipariş Tarihi";
                gridDetay.Columns["Durum"].HeaderText = "Sipariş Durumu";
                gridDetay.Columns["Danisman"].HeaderText = "Siparişi Veren";

                // Fiyat sütununu TL olarak formatla
                gridDetay.Columns["BirimFiyat"].DefaultCellStyle.Format = "C2";
            }

            f.Controls.Add(pnlContent);
            f.Controls.Add(pnlTop);
            f.ShowDialog();
        }

        // YENİ ARAÇ VE PARÇA EKLEME FORMU
        private void YeniKayitForm()
        {
            var f = new Form
            {
                Text = "Yeni Araç ve Parça Ekle",
                Width = 500,
                Height = 550,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                Font = new Font("Segoe UI", 10),
                BackColor = Color.WhiteSmoke
            };

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.FromArgb(41, 53, 65) };
            pnlTop.Controls.Add(new Label { Text = "YENİ SİPARİŞ GİRİŞİ", ForeColor = Color.White, Font = new Font("Segoe UI", 12, FontStyle.Bold), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });

            // Form Elemanları
            var lblMarka = new Label { Text = "Araç Markası:", Left = 20, Top = 75, AutoSize = true };
            var cmbMarka = new ComboBox { Left = 150, Top = 72, Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbMarka.Items.AddRange(new[] { "OPEL", "PEUGEOT", "CITROEN", "DS" });
            cmbMarka.SelectedIndex = 0;

            var lblPlaka = new Label { Text = "Araç Plakası:", Left = 20, Top = 115, AutoSize = true };
            var txtPlaka = new TextBox { Left = 150, Top = 112, Width = 300 };

            var lblParcaNo = new Label { Text = "Parça No:", Left = 20, Top = 155, AutoSize = true };
            var txtParcaNo = new TextBox { Left = 150, Top = 152, Width = 300 };

            var lblParcaAdi = new Label { Text = "Parça Adı:", Left = 20, Top = 195, AutoSize = true };
            var txtParcaAdi = new TextBox { Left = 150, Top = 192, Width = 300 };

            var lblAdet = new Label { Text = "Adet:", Left = 20, Top = 235, AutoSize = true };
            var numAdet = new NumericUpDown { Left = 150, Top = 232, Width = 300, Minimum = 1, Maximum = 9999, Value = 1 };

            var lblFiyat = new Label { Text = "Birim Fiyatı:", Left = 20, Top = 275, AutoSize = true };
            var numFiyat = new NumericUpDown { Left = 150, Top = 272, Width = 300, DecimalPlaces = 2, Maximum = 999999 };

            var lblTarih = new Label { Text = "Sipariş Tarihi:", Left = 20, Top = 315, AutoSize = true };
            var dtTarih = new DateTimePicker { Left = 150, Top = 312, Width = 300, Format = DateTimePickerFormat.Short };

            var lblDurum = new Label { Text = "Sipariş Durumu:", Left = 20, Top = 355, AutoSize = true };
            var cmbDurum = new ComboBox { Left = 150, Top = 352, Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDurum.Items.AddRange(new[] { "Bekliyor", "Geldi" });
            cmbDurum.SelectedIndex = 0;

            var lblDanisman = new Label { Text = "Siparişi Veren:", Left = 20, Top = 395, AutoSize = true };
            var txtDanisman = new TextBox { Left = 150, Top = 392, Width = 300 };

            var btnKaydet = new Button
            {
                Text = "💾 Kaydet",
                Left = 150, Top = 450, Width = 300, Height = 40,
                BackColor = Color.FromArgb(40, 167, 69), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 11, FontStyle.Bold), Cursor = Cursors.Hand
            };
            btnKaydet.FlatAppearance.BorderSize = 0;

            // Kaydetme İşlemi
            btnKaydet.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtPlaka.Text) || string.IsNullOrWhiteSpace(txtParcaNo.Text))
                {
                    MessageBox.Show("Lütfen en az Plaka ve Parça No alanlarını doldurun.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                try
                {
                    using var con = new SqliteConnection(ConnStr);
                    con.Open();
                    var cmd = con.CreateCommand();
                    cmd.CommandText = @"
                        INSERT INTO Siparisler (Marka, Plaka, ParcaNo, ParcaAdi, Adet, BirimFiyat, SiparisTarihi, Durum, Danisman) 
                        VALUES (@m, @p, @pn, @pa, @a, @f, @t, @d, @dan)";
                    
                    cmd.Parameters.AddWithValue("@m", cmbMarka.Text);
                    cmd.Parameters.AddWithValue("@p", txtPlaka.Text.Trim().ToUpper());
                    cmd.Parameters.AddWithValue("@pn", txtParcaNo.Text.Trim().ToUpper());
                    cmd.Parameters.AddWithValue("@pa", txtParcaAdi.Text.Trim());
                    cmd.Parameters.AddWithValue("@a", (int)numAdet.Value);
                    cmd.Parameters.AddWithValue("@f", (double)numFiyat.Value);
                    cmd.Parameters.AddWithValue("@t", dtTarih.Value.ToString("yyyy-MM-dd"));
                    cmd.Parameters.AddWithValue("@d", cmbDurum.Text);
                    cmd.Parameters.AddWithValue("@dan", txtDanisman.Text.Trim());

                    cmd.ExecuteNonQuery();
                    
                    MessageBox.Show("Sipariş başarıyla eklendi.", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    f.Close();
                    AraclariYukle(); // Ana listeyi yenile
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Kayıt sırasında hata oluştu:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            f.Controls.AddRange(new Control[] {
                pnlTop, lblMarka, cmbMarka, lblPlaka, txtPlaka, lblParcaNo, txtParcaNo,
                lblParcaAdi, txtParcaAdi, lblAdet, numAdet, lblFiyat, numFiyat,
                lblTarih, dtTarih, lblDurum, cmbDurum, lblDanisman, txtDanisman, btnKaydet
            });

            f.ShowDialog();
        }
    }
}
