using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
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
        private static readonly string DbPath =
            Path.Combine(Application.StartupPath, "surtas.db");
        private static string ConnStr => $"Data Source={DbPath}";

        private string AktifKullanici = "";
        private string AktifRol = "";

        private Panel pnlLogin, pnlMain = null!;
        private TabControl tabMain = null!;
        private DataGridView gridSiparis, gridArac, gridKullanici = null!;
        private TextBox txtArama = null!;
        private ComboBox cmbDurumFiltre = null!;
        private Label lblKullanici = null!;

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
            LoginEkraniOlustur();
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
                CREATE TABLE IF NOT EXISTS Araclar(
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Plaka TEXT NOT NULL UNIQUE,
                    Marka TEXT NOT NULL,
                    Model TEXT NOT NULL,
                    SasiNo TEXT,
                    KayitTarihi TEXT NOT NULL
                );
                CREATE TABLE IF NOT EXISTS Siparisler(
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    AracId INTEGER NOT NULL,
                    ParcaNo TEXT NOT NULL,
                    ParcaAdi TEXT,
                    SiparisTarihi TEXT NOT NULL,
                    BirimFiyat REAL NOT NULL,
                    Adet INTEGER NOT NULL,
                    Durum TEXT NOT NULL,
                    Tedarikci TEXT,
                    Notlar TEXT,
                    GelisTarihi TEXT,
                    FOREIGN KEY(AracId) REFERENCES Araclar(Id) ON DELETE CASCADE
                );
                CREATE TABLE IF NOT EXISTS Kullanicilar(
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    KullaniciAdi TEXT NOT NULL UNIQUE,
                    SifreHash TEXT NOT NULL,
                    AdSoyad TEXT NOT NULL,
                    Rol TEXT NOT NULL,
                    Aktif INTEGER NOT NULL DEFAULT 1
                );
            ";
            cmd.ExecuteNonQuery();

            var check = con.CreateCommand();
            check.CommandText = "SELECT COUNT(*) FROM Kullanicilar";
            var count = Convert.ToInt64(check.ExecuteScalar());
            if (count == 0)
            {
                var ins = con.CreateCommand();
                ins.CommandText = "INSERT INTO Kullanicilar(KullaniciAdi,SifreHash,AdSoyad,Rol,Aktif) " +
                                  "VALUES('admin',@h,'Sistem Yöneticisi','Admin',1)";
                ins.Parameters.AddWithValue("@h", Hashle("admin123"));
                ins.ExecuteNonQuery();
            }
        }

        private static string Hashle(string sifre)
        {
            using var sha = SHA256.Create();
            var b = sha.ComputeHash(Encoding.UTF8.GetBytes(sifre));
            return Convert.ToBase64String(b);
        }

        private void LoginEkraniOlustur()
        {
            pnlLogin = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(240, 244, 248) };
            Controls.Add(pnlLogin);

            var merkez = new Panel
            {
                Width = 380,
                Height = 340,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            pnlLogin.Controls.Add(merkez);
            pnlLogin.Resize += (s, e) =>
            {
                merkez.Left = (pnlLogin.Width - merkez.Width) / 2;
                merkez.Top = (pnlLogin.Height - merkez.Height) / 3;
            };
            merkez.Left = 400;
            merkez.Top = 150;

            var lblBaslik = new Label
            {
                Text = "SURTAŞ OTOMOTİV",
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 80, 150),
                TextAlign = ContentAlignment.MiddleCenter,
                Width = 380,
                Height = 40,
                Top = 20
            };
            var lblAlt = new Label
            {
                Text = "Yedek Parça Sipariş Takip Sistemi",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.Gray,
                TextAlign = ContentAlignment.MiddleCenter,
                Width = 380,
                Height = 25,
                Top = 60
            };

            var lblK = new Label { Text = "Kullanıcı Adı", Top = 110, Left = 50, AutoSize = true };
            var txtK = new TextBox { Top = 132, Left = 50, Width = 280 };
            var lblS = new Label { Text = "Şifre", Top = 168, Left = 50, AutoSize = true };
            var txtS = new TextBox { Top = 190, Left = 50, Width = 280, UseSystemPasswordChar = true };
            var btn = new Button
            {
                Text = "GİRİŞ YAP",
                Top = 235,
                Left = 50,
                Width = 280,
                Height = 40,
                BackColor = Color.FromArgb(30, 80, 150),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10, FontStyle.Bold)
            };
            btn.FlatAppearance.BorderSize = 0;

            var lblBilgi = new Label
            {
                Text = "İlk giriş: admin / admin123",
                Top = 290,
                Left = 50,
                Width = 280,
                ForeColor = Color.Gray,
                Font = new Font("Segoe UI", 8, FontStyle.Italic),
                TextAlign = ContentAlignment.MiddleCenter
            };

            merkez.Controls.AddRange(new Control[] { lblBaslik, lblAlt, lblK, txtK, lblS, txtS, btn, lblBilgi });

            btn.Click += (s, e) =>
            {
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "SELECT AdSoyad, Rol FROM Kullanicilar WHERE KullaniciAdi=@u AND SifreHash=@p AND Aktif=1";
                cmd.Parameters.AddWithValue("@u", txtK.Text.Trim());
                cmd.Parameters.AddWithValue("@p", Hashle(txtS.Text));
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    AktifKullanici = r.GetString(0);
                    AktifRol = r.GetString(1);
                    pnlLogin.Visible = false;
                    AnaEkranOlustur();
                }
                else
                {
                    MessageBox.Show("Kullanıcı adı veya şifre hatalı!", "Hata",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            txtS.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) btn.PerformClick(); };
        }

        private void AnaEkranOlustur()
        {
            pnlMain = new Panel { Dock = DockStyle.Fill };
            Controls.Add(pnlMain);
            pnlMain.BringToFront();

            var topBar = new Panel { Dock = DockStyle.Top, Height = 55, BackColor = Color.FromArgb(30, 80, 150) };
            var lblBaslik = new Label
            {
                Text = "SURTAŞ OTOMOTİV - YEDEK PARÇA TAKİP",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13, FontStyle.Bold),
                Left = 20, Top = 15, AutoSize = true
            };
            lblKullanici = new Label
            {
                Text = $"👤 {AktifKullanici} ({AktifRol})",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10),
                TextAlign = ContentAlignment.MiddleRight,
                Width = 300,
                Height = 25,
                Top = 18,
                Left = 900,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            var btnCikis = new Button
            {
                Text = "Çıkış",
                Width = 80, Height = 30, Top = 12,
                Left = 1150,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Color.FromArgb(200, 50, 50),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnCikis.FlatAppearance.BorderSize = 0;
            btnCikis.Click += (s, e) =>
            {
                pnlMain.Dispose();
                pnlLogin.Visible = true;
            };

            topBar.Controls.AddRange(new Control[] { lblBaslik, lblKullanici, btnCikis });

            tabMain = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10) };

            var tabSiparis = new TabPage("📦 Sipariş Takip");
            var tabArac = new TabPage("🚗 Araçlar");
            var tabRapor = new TabPage("📊 Raporlar");
            var tabKullanici = new TabPage("⚙️ Kullanıcılar");

            SiparisSekmeOlustur(tabSiparis);
            AracSekmeOlustur(tabArac);
            RaporSekmeOlustur(tabRapor);
            KullaniciSekmeOlustur(tabKullanici);

            tabMain.TabPages.Add(tabSiparis);
            tabMain.TabPages.Add(tabArac);
            tabMain.TabPages.Add(tabRapor);
            if (AktifRol == "Admin") tabMain.TabPages.Add(tabKullanici);

            pnlMain.Controls.Add(tabMain);
            pnlMain.Controls.Add(topBar);

            SiparisYukle();
        }

        private void SiparisSekmeOlustur(TabPage tab)
        {
            var filtre = new Panel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(10) };

            var lblA = new Label { Text = "Arama:", Left = 10, Top = 15, AutoSize = true };
            txtArama = new TextBox { Left = 60, Top = 12, Width = 220 };
            txtArama.TextChanged += (s, e) => SiparisYukle();

            var lblD = new Label { Text = "Durum:", Left = 295, Top = 15, AutoSize = true };
            cmbDurumFiltre = new ComboBox { Left = 345, Top = 12, Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbDurumFiltre.Items.AddRange(new[] { "Tümü", "Bekliyor", "Yolda", "Geldi", "İptal" });
            cmbDurumFiltre.SelectedIndex = 0;
            cmbDurumFiltre.SelectedIndexChanged += (s, e) => SiparisYukle();

            var btnYeni = new Button
            {
                Text = "➕ Yeni Sipariş", Left = 480, Top = 8, Width = 130, Height = 32,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnYeni.FlatAppearance.BorderSize = 0;
            btnYeni.Click += (s, e) => YeniSiparisDialog();

            var btnGeldi = new Button
            {
                Text = "✅ Geldi Yap", Left = 620, Top = 8, Width = 115, Height = 32,
                BackColor = Color.FromArgb(40, 160, 70), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnGeldi.FlatAppearance.BorderSize = 0;
            btnGeldi.Click += (s, e) => DurumDegistir("Geldi");

            var btnYolda = new Button
            {
                Text = "🚚 Yolda Yap", Left = 740, Top = 8, Width = 115, Height = 32,
                BackColor = Color.FromArgb(230, 150, 30), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnYolda.FlatAppearance.BorderSize = 0;
            btnYolda.Click += (s, e) => DurumDegistir("Yolda");

            var btnIptal = new Button
            {
                Text = "❌ İptal", Left = 860, Top = 8, Width = 90, Height = 32,
                BackColor = Color.FromArgb(200, 60, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnIptal.FlatAppearance.BorderSize = 0;
            btnIptal.Click += (s, e) => DurumDegistir("İptal");

            var btnSil = new Button
            {
                Text = "🗑️ Sil", Left = 955, Top = 8, Width = 80, Height = 32,
                BackColor = Color.FromArgb(120, 60, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnSil.FlatAppearance.BorderSize = 0;
            btnSil.Click += (s, e) => SiparisSil();

            var btnExcel = new Button
            {
                Text = "📥 Excel (CSV)", Left = 1040, Top = 8, Width = 120, Height = 32,
                BackColor = Color.FromArgb(60, 120, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnExcel.FlatAppearance.BorderSize = 0;
            btnExcel.Click += (s, e) => CsvAktar();

            filtre.Controls.AddRange(new Control[] { lblA, txtArama, lblD, cmbDurumFiltre,
                btnYeni, btnGeldi, btnYolda, btnIptal, btnSil, btnExcel });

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

            tab.Controls.Add(gridSiparis);
            tab.Controls.Add(filtre);

            var timer = new System.Windows.Forms.Timer { Interval = 30000 };
            timer.Tick += (s, e) => SiparisYukle();
            timer.Start();
        }

        private void SiparisYukle()
        {
            if (gridSiparis == null) return;
            using var con = new SqliteConnection(ConnStr);
            con.Open();
            var cmd = con.CreateCommand();
            cmd.CommandText = @"
                SELECT s.Id, a.Plaka, a.Marka, a.Model, s.ParcaNo, s.ParcaAdi,
                       s.SiparisTarihi, s.BirimFiyat, s.Adet,
                       (s.BirimFiyat * s.Adet) AS Toplam,
                       s.Durum, s.Tedarikci, s.GelisTarihi
                FROM Siparisler s
                INNER JOIN Araclar a ON a.Id = s.AracId
                WHERE 1=1";

            if (!string.IsNullOrWhiteSpace(txtArama.Text))
            {
                cmd.CommandText += " AND (LOWER(a.Plaka) LIKE @q OR LOWER(s.ParcaNo) LIKE @q OR LOWER(IFNULL(s.ParcaAdi,'')) LIKE @q)";
                cmd.Parameters.AddWithValue("@q", "%" + txtArama.Text.ToLower() + "%");
            }
            if (cmbDurumFiltre.SelectedIndex > 0)
            {
                cmd.CommandText += " AND s.Durum = @d";
                cmd.Parameters.AddWithValue("@d", cmbDurumFiltre.SelectedItem!.ToString());
            }
            cmd.CommandText += " ORDER BY s.Id DESC";

            var dt = new DataTable();
            using (var r = cmd.ExecuteReader()) dt.Load(r);
            gridSiparis.DataSource = dt;

            if (gridSiparis.Columns.Contains("Id")) gridSiparis.Columns["Id"]!.Visible = false;
            if (gridSiparis.Columns.Contains("BirimFiyat"))
                gridSiparis.Columns["BirimFiyat"]!.DefaultCellStyle.Format = "C2";
            if (gridSiparis.Columns.Contains("Toplam"))
                gridSiparis.Columns["Toplam"]!.DefaultCellStyle.Format = "C2";

            foreach (DataGridViewRow row in gridSiparis.Rows)
            {
                var durum = row.Cells["Durum"].Value?.ToString();
                row.DefaultCellStyle.BackColor = durum switch
                {
                    "Geldi" => Color.FromArgb(220, 255, 220),
                    "Yolda" => Color.FromArgb(255, 250, 200),
                    "İptal" => Color.FromArgb(255, 220, 220),
                    _ => Color.White
                };
            }
        }

        private void YeniSiparisDialog()
        {
            var f = new Form
            {
                Text = "Yeni Sipariş",
                Width = 480, Height = 480,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false
            };

            var cmbArac = new ComboBox { Left = 150, Top = 20, Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
            var txtParcaNo = new TextBox { Left = 150, Top = 55, Width = 280 };
            var txtParcaAdi = new TextBox { Left = 150, Top = 90, Width = 280 };
            var dtTarih = new DateTimePicker { Left = 150, Top = 125, Width = 280, Format = DateTimePickerFormat.Short };
            var numFiyat = new NumericUpDown { Left = 150, Top = 160, Width = 280, DecimalPlaces = 2, Maximum = 9999999 };
            var numAdet = new NumericUpDown { Left = 150, Top = 195, Width = 280, Minimum = 1, Maximum = 9999, Value = 1 };
            var cmbTedarikci = new ComboBox { Left = 150, Top = 230, Width = 280 };
            cmbTedarikci.Items.AddRange(new[] { "", "Opel Türkiye", "Peugeot Türkiye", "Citroen Türkiye", "DS Türkiye", "Diğer" });
            var txtNot = new TextBox { Left = 150, Top = 265, Width = 280, Height = 60, Multiline = true };
            var btn = new Button
            {
                Text = "💾 Kaydet", Left = 150, Top = 340, Width = 280, Height = 40,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btn.FlatAppearance.BorderSize = 0;

            var araclar = new List<KeyValuePair<int, string>>();
            using (var con = new SqliteConnection(ConnStr))
            {
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "SELECT Id, Plaka || ' - ' || Marka || ' ' || Model FROM Araclar ORDER BY Plaka";
                using var r = cmd.ExecuteReader();
                while (r.Read()) araclar.Add(new KeyValuePair<int, string>(r.GetInt32(0), r.GetString(1)));
            }
            if (araclar.Count == 0)
            {
                MessageBox.Show("Önce 'Araçlar' sekmesinden araç ekleyin!", "Uyarı",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                f.Close();
                return;
            }
            cmbArac.DataSource = araclar;
            cmbArac.DisplayMember = "Value";
            cmbArac.ValueMember = "Key";

            void Label(string t, int top) => f.Controls.Add(new Label { Text = t, Left = 20, Top = top + 3, AutoSize = true, Width = 125 });
            Label("Araç:", 20); Label("Parça No:", 55); Label("Parça Adı:", 90);
            Label("Sipariş Tarihi:", 125); Label("Birim Fiyat:", 160); Label("Adet:", 195);
            Label("Tedarikçi:", 230); Label("Not:", 265);

            f.Controls.AddRange(new Control[] { cmbArac, txtParcaNo, txtParcaAdi, dtTarih,
                numFiyat, numAdet, cmbTedarikci, txtNot, btn });

            btn.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtParcaNo.Text))
                {
                    MessageBox.Show("Parça No zorunludur."); return;
                }
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = @"INSERT INTO Siparisler
                    (AracId, ParcaNo, ParcaAdi, SiparisTarihi, BirimFiyat, Adet, Durum, Tedarikci, Notlar)
                    VALUES(@a, @p, @pa, @t, @f, @ad, 'Bekliyor', @td, @n)";
                cmd.Parameters.AddWithValue("@a", (int)cmbArac.SelectedValue!);
                cmd.Parameters.AddWithValue("@p", txtParcaNo.Text.Trim().ToUpper());
                cmd.Parameters.AddWithValue("@pa", txtParcaAdi.Text.Trim());
                cmd.Parameters.AddWithValue("@t", dtTarih.Value.ToString("yyyy-MM-dd"));
                cmd.Parameters.AddWithValue("@f", (double)numFiyat.Value);
                cmd.Parameters.AddWithValue("@ad", (int)numAdet.Value);
                cmd.Parameters.AddWithValue("@td", cmbTedarikci.Text);
                cmd.Parameters.AddWithValue("@n", txtNot.Text);
                cmd.ExecuteNonQuery();
                SiparisYukle();
                f.Close();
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
            cmd.Parameters.AddWithValue("@g", yeni == "Geldi" ? DateTime.Now.ToString("yyyy-MM-dd HH:mm") : (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@i", id.Value);
            cmd.ExecuteNonQuery();
            SiparisYukle();
        }

        private void SiparisSil()
        {
            var id = SeciliSiparisId();
            if (id == null) return;
            if (MessageBox.Show("Silmek istediğinize emin misiniz?", "Onay",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            using var con = new SqliteConnection(ConnStr);
            con.Open();
            var cmd = con.CreateCommand();
            cmd.CommandText = "DELETE FROM Siparisler WHERE Id=@i";
            cmd.Parameters.AddWithValue("@i", id.Value);
            cmd.ExecuteNonQuery();
            SiparisYukle();
        }

        private void CsvAktar()
        {
            if (gridSiparis?.DataSource is not DataTable dt || dt.Rows.Count == 0)
            {
                MessageBox.Show("Aktarılacak veri yok."); return;
            }
            using var sfd = new SaveFileDialog
            {
                Filter = "CSV Dosyası|*.csv",
                FileName = $"SiparisRaporu_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            };
            if (sfd.ShowDialog() != DialogResult.OK) return;

            var sb = new StringBuilder();
            var cols = dt.Columns.Cast<DataColumn>().Select(c => c.ColumnName);
            sb.AppendLine(string.Join(";", cols));
            foreach (DataRow row in dt.Rows)
            {
                var vals = dt.Columns.Cast<DataColumn>().Select(c =>
                {
                    var v = row[c]?.ToString() ?? "";
                    return v.Contains(';') ? "\"" + v + "\"" : v;
                });
                sb.AppendLine(string.Join(";", vals));
            }
            File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
            MessageBox.Show("Dosya kaydedildi:\n" + sfd.FileName);
        }

        private void AracSekmeOlustur(TabPage tab)
        {
            var panel = new Panel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(10) };

            var lblP = new Label { Text = "Plaka:", Left = 10, Top = 15, AutoSize = true };
            var txtP = new TextBox { Left = 60, Top = 12, Width = 100 };
            var lblM = new Label { Text = "Marka:", Left = 170, Top = 15, AutoSize = true };
            var cmbM = new ComboBox { Left = 220, Top = 12, Width = 110, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbM.Items.AddRange(new[] { "OPEL", "PEUGEOT", "CITROEN", "DS" });
            cmbM.SelectedIndex = 0;
            var lblMo = new Label { Text = "Model:", Left = 340, Top = 15, AutoSize = true };
            var txtMo = new TextBox { Left = 395, Top = 12, Width = 150 };
            var lblS = new Label { Text = "Şasi:", Left = 555, Top = 15, AutoSize = true };
            var txtS = new TextBox { Left = 600, Top = 12, Width = 180 };
            var btnE = new Button
            {
                Text = "➕ Ekle", Left = 790, Top = 8, Width = 100, Height = 32,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnE.FlatAppearance.BorderSize = 0;
            var btnS = new Button
            {
                Text = "🗑️ Sil", Left = 900, Top = 8, Width = 90, Height = 32,
                BackColor = Color.FromArgb(200, 60, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnS.FlatAppearance.BorderSize = 0;

            panel.Controls.AddRange(new Control[] { lblP, txtP, lblM, cmbM, lblMo, txtMo, lblS, txtS, btnE, btnS });

            gridArac = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false
            };

            tab.Controls.Add(gridArac);
            tab.Controls.Add(panel);

            void Yukle()
            {
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "SELECT Id, Plaka, Marka, Model, SasiNo, KayitTarihi FROM Araclar ORDER BY Plaka";
                var dt = new DataTable();
                using (var r = cmd.ExecuteReader()) dt.Load(r);
                gridArac.DataSource = dt;
                if (gridArac.Columns.Contains("Id")) gridArac.Columns["Id"]!.Visible = false;
            }
            Yukle();

            btnE.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtP.Text)) { MessageBox.Show("Plaka zorunlu."); return; }
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = @"INSERT INTO Araclar(Plaka,Marka,Model,SasiNo,KayitTarihi)
                                    VALUES(@p,@m,@mo,@s,@k)";
                cmd.Parameters.AddWithValue("@p", txtP.Text.Trim().ToUpper());
                cmd.Parameters.AddWithValue("@m", cmbM.SelectedItem!.ToString());
                cmd.Parameters.AddWithValue("@mo", txtMo.Text.Trim());
                cmd.Parameters.AddWithValue("@s", txtS.Text.Trim());
                cmd.Parameters.AddWithValue("@k", DateTime.Now.ToString("yyyy-MM-dd"));
                try { cmd.ExecuteNonQuery(); txtP.Clear(); txtMo.Clear(); txtS.Clear(); Yukle(); }
                catch { MessageBox.Show("Bu plaka zaten kayıtlı!"); }
            };

            btnS.Click += (s, e) =>
            {
                if (gridArac.CurrentRow == null) return;
                var id = Convert.ToInt32(gridArac.CurrentRow.Cells["Id"].Value);
                if (MessageBox.Show("Araç ve tüm siparişleri silinecek. Onaylıyor musunuz?", "Onay",
                    MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "DELETE FROM Araclar WHERE Id=@i";
                cmd.Parameters.AddWithValue("@i", id);
                cmd.ExecuteNonQuery();
                Yukle();
            };
        }

        private void RaporSekmeOlustur(TabPage tab)
        {
            var panel = new Panel { Dock = DockStyle.Top, Height = 45, Padding = new Padding(10) };
            var lbl1 = new Label { Text = "Marka Bazlı Özet:", Left = 10, Top = 15, AutoSize = true, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
            var btnYenile = new Button
            {
                Text = "🔄 Yenile", Left = 200, Top = 8, Width = 100, Height = 30,
                BackColor = Color.FromArgb(30, 80, 150), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnYenile.FlatAppearance.BorderSize = 0;
            panel.Controls.AddRange(new Control[] { lbl1, btnYenile });

            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterDistance = 600 };

            var grid1 = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false
            };
            var grid2 = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false
            };

            split.Panel1.Controls.Add(grid1);
            split.Panel2.Controls.Add(grid2);

            var lblA = new Label
            {
                Text = "▸ Marka Bazlı Toplam",
                Dock = DockStyle.Top,
                Height = 25,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                BackColor = Color.LightSteelBlue
            };
            var lblB = new Label
            {
                Text = "▸ Durum Bazlı Toplam",
                Dock = DockStyle.Top,
                Height = 25,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                BackColor = Color.LightSteelBlue
            };
            split.Panel1.Controls.Add(lblA);
            split.Panel2.Controls.Add(lblB);

            tab.Controls.Add(split);
            tab.Controls.Add(panel);

            void Yukle()
            {
                using var con = new SqliteConnection(ConnStr);
                con.Open();

                var c1 = con.CreateCommand();
                c1.CommandText = @"SELECT a.Marka AS Marka,
                                    COUNT(s.Id) AS SiparisAdedi,
                                    SUM(s.BirimFiyat * s.Adet) AS ToplamTutar
                                   FROM Siparisler s INNER JOIN Araclar a ON a.Id=s.AracId
                                   GROUP BY a.Marka ORDER BY ToplamTutar DESC";
                var dt1 = new DataTable(); using (var r = c1.ExecuteReader()) dt1.Load(r);
                grid1.DataSource = dt1;
                if (grid1.Columns.Contains("ToplamTutar"))
                    grid1.Columns["ToplamTutar"]!.DefaultCellStyle.Format = "C2";

                var c2 = con.CreateCommand();
                c2.CommandText = @"SELECT Durum,
                                    COUNT(*) AS SiparisAdedi,
                                    SUM(BirimFiyat * Adet) AS ToplamTutar
                                   FROM Siparisler GROUP BY Durum ORDER BY Durum";
                var dt2 = new DataTable(); using (var r = c2.ExecuteReader()) dt2.Load(r);
                grid2.DataSource = dt2;
                if (grid2.Columns.Contains("ToplamTutar"))
                    grid2.Columns["ToplamTutar"]!.DefaultCellStyle.Format = "C2";
            }
            Yukle();
            btnYenile.Click += (s, e) => Yukle();
        }

        private void KullaniciSekmeOlustur(TabPage tab)
        {
            var panel = new Panel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(10) };
            var lbl1 = new Label { Text = "Kullanıcı Adı:", Left = 10, Top = 15, AutoSize = true };
            var txtU = new TextBox { Left = 100, Top = 12, Width = 130 };
            var lbl2 = new Label { Text = "Ad Soyad:", Left = 240, Top = 15, AutoSize = true };
            var txtN = new TextBox { Left = 310, Top = 12, Width = 150 };
            var lbl3 = new Label { Text = "Şifre:", Left = 470, Top = 15, AutoSize = true };
            var txtP = new TextBox { Left = 515, Top = 12, Width = 120, UseSystemPasswordChar = true };
            var lbl4 = new Label { Text = "Rol:", Left = 645, Top = 15, AutoSize = true };
            var cmbR = new ComboBox { Left = 680, Top = 12, Width = 110, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbR.Items.AddRange(new[] { "Admin", "Kullanici", "Goruntuleyici" });
            cmbR.SelectedIndex = 1;
            var btnE = new Button
            {
                Text = "➕ Ekle", Left = 800, Top = 8, Width = 90, Height = 32,
                BackColor = Color.FromArgb(30, 130, 60), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            btnE.FlatAppearance.BorderSize = 0;

            panel.Controls.AddRange(new Control[] { lbl1, txtU, lbl2, txtN, lbl3, txtP, lbl4, cmbR, btnE });

            gridKullanici = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false
            };

            tab.Controls.Add(gridKullanici);
            tab.Controls.Add(panel);

            void Yukle()
            {
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = "SELECT Id, KullaniciAdi, AdSoyad, Rol, Aktif FROM Kullanicilar ORDER BY Id";
                var dt = new DataTable(); using (var r = cmd.ExecuteReader()) dt.Load(r);
                gridKullanici.DataSource = dt;
                if (gridKullanici.Columns.Contains("Id")) gridKullanici.Columns["Id"]!.Visible = false;
            }
            Yukle();

            btnE.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtU.Text) || string.IsNullOrWhiteSpace(txtP.Text))
                { MessageBox.Show("Kullanıcı adı ve şifre zorunlu."); return; }
                using var con = new SqliteConnection(ConnStr);
                con.Open();
                var cmd = con.CreateCommand();
                cmd.CommandText = @"INSERT INTO Kullanicilar(KullaniciAdi,SifreHash,AdSoyad,Rol,Aktif)
                                    VALUES(@u,@s,@n,@r,1)";
                cmd.Parameters.AddWithValue("@u", txtU.Text.Trim());
                cmd.Parameters.AddWithValue("@s", Hashle(txtP.Text));
                cmd.Parameters.AddWithValue("@n", txtN.Text.Trim());
                cmd.Parameters.AddWithValue("@r", cmbR.SelectedItem!.ToString());
                try { cmd.ExecuteNonQuery(); txtU.Clear(); txtN.Clear(); txtP.Clear(); Yukle(); }
                catch { MessageBox.Show("Bu kullanıcı adı zaten kayıtlı!"); }
            };
        }
    }
}
