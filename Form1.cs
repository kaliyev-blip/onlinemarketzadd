#nullable disable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OnlineMarket
{
    public partial class Form1 : Form
    {
        private const string NL = "\r\n";
        private static readonly CultureInfo AzCulture = CreateAzCulture();
        private static readonly Random Rnd = new Random();
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };

        private List<Product> products;
        private readonly List<CartItem> cart = new List<CartItem>();
        private readonly List<OrderRecord> orderHistory = new List<OrderRecord>();
        private readonly List<SavedAccount> savedAccounts = new List<SavedAccount>();

        private UserProfile user;
        private CourierInfo currentCourier;
        private OrderRecord currentOrder;

        private string category = "Hamısı";
        private string sortOption = "Sıralama: Standart";
        private decimal tip = 0m;
        private bool useCashback = false;
        private bool syncingCashback = false;
        private string activePromo = "";
        private bool isDarkMode = false;

        private int stage = 0;
        private int totalDeliverySeconds = 60;
        private int remainingSeconds = 60;
        private DateTime estimatedArrival;
        private int selectedRating = 0;
        private bool ratingSubmitted = false;

        private readonly List<CourierInfo> couriers = new List<CourierInfo>
        {
            new CourierInfo { Name = "Elvin Məmmədov", Phone = "+994 50 412 85 90", Vehicle = "🛵 Moped • 99-KR-412", Rating = 4.9 },
            new CourierInfo { Name = "Rəşad Əliyev", Phone = "+994 55 734 19 22", Vehicle = "🛵 Moped • 77-MK-108", Rating = 4.8 },
            new CourierInfo { Name = "Tural Həsənov", Phone = "+994 70 618 44 05", Vehicle = "🚲 Elektrik velosiped", Rating = 5.0 },
            new CourierInfo { Name = "Kamran Quliyev", Phone = "+994 77 325 60 11", Vehicle = "🚗 Avtomobil • 90-AB-524", Rating = 4.7 },
            new CourierInfo { Name = "Nicat İsmayılov", Phone = "+994 99 841 23 76", Vehicle = "🛵 Moped • 10-DL-903", Rating = 4.9 }
        };

        private static readonly string[] RatingLabels =
        {
            "Qiymət seçin",
            "1 ulduz — Bərbad 😞",
            "2 ulduz — Zəif 😕",
            "3 ulduz — Normal 🙂",
            "4 ulduz — Yaxşı 😊",
            "5 ulduz — Möhtəşəm 🤩"
        };

        private static string DataFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OnlineMarket",
            "userdata.json");

        public Form1()
        {
            InitializeComponent();
            tmrDelivery.Interval = 100;
            LoadProducts();
            LoadData();
            ApplyTheme();
            RenderSavedAccounts();
            UpdateCategoryButtons();
            UpdateTipButtons();
            RenderProducts();
            FormClosing += (s, e) => SaveData();

            if (user != null)
            {
                UpdateProfileUI();
                RefreshCart();
                ShowScreen(pnlShop);
            }
            else
            {
                RefreshCart();
                ShowScreen(pnlAuth);
            }
        }

        private void EnsureUserCollections(UserProfile profile)
        {
            if (profile == null) return;
            profile.Favorites ??= new List<string>();
            profile.SavedAddresses ??= new List<SavedAddress>();
            if (profile.SavedAddresses.Count == 0 && !string.IsNullOrWhiteSpace(profile.Address))
            {
                profile.SavedAddresses.Add(new SavedAddress
                {
                    Label = "Əsas ünvan",
                    Address = profile.Address
                });
            }
        }

        private void SyncCurrentUserToAccounts()
        {
            if (user == null) return;
            EnsureUserCollections(user);
            var existing = savedAccounts.FirstOrDefault(a =>
                a.User != null &&
                a.User.PhonePrefix == user.PhonePrefix &&
                a.User.PhoneNumber == user.PhoneNumber &&
                string.Equals(a.User.Name, user.Name, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(a.User.Surname, user.Surname, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                existing.User = user;
                existing.OrderHistory = new List<OrderRecord>(orderHistory);
                savedAccounts.Remove(existing);
                savedAccounts.Insert(0, existing);
            }
            else
            {
                savedAccounts.Insert(0, new SavedAccount
                {
                    User = user,
                    OrderHistory = new List<OrderRecord>(orderHistory)
                });
            }
        }

        private static void DecodeProfileImage(UserProfile profile)
        {
            if (profile == null || profile.ProfileImage != null || string.IsNullOrWhiteSpace(profile.ProfileImageBase64))
                return;

            try
            {
                byte[] bytes = Convert.FromBase64String(profile.ProfileImageBase64);
                using var ms = new MemoryStream(bytes);
                using var img = Image.FromStream(ms);
                profile.ProfileImage = new Bitmap(img);
            }
            catch
            {
            }
        }

        private void SaveData()
        {
            try
            {
                SyncCurrentUserToAccounts();

                string dir = Path.GetDirectoryName(DataFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var data = new SavedData
                {
                    User = user,
                    OrderHistory = orderHistory,
                    Accounts = savedAccounts,
                    IsDarkMode = isDarkMode
                };

                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(data, options);
                File.WriteAllText(DataFilePath, json);
            }
            catch
            {
            }
        }

        private void LoadData()
        {
            try
            {
                if (!File.Exists(DataFilePath)) return;
                string json = File.ReadAllText(DataFilePath);
                var data = JsonSerializer.Deserialize<SavedData>(json);
                if (data == null) return;

                isDarkMode = data.IsDarkMode;

                savedAccounts.Clear();
                if (data.Accounts != null)
                {
                    foreach (var acc in data.Accounts.Where(a => a?.User != null))
                    {
                        DecodeProfileImage(acc.User);
                        EnsureUserCollections(acc.User);
                        acc.OrderHistory ??= new List<OrderRecord>();
                        savedAccounts.Add(acc);
                    }
                }

                if (data.OrderHistory != null)
                {
                    orderHistory.Clear();
                    orderHistory.AddRange(data.OrderHistory);
                }

                if (data.User != null)
                {
                    user = data.User;
                    DecodeProfileImage(user);
                    EnsureUserCollections(user);
                    SyncCurrentUserToAccounts();
                }
            }
            catch
            {
            }
        }

        private void ApplyTheme()
        {
            if (isDarkMode)
            {
                cBg = ColorTranslator.FromHtml("#0F172A");
                cCard = ColorTranslator.FromHtml("#1E293B");
                cText = ColorTranslator.FromHtml("#F1F5F9");
                cMuted = ColorTranslator.FromHtml("#94A3B8");
                cBorder = ColorTranslator.FromHtml("#334155");
                cAccent = ColorTranslator.FromHtml("#3B82F6");
                cAccentLight = ColorTranslator.FromHtml("#1E3A8A");
            }
            else
            {
                cBg = ColorTranslator.FromHtml("#F4F6F9");
                cCard = Color.White;
                cText = ColorTranslator.FromHtml("#1E293B");
                cMuted = ColorTranslator.FromHtml("#64748B");
                cBorder = ColorTranslator.FromHtml("#E2E8F0");
                cAccent = ColorTranslator.FromHtml("#2563EB");
                cAccentLight = ColorTranslator.FromHtml("#DBEAFE");
            }

            BackColor = cBg;
            if (btnTheme != null) btnTheme.Text = isDarkMode ? "☀️" : "🌙";
            if (btnAuthTheme != null) btnAuthTheme.Text = isDarkMode ? "☀️ Gündüz" : "🌙 Gecə";

            ApplyThemeRecursive(this);

            if (btnCats != null) UpdateCategoryButtons();
            if (btnTips != null) UpdateTipButtons();
            if (btnStars != null) UpdateStarsUI();
            if (products != null) RenderProducts();
            if (flowCart != null) RefreshCart();
            if (flowSavedAccounts != null) RenderSavedAccounts();
            if (pnlTracking != null && pnlTracking.Visible) UpdateTracking();
        }

        private void ApplyThemeRecursive(Control ctrl)
        {
            foreach (Control c in ctrl.Controls)
            {
                string tag = c.Tag?.ToString() ?? "";
                if (tag == "bg") c.BackColor = cBg;
                else if (tag == "card") c.BackColor = cCard;
                else if (tag == "border") c.BackColor = cBorder;
                else if (c is FlowLayoutPanel flp)
                {
                    flp.BackColor = (flp == flowProducts) ? cBg : cCard;
                }
                else if (c is TextBox tb)
                {
                    tb.BackColor = isDarkMode ? ColorTranslator.FromHtml("#0F172A") : Color.White;
                    tb.ForeColor = cText;
                }
                else if (c is ComboBox cb)
                {
                    cb.BackColor = isDarkMode ? ColorTranslator.FromHtml("#0F172A") : Color.White;
                    cb.ForeColor = cText;
                }
                else if (c is CheckBox chk)
                {
                    chk.ForeColor = cText;
                }
                else if (c is RadioButton rb)
                {
                    rb.ForeColor = cText;
                }
                else if (c is PictureBox pic)
                {
                    pic.BackColor = cCard;
                }
                else if (c is Button btn)
                {
                    if (tag == "primary")
                    {
                        btn.BackColor = cAccent;
                        btn.ForeColor = Color.White;
                    }
                    else if (tag == "secondary")
                    {
                        btn.BackColor = cBg;
                        btn.FlatAppearance.BorderColor = cBorder;
                        if (btn.ForeColor != cSale)
                            btn.ForeColor = cText;
                    }
                }
                else if (c is Label lbl)
                {
                    if (tag == "muted") lbl.ForeColor = cMuted;
                    else if (tag == "accent") lbl.ForeColor = cAccent;
                    else if (tag == "text") lbl.ForeColor = cText;
                }

                if (c.HasChildren)
                    ApplyThemeRecursive(c);
            }
        }

        private void btnTheme_Click(object sender, EventArgs e)
        {
            isDarkMode = !isDarkMode;
            ApplyTheme();
            SaveData();
        }

        private void RenderSavedAccounts()
        {
            if (flowSavedAccounts == null) return;
            flowSavedAccounts.SuspendLayout();
            ClearControls(flowSavedAccounts);

            if (savedAccounts.Count == 0)
            {
                Lbl(
                    flowSavedAccounts,
                    "Hələ yadda saxlanılmış hesab yoxdur.\nQeydiyyatdan keçdikdən sonra hesabınız avtomatik burada saxlanılacaq.",
                    0, 0, 326, 90, 12.5f, false, cMuted, ContentAlignment.MiddleCenter).Margin = new Padding(4, 16, 4, 4);
            }
            else
            {
                foreach (var acc in savedAccounts)
                {
                    if (acc?.User == null) continue;
                    flowSavedAccounts.Controls.Add(CreateSavedAccountCard(acc));
                }
            }

            flowSavedAccounts.ResumeLayout();
        }

        private Panel CreateSavedAccountCard(SavedAccount acc)
        {
            var u = acc.User;
            var row = Pnl(null, 0, 0, 322, 78, cBg);
            row.Margin = new Padding(4, 4, 4, 6);
            row.Cursor = Cursors.Hand;

            if (u.ProfileImage != null)
            {
                var pic = new PictureBox
                {
                    Location = new Point(10, 15),
                    Size = new Size(48, 48),
                    Image = u.ProfileImage,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    BackColor = cCard,
                    BorderStyle = BorderStyle.FixedSingle,
                    Cursor = Cursors.Hand
                };
                pic.Click += (s, e) => LoginWithSavedAccount(acc);
                row.Controls.Add(pic);
            }
            else
            {
                string initials = ((u.Name?.Length > 0 ? u.Name[0].ToString() : "") +
                                   (u.Surname?.Length > 0 ? u.Surname[0].ToString() : "")).ToUpper(AzCulture);
                if (string.IsNullOrWhiteSpace(initials)) initials = "👤";
                var avatar = Lbl(row, initials, 10, 15, 48, 48, 16, true, cAccent, ContentAlignment.MiddleCenter);
                avatar.BackColor = cAccentLight;
                avatar.Cursor = Cursors.Hand;
                avatar.Click += (s, e) => LoginWithSavedAccount(acc);
            }

            string displayName = $"{u.Name} {u.Surname}" + (u.IsAgeVerified ? " 🔞" : "");
            var lblN = Lbl(row, displayName, 68, 11, 204, 22, 13.5f, true, cText);
            var lblP = Lbl(row, $"{u.Phone}  •  {Money(u.Cashback)}", 68, 34, 204, 18, 11.5f, true, cGreen);
            var lblO = Lbl(row, $"Sifariş tarixçəsi: {acc.OrderHistory?.Count ?? 0} sifariş", 68, 53, 204, 16, 11f, false, cMuted);

            lblN.Cursor = Cursors.Hand;
            lblP.Cursor = Cursors.Hand;
            lblO.Cursor = Cursors.Hand;

            row.Click += (s, e) => LoginWithSavedAccount(acc);
            lblN.Click += (s, e) => LoginWithSavedAccount(acc);
            lblP.Click += (s, e) => LoginWithSavedAccount(acc);
            lblO.Click += (s, e) => LoginWithSavedAccount(acc);

            var btnRemove = Btn(row, "✕", 280, 23, 30, 32, (s, e) => DeleteSavedAccount(acc), false);
            btnRemove.Font = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
            btnRemove.ForeColor = cSale;

            return row;
        }

        private void LoginWithSavedAccount(SavedAccount acc)
        {
            if (acc?.User == null) return;

            user = acc.User;
            DecodeProfileImage(user);
            EnsureUserCollections(user);

            orderHistory.Clear();
            if (acc.OrderHistory != null)
                orderHistory.AddRange(acc.OrderHistory);

            cart.Clear();
            tip = 0m;
            useCashback = false;
            activePromo = "";
            category = "Hamısı";

            SaveData();
            RenderSavedAccounts();
            UpdateCategoryButtons();
            UpdateTipButtons();
            UpdateProfileUI();
            RefreshCart();
            RenderProducts();
            ShowScreen(pnlShop);
        }

        private void DeleteSavedAccount(SavedAccount acc)
        {
            if (acc?.User == null) return;
            var res = MessageBox.Show(
                $"{acc.User.Name} {acc.User.Surname} hesabını yaddaşdan silmək istəyirsiniz?",
                "Hesabı sil",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;

            acc.User.ProfileImage?.Dispose();
            savedAccounts.Remove(acc);
            SaveData();
            RenderSavedAccounts();
        }

        private static CultureInfo CreateAzCulture()
        {
            try { return new CultureInfo("az-Latn-AZ"); }
            catch { return CultureInfo.CurrentCulture; }
        }

        private void ShowScreen(Panel screen)
        {
            foreach (Panel p in new[] { pnlAuth, pnlShop, pnlCheckout, pnlTracking })
                p.Visible = p == screen;
        }

        private static string Money(decimal value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture) + " AZN";
        }

        private static void ClearControls(Control parent)
        {
            while (parent.Controls.Count > 0) parent.Controls[0].Dispose();
        }

        private bool HasError(string error)
        {
            if (error != "") MessageBox.Show(error, "Xəbərdarlıq", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return error != "";
        }

        private static string CapitalizeWords(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            char[] chars = text.ToCharArray();
            bool makeUpper = true;
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsLetter(chars[i]))
                {
                    if (makeUpper)
                    {
                        chars[i] = chars[i].ToString().ToUpper(AzCulture)[0];
                        makeUpper = false;
                    }
                }
                else if (chars[i] == ' ' || chars[i] == '-')
                {
                    makeUpper = true;
                }
            }
            return new string(chars);
        }

        private void CapitalizeFirst_TextChanged(object sender, EventArgs e)
        {
            var tb = (TextBox)sender;
            int pos = tb.SelectionStart;
            string updated = CapitalizeWords(tb.Text);
            if (tb.Text != updated)
            {
                tb.Text = updated;
                tb.SelectionStart = Math.Min(pos, tb.Text.Length);
            }
        }

        private static bool PhoneDigitsOk(string digits)
        {
            return Regex.IsMatch(digits.Trim(), @"^\d{7}$");
        }

        private static string FormatPhone(string prefix, string digits)
        {
            string p = (prefix ?? "050").TrimStart('0');
            string d = digits.Trim();
            if (d.Length == 7)
                return $"+994 {p} {d.Substring(0, 3)} {d.Substring(3, 2)} {d.Substring(5, 2)}";
            return "+994" + p + d;
        }

        private string ValidateCard(string no, string date, string cvv)
        {
            if (!Regex.IsMatch(no, @"^\d{16}$")) return "Kart nömrəsi 16 rəqəmdən ibarət olmalıdır.";
            if (!Regex.IsMatch(date, @"^(0[1-9]|1[0-2])/\d{2}$")) return "Kartın bitmə tarixi MM/YY formatında olmalıdır.";
            if (!Regex.IsMatch(cvv, @"^\d{3}$")) return "CVV 3 rəqəmdən ibarət olmalıdır.";
            return "";
        }

        private string ValidateRegistration()
        {
            if (txtName.Text.Trim() == "" || txtSurname.Text.Trim() == "") return "Ad və soyad sahələrini doldurun.";
            if (!PhoneDigitsOk(txtPhone.Text)) return "Telefon nömrəsi 7 rəqəmdən ibarət olmalıdır (məs: 1234567).";
            if (txtAddress.Text.Trim() == "") return "Ünvanı daxil edin.";
            string cardError = ValidateCard(txtCardNo.Text, txtCardDate.Text, txtCvv.Text);
            if (cardError != "") return cardError;
            if (!chkTerms.Checked) return "Davam etmək üçün xidmət şərtləri ilə razılaşmalısınız.";
            return "";
        }

        private string ValidateOrder()
        {
            if (txtOrderAddress.Text.Trim() == "") return "Çatdırılma ünvanını daxil edin.";
            if (!PhoneDigitsOk(txtOrderPhone.Text)) return "Telefon nömrəsi 7 rəqəmdən ibarət olmalıdır (məs: 1234567).";
            if (Total() > 0m && rbCard.Checked && rbNewCard.Checked)
                return ValidateCard(txtNewCardNo.Text, txtNewCardDate.Text, txtNewCvv.Text);
            return "";
        }

        private void LoadProducts()
        {
            products = new List<Product>
            {
                NewProduct("🍎", "Qırmızı alma (1 kq)", "Meyvə-Tərəvəz", 2.20m, 2.80m),
                NewProduct("🍌", "Banan (1 kq)", "Meyvə-Tərəvəz", 3.10m),
                NewProduct("🍅", "Pomidor (1 kq)", "Meyvə-Tərəvəz", 2.80m, 3.50m),
                NewProduct("🥒", "Xiyar (1 kq)", "Meyvə-Tərəvəz", 1.80m),
                NewProduct("🥕", "Yerkökü (1 kq)", "Meyvə-Tərəvəz", 1.60m),
                NewProduct("🍇", "Üzüm (1 kq)", "Meyvə-Tərəvəz", 3.50m),

                NewProduct("🥛", "Süd (1 L)", "Süd", 2.50m),
                NewProduct("🧀", "Pendir (400 q)", "Süd", 5.50m, 6.90m, "1 ədəd Simit hədiyyə", true),
                NewProduct("🧈", "Kərə yağı (200 q)", "Süd", 5.40m),
                NewProduct("🥣", "Qatıq (500 q)", "Süd", 1.80m, 2.20m),

                NewProduct("🧃", "Meyvə şirəsi (1 L)", "İçkilər", 3.50m),
                NewProduct("🥤", "Kola (2 L)", "İçkilər", 2.40m, 2.90m, "Popkorn hədiyyə", true),
                NewProduct("☕", "Qəhvə (200 q)", "İçkilər", 13.00m, 15.50m, "Peçenye hədiyyə", true),
                NewProduct("💧", "Mineral su (1.5 L)", "İçkilər", 1.20m),

                NewProduct("🍫", "Şokolad", "Qəlyanaltı", 2.80m),
                NewProduct("🍪", "Peçenye", "Qəlyanaltı", 2.20m),
                NewProduct("🍿", "Popkorn", "Qəlyanaltı", 1.50m),
                NewProduct("🍬", "Konfet (300 q)", "Qəlyanaltı", 4.50m, 5.40m),
                NewProduct("🥜", "Fıstıq (200 q)", "Qəlyanaltı", 3.20m, 0m, "Mineral su hədiyyə", true),
                NewProduct("🥐", "Kruasan", "Qəlyanaltı", 1.60m),
                NewProduct("🎁", "Şokolad Seti (2+1)", "Qəlyanaltı", 5.60m, 8.40m, "3-cü şokolad hədiyyə", true),
                NewProduct("🍟", "Çipsi (140 q)", "Qəlyanaltı", 2.90m),
                NewProduct("🍘", "Suxari (100 q)", "Qəlyanaltı", 1.20m),
                NewProduct("🧀", "Saçaqlı pendir (150 q)", "Qəlyanaltı", 3.80m),

                NewProduct("🍞", "Ağ çörək", "Çörək", 0.70m),
                NewProduct("🥖", "Baton", "Çörək", 0.80m),
                NewProduct("🥯", "Simit", "Çörək", 1.00m),
                NewProduct("🫓", "Lavaş", "Çörək", 1.80m),
                NewProduct("🥨", "Kraker", "Çörək", 1.40m),
                NewProduct("🧺", "Səhər Kombo Seti", "Çörək", 4.90m, 6.20m, "50q Kərə yağı hədiyyə", true),

                NewProduct("🚬", "Winston Boz Compact", "Siqaretlər", 4.60m, 0m, "", false, true),
                NewProduct("🚬", "Winston Mentollu", "Siqaretlər", 4.60m, 0m, "", false, true),
                NewProduct("🚬", "Sobranie Ballı (Gold)", "Siqaretlər", 5.40m, 0m, "", false, true),
                NewProduct("🚬", "Qara Sobranie Nazik", "Siqaretlər", 5.10m, 0m, "", false, true),
                NewProduct("🚬", "Sobranie 2-li Set", "Siqaretlər", 10.00m, 10.80m, "Alışqan hədiyyə", true, true),
                NewProduct("🚬", "Kent 4 Silver", "Siqaretlər", 4.80m, 0m, "", false, true),
                NewProduct("🚬", "Marlboro Touch", "Siqaretlər", 5.30m, 0m, "", false, true),
                NewProduct("🚬", "Parliament Aqua Blue", "Siqaretlər", 6.00m, 0m, "", false, true),
                NewProduct("🚬", "LD Compact", "Siqaretlər", 4.20m, 0m, "", false, true),

                NewProduct("🍺", "Xırdalan Pivə (0.5 L)", "Spirtli içkilər", 1.90m, 0m, "", false, true),
                NewProduct("🍺", "NZS Pivə (0.5 L)", "Spirtli içkilər", 1.60m, 0m, "", false, true),
                NewProduct("🍺", "Efes Pilsener (0.5 L)", "Spirtli içkilər", 2.50m, 0m, "", false, true),
                NewProduct("🍻", "Xırdalan 4-lü Set", "Spirtli içkilər", 7.20m, 7.60m, "Fıstıq (50q) hədiyyə", true, true),
                NewProduct("🍾", "Organic Araq (0.5 L)", "Spirtli içkilər", 11.50m, 0m, "", false, true),
                NewProduct("🍾", "Nemiroff De Luxe (0.5 L)", "Spirtli içkilər", 16.90m, 0m, "", false, true),
                NewProduct("🍾", "Absolut Vodka (0.7 L)", "Spirtli içkilər", 34.90m, 38.50m, "", false, true),
                NewProduct("🍾", "Beluga Noble (0.7 L)", "Spirtli içkilər", 58.00m, 0m, "2 ədəd enerji içkisi hədiyyə", true, true),
                NewProduct("🥃", "Jägermeister (0.7 L)", "Spirtli içkilər", 44.90m, 49.00m, "Şot stəkanı hədiyyə", true, true),
                NewProduct("🥃", "Jameson Viski (0.7 L)", "Spirtli içkilər", 46.50m, 0m, "", false, true),
                NewProduct("🥃", "Jack Daniel's (0.7 L)", "Spirtli içkilər", 54.90m, 0m, "", false, true),
                NewProduct("🥃", "Chivas Regal 12 (0.7 L)", "Spirtli içkilər", 69.00m, 75.00m, "Buz qəlibi hədiyyə", true, true),
                NewProduct("🍷", "Savalan Qırmızı Şərab", "Spirtli içkilər", 14.50m, 0m, "", false, true)
            };
        }

        private static Product NewProduct(string emoji, string name, string cat, decimal price, decimal oldPrice = 0m, string giftNote = "", bool isSpecialOffer = false, bool isAgeRestricted = false)
        {
            return new Product
            {
                Emoji = emoji,
                Name = name,
                Category = cat,
                Price = price,
                OldPrice = oldPrice,
                GiftNote = giftNote,
                IsSpecialOffer = isSpecialOffer,
                IsAgeRestricted = isAgeRestricted
            };
        }

        private Color CategoryColor(string cat)
        {
            if (isDarkMode)
            {
                return cat switch
                {
                    "Meyvə-Tərəvəz" => ColorTranslator.FromHtml("#143322"),
                    "Süd" => ColorTranslator.FromHtml("#162B45"),
                    "İçkilər" => ColorTranslator.FromHtml("#3D2814"),
                    "Çörək" => ColorTranslator.FromHtml("#3B3214"),
                    "Siqaretlər" => ColorTranslator.FromHtml("#263238"),
                    "Spirtli içkilər" => ColorTranslator.FromHtml("#331B3F"),
                    _ => ColorTranslator.FromHtml("#3D1B2A")
                };
            }

            return cat switch
            {
                "Meyvə-Tərəvəz" => ColorTranslator.FromHtml("#E8F5E9"),
                "Süd" => ColorTranslator.FromHtml("#E3F2FD"),
                "İçkilər" => ColorTranslator.FromHtml("#FFF3E0"),
                "Çörək" => ColorTranslator.FromHtml("#FFF8E1"),
                "Siqaretlər" => ColorTranslator.FromHtml("#ECEFF1"),
                "Spirtli içkilər" => ColorTranslator.FromHtml("#F3E5F5"),
                _ => ColorTranslator.FromHtml("#FCE4EC")
            };
        }

        private bool IsFavorite(Product p)
        {
            return user?.Favorites != null && user.Favorites.Contains(p.Name);
        }

        private void ToggleFavorite(Product p)
        {
            if (user == null) return;
            EnsureUserCollections(user);
            if (user.Favorites.Contains(p.Name))
                user.Favorites.Remove(p.Name);
            else
                user.Favorites.Add(p.Name);

            SaveData();
            RenderProducts();
        }

        private bool Matches(Product p)
        {
            bool inCategory = category == "Hamısı"
                || (category == "❤️ Sevimlilər" && IsFavorite(p))
                || (category == "Endirimlər" && p.OnSale)
                || (category == "🎁 Təkliflər" && (p.IsSpecialOffer || p.HasGift))
                || p.Category == category;
            return inCategory && p.Name.Contains(txtSearch.Text.Trim(), StringComparison.CurrentCultureIgnoreCase);
        }

        private IEnumerable<Product> ApplySort(IEnumerable<Product> list)
        {
            return sortOption switch
            {
                "Ucuzdan bahaya" => list.OrderBy(p => p.Price),
                "Bahadan ucuza" => list.OrderByDescending(p => p.Price),
                "Ən çox endirimlilər" => list.OrderByDescending(p => p.DiscountPercent).ThenByDescending(p => p.HasGift),
                _ => list
            };
        }

        private void RenderProducts()
        {
            flowProducts.SuspendLayout();
            ClearControls(flowProducts);
            foreach (var p in ApplySort(products.Where(Matches)))
                flowProducts.Controls.Add(CreateCard(p));
            if (flowProducts.Controls.Count == 0)
            {
                string emptyMsg = category == "❤️ Sevimlilər"
                    ? "Sevimli məhsulunuz yoxdur. Məhsul kartındakı ❤️ işarəsinə klikləyin."
                    : "Məhsul tapılmadı";
                Lbl(flowProducts, emptyMsg, 0, 0, 560, 40, 15, false, cMuted);
            }
            flowProducts.ResumeLayout();
        }

        private Panel CreateCard(Product p)
        {
            var card = Pnl(null, 0, 0, 204, 288, cCard);
            card.Margin = new Padding(8);

            var emoji = Lbl(card, p.Emoji, 0, 0, 204, 104, 48, false, cText, ContentAlignment.MiddleCenter);
            emoji.BackColor = CategoryColor(p.Category);
            emoji.Font = new Font("Segoe UI Emoji", 48f, GraphicsUnit.Pixel);

            if (p.OnSale)
            {
                var badge = Lbl(emoji, "-" + p.DiscountPercent + "%", 8, 8, 52, 22, 12, true, Color.White, ContentAlignment.MiddleCenter);
                badge.BackColor = cSale;
            }
            if (p.HasGift)
            {
                var giftBadge = Lbl(emoji, "🎁 Hədiyyə", 76, 8, 86, 22, 11, true, Color.White, ContentAlignment.MiddleCenter);
                giftBadge.BackColor = cGreen;
            }
            else if (p.IsAgeRestricted)
            {
                var ageBadge = Lbl(emoji, "18+", 122, 8, 40, 22, 11, true, Color.White, ContentAlignment.MiddleCenter);
                ageBadge.BackColor = ColorTranslator.FromHtml("#37474F");
            }

            bool fav = IsFavorite(p);
            var btnFav = new Button
            {
                Text = fav ? "❤️" : "🤍",
                Location = new Point(168, 6),
                Size = new Size(30, 28),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = cCard,
                Font = new Font("Segoe UI Emoji", 12.5f, GraphicsUnit.Pixel)
            };
            btnFav.FlatAppearance.BorderSize = 1;
            btnFav.FlatAppearance.BorderColor = cBorder;
            btnFav.Click += (s, e) => ToggleFavorite(p);
            emoji.Controls.Add(btnFav);

            Lbl(card, p.Name, 10, 110, 184, 36, 13.5f, true);
            Lbl(card, p.Category, 10, 146, 184, 18, 11.5f, false, cMuted);

            if (p.HasGift)
                Lbl(card, "🎁 " + p.GiftNote, 10, 166, 184, 20, 11.5f, true, cGreen);

            Lbl(card, Money(p.Price), 10, 190, 104, 26, 17, true, p.OnSale ? cSale : cText);
            if (p.OnSale)
            {
                var old = Lbl(card, Money(p.OldPrice), 116, 193, 78, 22, 12.5f, false, cMuted);
                old.Font = new Font(old.Font, FontStyle.Strikeout);
            }

            Btn(card, "Əlavə et", 10, 236, 184, 40, (s, e) => AddToCart(p));
            return card;
        }

        private static bool IsValidAzFin(string fin)
        {
            if (string.IsNullOrWhiteSpace(fin) || fin.Length != 7) return false;
            if (!Regex.IsMatch(fin, @"^[A-HJ-NP-PR-Z0-9]{7}$")) return false;
            return fin.Any(char.IsLetter) && fin.Any(char.IsDigit);
        }

        private static int CalculateAge(DateTime birthDate)
        {
            DateTime today = DateTime.Today;
            int age = today.Year - birthDate.Year;
            if (birthDate.Date > today.AddYears(-age)) age--;
            return age;
        }

        private async Task<(bool Ok, string Message)> CheckFinVerificationAsync(string docSeries, string docNo, string fin, DateTime birthDate)
        {
            try
            {
                string apiUrl = Environment.GetEnvironmentVariable("AZ_FIN_VERIFY_URL");
                if (!string.IsNullOrWhiteSpace(apiUrl))
                {
                    var payload = JsonSerializer.Serialize(new
                    {
                        series = docSeries,
                        documentNumber = docNo,
                        fin = fin,
                        birthDate = birthDate.ToString("yyyy-MM-dd")
                    });
                    using var content = new StringContent(payload, System.Text.Encoding.UTF8, "application/json");
                    using var resp = await Http.PostAsync(apiUrl, content);
                    if (resp.IsSuccessStatusCode)
                    {
                        string body = await resp.Content.ReadAsStringAsync();
                        using var doc = JsonDocument.Parse(body);
                        if (doc.RootElement.TryGetProperty("isAdult", out var isAdultProp) && isAdultProp.GetBoolean())
                            return (true, "Onlayn FİN və 18+ yaş doğrulaması uğurla tamamlandı.");
                        return (false, "Onlayn yoxlamaya əsasən 18+ yaş tələbi ödənilmir.");
                    }
                }
            }
            catch
            {
            }

            await Task.Delay(650);
            int age = CalculateAge(birthDate);
            if (age < 18)
                return (false, $"Yaşınız {age}-dir. 18 yaşı tamam olmamış şəxslərə siqaret və spirtli içki satışı qadağandır.");

            return (true, $"Şəxsiyyət vəsiqəsi ({docSeries}{docNo} • FİN: {fin}) və yaş ({age}) təsdiqləndi.");
        }

        private bool VerifyAge18Plus()
        {
            if (user != null && user.IsAgeVerified) return true;

            using var dlg = new Form
            {
                Text = "18+ Yaş Doğrulaması",
                Size = new Size(460, 440),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = cCard
            };

            Lbl(dlg, "🔞 18+ Yaş Doğrulaması", 24, 18, 400, 30, 20, true, cSale);
            Lbl(dlg, "Siqaret və spirtli içki almaq üçün şəxsiyyət vəsiqənizin FİN kodunu və doğum tarixinizi təsdiqləyin.", 24, 52, 400, 36, 12.5f, false, cMuted);

            Lbl(dlg, "Vəsiqə seriyası və nömrəsi", 24, 100, 400, 20, 12.5f, true);
            var cmbSeries = Cmb(dlg, 24, 122, 82, 30, new[] { "AZE", "AA" });
            var txtDocNo = Txt(dlg, 114, 122, 310, 30, 8, "12345678");
            txtDocNo.KeyPress += OnlyDigits_KeyPress;

            Lbl(dlg, "FİN kod (7 simvol)", 24, 164, 400, 20, 12.5f, true);
            var txtFin = Txt(dlg, 24, 186, 400, 30, 7, "Məs: 5AB12CD");
            txtFin.CharacterCasing = CharacterCasing.Upper;

            Lbl(dlg, "Doğum tarixi", 24, 228, 400, 20, 12.5f, true);
            var dtpBirth = new DateTimePicker
            {
                Location = new Point(24, 250),
                Size = new Size(400, 30),
                Format = DateTimePickerFormat.Short,
                MaxDate = DateTime.Today,
                Value = DateTime.Today.AddYears(-21),
                Font = new Font("Segoe UI", 13.5f, GraphicsUnit.Pixel)
            };
            dlg.Controls.Add(dtpBirth);

            var chkConfirmId = new CheckBox
            {
                Text = "Şəxsiyyət vəsiqəsi məlumatlarımın 18+ yoxlanışı üçün istifadəsinə razıyam",
                Location = new Point(24, 294),
                Size = new Size(400, 26),
                Font = new Font("Segoe UI", 12f, GraphicsUnit.Pixel),
                ForeColor = cText
            };
            dlg.Controls.Add(chkConfirmId);

            var lblStatus = Lbl(dlg, "", 24, 324, 400, 32, 12, true, cMuted);

            Button btnCancel = null;
            Button btnVerify = null;

            btnCancel = Btn(dlg, "Ləğv et", 176, 362, 112, 40, (s, e) =>
            {
                dlg.DialogResult = DialogResult.Cancel;
                dlg.Close();
            }, false);

            btnVerify = Btn(dlg, "Yoxla və Təsdiqlə", 296, 362, 128, 40, async (s, e) =>
            {
                string docSeries = cmbSeries.SelectedItem?.ToString() ?? "AZE";
                string docNo = txtDocNo.Text.Trim();
                string fin = txtFin.Text.Trim().ToUpperInvariant();

                if (!Regex.IsMatch(docNo, @"^\d{7,8}$"))
                {
                    lblStatus.ForeColor = cSale;
                    lblStatus.Text = "Vəsiqə nömrəsi 7 və ya 8 rəqəmdən ibarət olmalıdır.";
                    return;
                }
                if (!IsValidAzFin(fin))
                {
                    lblStatus.ForeColor = cSale;
                    lblStatus.Text = "FİN kod 7 simvol (hərf və rəqəm, I/O/Q istisna) olmalıdır.";
                    return;
                }
                if (!chkConfirmId.Checked)
                {
                    lblStatus.ForeColor = cSale;
                    lblStatus.Text = "Davam etmək üçün razılıq xanasını işarələyin.";
                    return;
                }

                btnVerify.Enabled = false;
                btnCancel.Enabled = false;
                lblStatus.ForeColor = cAccent;
                lblStatus.Text = "🔄 FİN və yaş məlumatları yoxlanılır...";

                var result = await CheckFinVerificationAsync(docSeries, docNo, fin, dtpBirth.Value.Date);
                if (!result.Ok)
                {
                    lblStatus.ForeColor = cSale;
                    lblStatus.Text = "❌ " + result.Message;
                    btnVerify.Enabled = true;
                    btnCancel.Enabled = true;
                    return;
                }

                if (user != null)
                {
                    user.IsAgeVerified = true;
                    user.VerifiedFin = fin;
                    user.BirthDate = dtpBirth.Value.Date;
                    SaveData();
                    UpdateProfileUI();
                }

                MessageBox.Show(result.Message, "18+ Təsdiqləndi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            });

            return dlg.ShowDialog(this) == DialogResult.OK;
        }

        private void AddToCart(Product p)
        {
            if (p.IsAgeRestricted && !VerifyAge18Plus())
                return;

            var item = cart.FirstOrDefault(c => c.Item == p);
            if (item == null) cart.Add(new CartItem { Item = p, Qty = 1 });
            else item.Qty++;
            RefreshCart();
        }

        private void ChangeQty(CartItem c, int delta)
        {
            c.Qty += delta;
            if (c.Qty <= 0) cart.Remove(c);
            RefreshCart();
        }

        private Panel CreateCartRow(CartItem c)
        {
            var row = Pnl(null, 0, 0, 304, 60, cBg);
            row.Margin = new Padding(10, 4, 0, 4);
            string title = c.Item.HasGift ? c.Item.Name + " 🎁" : c.Item.Name;
            Lbl(row, title, 8, 6, 182, 22, 12.5f, true);
            Lbl(row, Money(c.Item.Price * c.Qty), 8, 30, 182, 20, 12, false, cMuted);
            Btn(row, "-", 194, 15, 30, 30, (s, e) => ChangeQty(c, -1), false);
            Lbl(row, c.Qty.ToString(), 224, 15, 28, 30, 14, true, cText, ContentAlignment.MiddleCenter);
            Btn(row, "+", 256, 15, 30, 30, (s, e) => ChangeQty(c, 1), false);
            return row;
        }

        private decimal Subtotal() => cart.Sum(c => c.Item.Price * c.Qty);

        private decimal PromoDiscount()
        {
            if (activePromo == "BAKU10") return Math.Round(Subtotal() * 0.10m, 2);
            return 0m;
        }

        private decimal Delivery()
        {
            if (cart.Count == 0 || Subtotal() >= 20m || activePromo == "PULSUZ") return 0m;
            return 2.00m;
        }

        private decimal CashbackUsed()
        {
            if (!useCashback || user == null || user.Cashback <= 0m || cart.Count == 0) return 0m;
            decimal payable = Math.Max(0m, Subtotal() - PromoDiscount() + Delivery() + tip);
            return Math.Min(user.Cashback, payable);
        }

        private decimal Total() => Math.Max(0m, Subtotal() - PromoDiscount() + Delivery() + tip - CashbackUsed());

        private string DeliveryText() => cart.Count > 0 && Delivery() == 0m ? "Pulsuz" : Money(Delivery());

        private List<string> ActiveGifts()
        {
            var gifts = new List<string>();
            foreach (var c in cart.Where(x => x.Item.HasGift))
                gifts.Add(c.Qty > 1 ? $"{c.Item.GiftNote} (x{c.Qty})" : c.Item.GiftNote);
            if (Subtotal() >= 30m)
                gifts.Add("Şokolad (30 AZN+ sifariş hədiyyəsi)");
            return gifts;
        }

        private void SyncCashbackCheckboxes()
        {
            syncingCashback = true;
            decimal avail = user?.Cashback ?? 0m;
            string text = $"Cashback istifadə et ({Money(avail)})";
            chkUseCashback.Text = text;
            chkCheckoutCashback.Text = text;
            chkUseCashback.Enabled = avail > 0m;
            chkCheckoutCashback.Enabled = avail > 0m;
            if (avail <= 0m) useCashback = false;
            chkUseCashback.Checked = useCashback;
            chkCheckoutCashback.Checked = useCashback;
            syncingCashback = false;
        }

        private void RefreshCart()
        {
            ClearControls(flowCart);
            foreach (var c in cart) flowCart.Controls.Add(CreateCartRow(c));
            if (cart.Count == 0)
                Lbl(flowCart, "Səbət boşdur", 0, 0, 304, 60, 14, false, cMuted, ContentAlignment.MiddleCenter).Margin = new Padding(10, 4, 0, 4);

            SyncCashbackCheckboxes();

            decimal sub = Subtotal();
            if (cart.Count == 0)
            {
                lblFreeDeliveryHint.Text = "Çatdırılma 2.00 AZN • 20 AZN+ pulsuz";
                lblFreeDeliveryHint.ForeColor = cMuted;
            }
            else if (sub >= 20m || activePromo == "PULSUZ")
            {
                lblFreeDeliveryHint.Text = "🎉 Pulsuz çatdırılma aktivdir!";
                lblFreeDeliveryHint.ForeColor = cGreen;
            }
            else
            {
                lblFreeDeliveryHint.Text = $"Pulsuz çatdırılmaya {Money(20m - sub)} qaldı";
                lblFreeDeliveryHint.ForeColor = cAccent;
            }

            lblSubtotal.Text = Money(sub);
            lblDelivery.Text = DeliveryText();
            lblTip.Text = Money(tip);
            lblCashbackUsed.Text = "-" + Money(CashbackUsed());
            lblTotal.Text = Money(Total());

            var gifts = ActiveGifts();
            lblCartGifts.Text = gifts.Count > 0
                ? "🎁 Hədiyyələr: " + string.Join(", ", gifts)
                : "💡 30 AZN+ sifarişdə Şokolad hədiyyə!";
            lblCartGifts.ForeColor = gifts.Count > 0 ? cGreen : cMuted;
        }

        private void RefreshCheckoutSummary()
        {
            SyncCashbackCheckboxes();
            var lines = new List<string>
            {
                "Ara cəm: " + Money(Subtotal()),
                "Çatdırılma: " + DeliveryText(),
                "Bəxşiş: " + Money(tip)
            };
            if (PromoDiscount() > 0m)
                lines.Add($"Promo ({activePromo}): -" + Money(PromoDiscount()));
            else if (activePromo == "PULSUZ")
                lines.Add("Promo (PULSUZ): Pulsuz çatdırılma");

            if (CashbackUsed() > 0m)
                lines.Add("Cashback istifadəsi: -" + Money(CashbackUsed()));

            var gifts = ActiveGifts();
            if (gifts.Count > 0)
                lines.Add("🎁 Hədiyyələr: " + string.Join(", ", gifts));

            lblOrderSum.Text = string.Join(NL, lines);
            decimal finalTotal = Total();
            lblOrderTotal.Text = "Yekun: " + Money(finalTotal);
            decimal earn = Math.Round(finalTotal * 0.03m, 2);
            lblOrderEarn.Text = finalTotal == 0m
                ? "✨ Bütün məbləğ Cashback balansı ilə ödənilir!"
                : $"💰 Bu sifarişdən +{Money(earn)} cashback qazanacaqsınız";
        }

        private void UpdateCategoryButtons()
        {
            foreach (var b in btnCats) SetActive(b, b.Text == category);
        }

        private void UpdateTipButtons()
        {
            foreach (var b in btnTips) SetActive(b, (decimal)b.Tag == tip);
        }

        private void UpdateProfileUI()
        {
            if (user == null) return;
            lblUserName.Text = user.Name + " " + user.Surname + (user.IsAgeVerified ? " 🔞" : "");
            lblCashback.Text = "Cashback: " + Money(user.Cashback);
            picProfile.Image = user.ProfileImage;
            SyncCashbackCheckboxes();
        }

        private string PaymentMethod()
        {
            if (Total() == 0m && CashbackUsed() > 0m) return "Cashback balansı (Tam ödəniş)";
            string suffix = CashbackUsed() > 0m ? $" + Cashback ({Money(CashbackUsed())})" : "";
            if (rbCash.Checked) return "Nağd ödəniş" + suffix;
            string no = rbNewCard.Checked ? txtNewCardNo.Text : user.CardNo;
            return "Kart (**** " + no.Substring(no.Length - 4) + ")" + suffix;
        }

        private void UpdateTracking()
        {
            int elapsed = totalDeliverySeconds - remainingSeconds;
            int pct = totalDeliverySeconds > 0 ? Math.Clamp((int)Math.Round(elapsed * 100.0 / totalDeliverySeconds), 0, 100) : 100;
            prgTrack.Value = pct;

            if (remainingSeconds <= 0) stage = 3;
            else if (pct >= 45) stage = 2;
            else if (pct >= 18) stage = 1;
            else stage = 0;

            for (int i = 0; i < lblStages.Length; i++)
            {
                lblStages[i].BackColor = i == stage ? cAccent : i < stage ? cAccentLight : cBg;
                lblStages[i].ForeColor = i == stage ? Color.White : i < stage ? cAccent : cMuted;
            }

            string orderNo = currentOrder?.OrderNo ?? "#OM-1001";
            if (stage == 3)
            {
                lblTrackTitle.Text = $"Sifariş {orderNo} çatdırıldı 🎉";
                lblCountdown.Visible = true;
                lblCountdown.Text = "✅ Çatdırıldı";
                lblCountdown.ForeColor = cGreen;
                lblEta.Text = "Sifarişiniz təhvil verildi. Nuş olsun!";
                lblRatingWaiting.Visible = false;
                pnlRating.Visible = true;
            }
            else
            {
                string stageStatus = stage switch
                {
                    0 => "Sifarişiniz təsdiqləndi, mağazaya ötürülür...",
                    1 => "Məhsullarınız diqqətlə yığılır...",
                    _ => $"Kuryer {currentCourier.Name} sizə tərəf yoldadır..."
                };
                lblTrackTitle.Text = $"Sifariş {orderNo} icra olunur";
                lblCountdown.Visible = false;
                lblEta.Text = stageStatus;
                lblRatingWaiting.Visible = true;
                pnlRating.Visible = false;
            }
        }

        private void UpdateCourierUI()
        {
            if (currentCourier == null) return;
            lblCourierInfo.Text =
                $"Ad: {currentCourier.Name}{NL}" +
                $"Telefon: {currentCourier.Phone}{NL}" +
                $"Nəqliyyat: {currentCourier.Vehicle}{NL}" +
                $"Reytinq: ⭐ {currentCourier.Rating.ToString("0.0", CultureInfo.InvariantCulture)} / 5.0";
        }

        private void UpdateStarsUI()
        {
            for (int i = 0; i < btnStars.Length; i++)
            {
                bool filled = i < selectedRating;
                btnStars[i].Text = filled ? "★" : "☆";
                btnStars[i].ForeColor = filled ? cGold : cMuted;
                btnStars[i].BackColor = filled ? (isDarkMode ? ColorTranslator.FromHtml("#3B3214") : ColorTranslator.FromHtml("#FFF8E1")) : cBg;
            }
            lblRatingDesc.Text = RatingLabels[selectedRating];
            lblRatingDesc.ForeColor = selectedRating == 0 ? cMuted : selectedRating <= 2 ? cSale : cGreen;
        }

        private void ResetRatingUI()
        {
            selectedRating = 0;
            ratingSubmitted = false;
            txtReview.Clear();
            txtReview.Enabled = true;
            btnSubmitRating.Enabled = true;
            btnSubmitRating.Text = "Qiymətləndirməni göndər";
            foreach (var b in btnStars) b.Enabled = true;
            UpdateStarsUI();
        }

        private void OnlyDigits_KeyPress(object sender, KeyPressEventArgs e)
        {
            e.Handled = !char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar);
        }

        private void CardDate_TextChanged(object sender, EventArgs e)
        {
            var tb = (TextBox)sender;
            string digits = Regex.Replace(tb.Text, @"\D", "");
            if (digits.Length > 4) digits = digits.Substring(0, 4);
            string formatted = digits.Length <= 2 ? digits : digits.Substring(0, 2) + "/" + digits.Substring(2);
            if (tb.Text != formatted)
            {
                tb.Text = formatted;
                tb.SelectionStart = tb.Text.Length;
            }
        }

        private void btnRegister_Click(object sender, EventArgs e)
        {
            if (HasError(ValidateRegistration())) return;
            string prefix = cmbPhonePrefix.SelectedItem?.ToString() ?? "050";
            string digits = txtPhone.Text.Trim();
            string addr = txtAddress.Text.Trim();
            orderHistory.Clear();
            user = new UserProfile
            {
                Name = CapitalizeWords(txtName.Text.Trim()),
                Surname = CapitalizeWords(txtSurname.Text.Trim()),
                PhonePrefix = prefix,
                PhoneNumber = digits,
                Phone = FormatPhone(prefix, digits),
                Address = addr,
                CardNo = txtCardNo.Text,
                CardDate = txtCardDate.Text,
                Cvv = txtCvv.Text,
                Cashback = 0m,
                Favorites = new List<string>(),
                SavedAddresses = new List<SavedAddress>
                {
                    new SavedAddress { Label = "Ev", Address = addr }
                }
            };
            SaveData();
            RenderSavedAccounts();
            UpdateProfileUI();
            RefreshCart();
            RenderProducts();
            ShowScreen(pnlShop);
        }

        private void btnLogout_Click(object sender, EventArgs e)
        {
            var res = MessageBox.Show(
                "Hesabdan çıxmaq istədiyinizə əminsiniz?",
                "Çıxış",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;

            SaveData();

            tmrDelivery.Stop();
            cart.Clear();
            orderHistory.Clear();
            tip = 0m;
            useCashback = false;
            activePromo = "";
            category = "Hamısı";

            user = null;
            picProfile.Image = null;
            SaveData();
            RenderSavedAccounts();

            txtName.Clear();
            txtSurname.Clear();
            cmbPhonePrefix.SelectedIndex = 0;
            txtPhone.Clear();
            txtAddress.Clear();
            txtCardNo.Clear();
            txtCardDate.Clear();
            txtCvv.Clear();
            chkTerms.Checked = false;
            txtSearch.Clear();

            UpdateCategoryButtons();
            UpdateTipButtons();
            RefreshCart();
            RenderProducts();
            ShowScreen(pnlAuth);
        }

        private void txtSearch_TextChanged(object sender, EventArgs e)
        {
            RenderProducts();
        }

        private void cmbSort_SelectedIndexChanged(object sender, EventArgs e)
        {
            sortOption = cmbSort.SelectedItem?.ToString() ?? "Sıralama: Standart";
            RenderProducts();
        }

        private void btnCat_Click(object sender, EventArgs e)
        {
            category = ((Button)sender).Text;
            UpdateCategoryButtons();
            RenderProducts();
        }

        private void btnTip_Click(object sender, EventArgs e)
        {
            tip = (decimal)((Button)sender).Tag;
            UpdateTipButtons();
            RefreshCart();
        }

        private void btnClearCart_Click(object sender, EventArgs e)
        {
            if (cart.Count == 0) return;
            cart.Clear();
            tip = 0m;
            useCashback = false;
            activePromo = "";
            UpdateTipButtons();
            RefreshCart();
        }

        private void chkCashback_CheckedChanged(object sender, EventArgs e)
        {
            if (syncingCashback) return;
            useCashback = ((CheckBox)sender).Checked;
            RefreshCart();
            if (pnlCheckout.Visible) RefreshCheckoutSummary();
        }

        private void btnApplyPromo_Click(object sender, EventArgs e)
        {
            string code = txtPromo.Text.Trim().ToUpperInvariant();
            if (code == "")
            {
                activePromo = "";
                lblPromoStatus.Text = "Promo kod silindi.";
                lblPromoStatus.ForeColor = cMuted;
            }
            else if (code == "BAKU10")
            {
                activePromo = "BAKU10";
                lblPromoStatus.Text = "✅ BAKU10 tətbiq edildi — 10% endirim!";
                lblPromoStatus.ForeColor = cGreen;
            }
            else if (code == "PULSUZ")
            {
                activePromo = "PULSUZ";
                lblPromoStatus.Text = "✅ PULSUZ tətbiq edildi — çatdırılma pulsuzdur!";
                lblPromoStatus.ForeColor = cGreen;
            }
            else
            {
                activePromo = "";
                lblPromoStatus.Text = "❌ Yanlış promo kod (Nümunə: BAKU10 və ya PULSUZ)";
                lblPromoStatus.ForeColor = cSale;
            }
            RefreshCart();
            RefreshCheckoutSummary();
        }

        private void PopulateCheckoutAddresses()
        {
            EnsureUserCollections(user);
            cmbSavedAddresses.Items.Clear();
            foreach (var a in user.SavedAddresses)
                cmbSavedAddresses.Items.Add($"{a.Label}: {a.Address}");
            if (cmbSavedAddresses.Items.Count > 0)
            {
                int idx = user.SavedAddresses.FindIndex(a => a.Address == user.Address);
                cmbSavedAddresses.SelectedIndex = idx >= 0 ? idx : 0;
            }
        }

        private void cmbSavedAddresses_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (user?.SavedAddresses == null) return;
            int idx = cmbSavedAddresses.SelectedIndex;
            if (idx >= 0 && idx < user.SavedAddresses.Count)
                txtOrderAddress.Text = user.SavedAddresses[idx].Address;
        }

        private void btnCheckout_Click(object sender, EventArgs e)
        {
            if (HasError(cart.Count == 0 ? "Səbət boşdur. Əvvəlcə məhsul əlavə edin." : "")) return;
            PopulateCheckoutAddresses();
            txtOrderAddress.Text = user.Address;
            cmbOrderPhonePrefix.SelectedItem = user.PhonePrefix;
            if (cmbOrderPhonePrefix.SelectedIndex < 0) cmbOrderPhonePrefix.SelectedIndex = 0;
            txtOrderPhone.Text = user.PhoneNumber;
            rbSavedCard.Text = "Saxlanılmış kart: **** " + user.CardNo.Substring(12);
            rbCard.Checked = true;
            rbSavedCard.Checked = true;
            txtPromo.Text = activePromo;
            lblPromoStatus.Text = activePromo == "" ? "Mövcud kodlar: BAKU10 (10% endirim), PULSUZ (pulsuz çatdırılma)" : lblPromoStatus.Text;
            lblPromoStatus.ForeColor = activePromo == "" ? cMuted : cGreen;
            RefreshCheckoutSummary();
            ShowScreen(pnlCheckout);
        }

        private void rbPayment_CheckedChanged(object sender, EventArgs e)
        {
            pnlCardChoice.Visible = rbCard.Checked;
            pnlNewCard.Visible = rbCard.Checked && rbNewCard.Checked;
            pnlCash.Visible = rbCash.Checked;
        }

        private void btnBack_Click(object sender, EventArgs e)
        {
            RefreshCart();
            ShowScreen(pnlShop);
        }

        private static string GenerateFiscalId()
        {
            const string chars = "0123456789ABCDEF";
            char[] buf = new char[12];
            for (int i = 0; i < buf.Length; i++)
                buf[i] = chars[Rnd.Next(chars.Length)];
            return new string(buf);
        }

        private static decimal ComputeVat(decimal total)
        {
            return total > 0m ? Math.Round(total * 18m / 118m, 2) : 0m;
        }

        private static void EnsureOrderFiscalData(OrderRecord o)
        {
            if (o == null) return;
            if (string.IsNullOrWhiteSpace(o.FiscalId))
                o.FiscalId = GenerateFiscalId();
            if (o.VatAmount <= 0m && o.Total > 0m)
                o.VatAmount = ComputeVat(o.Total);
        }

        private static string GetOrderQrUrl(OrderRecord o)
        {
            EnsureOrderFiscalData(o);
            string sumStr = o.Total.ToString("0.00", CultureInfo.InvariantCulture);
            return $"https://onlinemarket.az/e-kassa?fiscal={o.FiscalId}&sum={sumStr}";
        }

        private void btnConfirm_Click(object sender, EventArgs e)
        {
            if (HasError(ValidateOrder())) return;

            if (cart.Any(c => c.Item.IsAgeRestricted) && !VerifyAge18Plus())
                return;

            decimal usedCb = CashbackUsed();
            decimal orderTotal = Total();
            decimal vatAmount = ComputeVat(orderTotal);
            decimal cashbackEarned = Math.Round(orderTotal * 0.03m, 2);
            string payMethod = PaymentMethod();
            string phoneFormatted = FormatPhone(cmbOrderPhonePrefix.SelectedItem?.ToString(), txtOrderPhone.Text);
            var gifts = ActiveGifts();

            user.Cashback = Math.Max(0m, user.Cashback - usedCb) + cashbackEarned;

            currentCourier = couriers[Rnd.Next(couriers.Count)];
            string orderNo = $"#OM-{1001 + orderHistory.Count}";
            string fiscalId = GenerateFiscalId();

            currentOrder = new OrderRecord
            {
                OrderNo = orderNo,
                FiscalId = fiscalId,
                VatAmount = vatAmount,
                CreatedAt = DateTime.Now,
                Total = orderTotal,
                CashbackUsed = usedCb,
                CashbackEarned = cashbackEarned,
                PaymentMethod = payMethod,
                Address = txtOrderAddress.Text.Trim(),
                Phone = phoneFormatted,
                CourierName = currentCourier.Name,
                ItemsSummary = cart.Select(c => $"{c.Item.Name} x{c.Qty}").ToList(),
                Gifts = new List<string>(gifts)
            };
            orderHistory.Insert(0, currentOrder);
            SaveData();

            var details = new List<string>
            {
                $"Sifariş №: {currentOrder.OrderNo}  •  Fiscal ID: {currentOrder.FiscalId}",
                $"Ünvan: {currentOrder.Address}",
                $"Əlaqə: {currentOrder.Phone}",
                $"Ödəniş: {currentOrder.PaymentMethod}",
                $"Ödənilən: {Money(currentOrder.Total)} (ƏDV 18%: {Money(currentOrder.VatAmount)})"
            };
            if (cashbackEarned > 0m)
                details.Add($"Qazanılan cashback: +{Money(cashbackEarned)}");
            if (gifts.Count > 0)
                details.Add($"🎁 Hədiyyələr: {string.Join(", ", gifts)}");

            lblTrackDetails.Text = string.Join(NL, details);

            cart.Clear();
            tip = 0m;
            useCashback = false;
            activePromo = "";
            UpdateTipButtons();
            UpdateProfileUI();
            RefreshCart();

            totalDeliverySeconds = 60;
            remainingSeconds = totalDeliverySeconds;
            estimatedArrival = DateTime.Now.AddSeconds(totalDeliverySeconds);

            UpdateCourierUI();
            ResetRatingUI();
            UpdateTracking();

            tmrDelivery.Stop();
            tmrDelivery.Start();
            ShowScreen(pnlTracking);
        }

        private void tmrDelivery_Tick(object sender, EventArgs e)
        {
            if (remainingSeconds > 0)
                remainingSeconds--;

            if (remainingSeconds <= 0)
            {
                remainingSeconds = 0;
                tmrDelivery.Stop();
            }

            UpdateTracking();
        }

        private void btnStar_Click(object sender, EventArgs e)
        {
            if (ratingSubmitted) return;
            selectedRating = (int)((Button)sender).Tag;
            UpdateStarsUI();
        }

        private void btnSubmitRating_Click(object sender, EventArgs e)
        {
            if (ratingSubmitted) return;
            if (HasError(selectedRating == 0 ? "Zəhmət olmasa 1 ilə 5 arasında ulduz seçin." : "")) return;

            ratingSubmitted = true;
            if (currentOrder != null)
            {
                currentOrder.Rating = selectedRating;
                currentOrder.Review = txtReview.Text.Trim();
            }

            user.Cashback += 0.50m;
            SaveData();
            UpdateProfileUI();

            txtReview.Enabled = false;
            btnSubmitRating.Enabled = false;
            btnSubmitRating.Text = "✅ Qiymətləndirildi (+0.50 AZN)";
            foreach (var b in btnStars) b.Enabled = false;

            MessageBox.Show(
                $"Rəyiniz üçün təşəkkür edirik! ({RatingLabels[selectedRating]}){NL}Balansınıza +0.50 AZN bonus cashback əlavə olundu.",
                "Təşəkkür edirik",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void btnCallCourier_Click(object sender, EventArgs e)
        {
            if (currentCourier == null) return;
            try { Clipboard.SetText(currentCourier.Phone); } catch { }
            MessageBox.Show(
                $"Kuryer: {currentCourier.Name}{NL}Nömrə: {currentCourier.Phone}{NL}{NL}Nömrə buferə kopyalandı.",
                "Kuryerlə əlaqə",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void btnMsgCourier_Click(object sender, EventArgs e)
        {
            if (currentCourier == null) return;

            using var dlg = new Form
            {
                Text = $"Kuryerə mesaj — {currentCourier.Name}",
                Size = new Size(420, 290),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = cCard
            };

            Lbl(dlg, "Sürətli mesaj seçin və ya özünüz yazın:", 16, 14, 370, 22, 13, true);

            string[] presets = { "Blokun qarşısındayam", "Zəngi basmayın", "Çatanda zəng edin" };
            var txtMsg = new TextBox
            {
                Location = new Point(16, 86),
                Size = new Size(370, 96),
                Multiline = true,
                Font = new Font("Segoe UI", 13f, GraphicsUnit.Pixel),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = isDarkMode ? ColorTranslator.FromHtml("#0F172A") : Color.White,
                ForeColor = cText
            };
            dlg.Controls.Add(txtMsg);

            int px = 16;
            foreach (var p in presets)
            {
                var qb = Btn(dlg, p, px, 42, 118, 32, (s, ev) => txtMsg.Text = p, false);
                qb.Font = new Font("Segoe UI", 11f, GraphicsUnit.Pixel);
                px += 126;
            }

            Btn(dlg, "Göndər", 266, 198, 120, 38, (s, ev) =>
            {
                if (string.IsNullOrWhiteSpace(txtMsg.Text))
                {
                    MessageBox.Show("Mesaj mətni boş ola bilməz.", "Xəbərdarlıq", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                MessageBox.Show($"Mesajınız {currentCourier.Name} adlı kuryerə göndərildi:{NL}\"{txtMsg.Text.Trim()}\"",
                    "Mesaj göndərildi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                dlg.Close();
            });

            Btn(dlg, "Ləğv et", 150, 198, 104, 38, (s, ev) => dlg.Close(), false);
            dlg.ShowDialog(this);
        }

        private void btnNewOrder_Click(object sender, EventArgs e)
        {
            if (stage < 3)
            {
                var res = MessageBox.Show(
                    "Cari sifariş hələ yoldadır. Mağazaya qayıtmaq istəyirsiniz?",
                    "Aktiv sifariş",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (res != DialogResult.Yes) return;
                tmrDelivery.Stop();
            }
            ShowScreen(pnlShop);
        }

        private void btnPhoto_Click(object sender, EventArgs e)
        {
            if (user == null) return;
            using var ofd = new OpenFileDialog
            {
                Title = "Profil şəkli seçin",
                Filter = "Şəkil faylları|*.jpg;*.jpeg;*.png;*.bmp;*.gif"
            };
            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                using var loaded = Image.FromFile(ofd.FileName);
                Image clone = new Bitmap(loaded);
                user.ProfileImage?.Dispose();
                user.ProfileImage = clone;

                using var ms = new MemoryStream();
                clone.Save(ms, ImageFormat.Png);
                user.ProfileImageBase64 = Convert.ToBase64String(ms.ToArray());

                SaveData();
                UpdateProfileUI();
            }
            catch
            {
                MessageBox.Show("Şəkil yüklənə bilmədi.", "Xəta", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void btnEditProfile_Click(object sender, EventArgs e)
        {
            if (user == null) return;
            EnsureUserCollections(user);

            using var dlg = new Form
            {
                Text = "Profil və Ünvan İdarəetməsi",
                Size = new Size(560, 620),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = cCard
            };

            Lbl(dlg, "⚙️ Şəxsi məlumatlar və Kart", 24, 16, 500, 28, 18, true, cAccent);

            Lbl(dlg, "Ad", 24, 52, 240, 18, 12, true);
            var tName = Txt(dlg, 24, 72, 240, 28);
            tName.Text = user.Name;
            tName.TextChanged += CapitalizeFirst_TextChanged;

            Lbl(dlg, "Soyad", 280, 52, 240, 18, 12, true);
            var tSurname = Txt(dlg, 280, 72, 240, 28);
            tSurname.Text = user.Surname;
            tSurname.TextChanged += CapitalizeFirst_TextChanged;

            Lbl(dlg, "Telefon", 24, 110, 240, 18, 12, true);
            var cPref = Cmb(dlg, 24, 130, 76, 28, PhonePrefixes);
            cPref.SelectedItem = user.PhonePrefix;
            if (cPref.SelectedIndex < 0) cPref.SelectedIndex = 0;
            var tPhone = Txt(dlg, 106, 130, 158, 28, 7);
            tPhone.Text = user.PhoneNumber;
            tPhone.KeyPress += OnlyDigits_KeyPress;

            Lbl(dlg, "Kart nömrəsi", 280, 110, 240, 18, 12, true);
            var tCard = Txt(dlg, 280, 130, 240, 28, 16);
            tCard.Text = user.CardNo;
            tCard.KeyPress += OnlyDigits_KeyPress;

            Lbl(dlg, "Bitmə tarixi (MM/YY)", 280, 166, 116, 18, 12, true);
            var tDate = Txt(dlg, 280, 186, 116, 28, 5);
            tDate.Text = user.CardDate;
            tDate.TextChanged += CardDate_TextChanged;

            Lbl(dlg, "CVV", 404, 166, 116, 18, 12, true);
            var tCvv = Txt(dlg, 404, 186, 116, 28, 3);
            tCvv.Text = user.Cvv;
            tCvv.PasswordChar = '•';
            tCvv.KeyPress += OnlyDigits_KeyPress;

            Pnl(dlg, 24, 226, 496, 1, cBorder);
            Lbl(dlg, "📍 Saxlanılmış ünvanlar (Ev, İş və s.)", 24, 236, 496, 24, 15, true, cAccent);

            var lstAddrs = new ListBox
            {
                Location = new Point(24, 266),
                Size = new Size(496, 130),
                Font = new Font("Segoe UI", 12.5f, GraphicsUnit.Pixel),
                BackColor = cBg,
                ForeColor = cText,
                BorderStyle = BorderStyle.FixedSingle
            };
            dlg.Controls.Add(lstAddrs);

            void RefreshAddressList()
            {
                lstAddrs.Items.Clear();
                foreach (var a in user.SavedAddresses)
                {
                    string mark = a.Address == user.Address ? " ★ (Əsas)" : "";
                    lstAddrs.Items.Add($"[{a.Label}] {a.Address}{mark}");
                }
            }
            RefreshAddressList();

            var cmbAddrLabel = Cmb(dlg, 24, 406, 94, 28, new[] { "Ev", "İş", "Digər" });
            var txtNewAddr = Txt(dlg, 124, 406, 294, 28, 160, "Yeni ünvan daxil edin...");
            Btn(dlg, "+ Əlavə", 424, 404, 96, 32, (s, ev) =>
            {
                string val = txtNewAddr.Text.Trim();
                if (val == "") return;
                string lbl = cmbAddrLabel.SelectedItem?.ToString() ?? "Ev";
                user.SavedAddresses.Add(new SavedAddress { Label = lbl, Address = val });
                if (string.IsNullOrWhiteSpace(user.Address)) user.Address = val;
                txtNewAddr.Clear();
                RefreshAddressList();
            }, false);

            Btn(dlg, "★ Əsas ünvan et", 24, 444, 160, 32, (s, ev) =>
            {
                int idx = lstAddrs.SelectedIndex;
                if (idx < 0 || idx >= user.SavedAddresses.Count) return;
                user.Address = user.SavedAddresses[idx].Address;
                RefreshAddressList();
            }, false);

            Btn(dlg, "🗑️ Seçilmişi sil", 192, 444, 150, 32, (s, ev) =>
            {
                int idx = lstAddrs.SelectedIndex;
                if (idx < 0 || idx >= user.SavedAddresses.Count) return;
                if (user.SavedAddresses.Count == 1)
                {
                    MessageBox.Show("Ən azı 1 ünvan qalmalıdır.", "Xəbərdarlıq", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                bool wasPrimary = user.SavedAddresses[idx].Address == user.Address;
                user.SavedAddresses.RemoveAt(idx);
                if (wasPrimary) user.Address = user.SavedAddresses[0].Address;
                RefreshAddressList();
            }, false);

            Pnl(dlg, 24, 492, 496, 1, cBorder);

            Btn(dlg, "Ləğv et", 268, 510, 116, 42, (s, ev) => dlg.Close(), false);
            Btn(dlg, "Yadda saxla", 394, 510, 126, 42, (s, ev) =>
            {
                if (tName.Text.Trim() == "" || tSurname.Text.Trim() == "")
                {
                    MessageBox.Show("Ad və soyad boş ola bilməz.", "Xəbərdarlıq", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!PhoneDigitsOk(tPhone.Text))
                {
                    MessageBox.Show("Telefon nömrəsi 7 rəqəmdən ibarət olmalıdır.", "Xəbərdarlıq", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string cardErr = ValidateCard(tCard.Text, tDate.Text, tCvv.Text);
                if (cardErr != "")
                {
                    MessageBox.Show(cardErr, "Xəbərdarlıq", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                user.Name = CapitalizeWords(tName.Text.Trim());
                user.Surname = CapitalizeWords(tSurname.Text.Trim());
                user.PhonePrefix = cPref.SelectedItem?.ToString() ?? "050";
                user.PhoneNumber = tPhone.Text.Trim();
                user.Phone = FormatPhone(user.PhonePrefix, user.PhoneNumber);
                user.CardNo = tCard.Text;
                user.CardDate = tDate.Text;
                user.Cvv = tCvv.Text;

                SaveData();
                RenderSavedAccounts();
                UpdateProfileUI();
                dlg.Close();
            });

            ApplyThemeRecursive(dlg);
            dlg.ShowDialog(this);
        }

        private void RepeatOrder(OrderRecord order)
        {
            if (order?.ItemsSummary == null || order.ItemsSummary.Count == 0) return;

            var parsed = new List<(Product Prod, int Qty)>();
            foreach (var entry in order.ItemsSummary)
            {
                int sep = entry.LastIndexOf(" x", StringComparison.Ordinal);
                if (sep <= 0) continue;
                string prodName = entry.Substring(0, sep);
                if (!int.TryParse(entry.Substring(sep + 2), out int qty) || qty <= 0) qty = 1;
                var prod = products.FirstOrDefault(p => p.Name == prodName);
                if (prod != null) parsed.Add((prod, qty));
            }

            if (parsed.Count == 0)
            {
                MessageBox.Show("Bu sifarişdəki məhsullar hazırda mövcud deyil.", "Məlumat", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (parsed.Any(x => x.Prod.IsAgeRestricted) && !VerifyAge18Plus())
                return;

            cart.Clear();
            foreach (var (prod, qty) in parsed)
                cart.Add(new CartItem { Item = prod, Qty = qty });

            tip = 0m;
            useCashback = false;
            activePromo = "";
            UpdateTipButtons();
            RefreshCart();
            ShowScreen(pnlShop);
        }

        private void btnDownloadReceipt_Click(object sender, EventArgs e)
        {
            if (currentOrder != null)
                ExportReceipt(currentOrder);
        }

        private static List<string> BuildReceiptLines(OrderRecord o, string customerName, string qrUrl)
        {
            var lines = new List<string>
            {
                "==========================================",
                "    ONLINE MARKET - E-KASSA ELEKTRON QƏBZ ",
                "==========================================",
                $"Fiscal ID:      {o.FiscalId}",
                $"Sifariş №:      {o.OrderNo}",
                $"Tarix:          {o.CreatedAt:dd.MM.yyyy HH:mm}",
                $"Müştəri:        {customerName}",
                $"Əlaqə:          {o.Phone}",
                $"Ünvan:          {o.Address}",
                $"Kuryer:         {o.CourierName}",
                $"Ödəniş üsulu:   {o.PaymentMethod}",
                "------------------------------------------",
                "MƏHSULLAR:"
            };

            foreach (var item in o.ItemsSummary)
                lines.Add("  • " + item);

            if (o.Gifts != null && o.Gifts.Count > 0)
            {
                lines.Add("------------------------------------------");
                lines.Add("HƏDİYYƏLƏR:");
                foreach (var g in o.Gifts)
                    lines.Add("  * " + g);
            }

            lines.Add("------------------------------------------");
            lines.Add($"ƏDV (18% daxil):          {Money(o.VatAmount)}");
            if (o.CashbackUsed > 0m)
                lines.Add($"İstifadə olunan cashback: -{Money(o.CashbackUsed)}");
            lines.Add($"Qazanılan cashback:       +{Money(o.CashbackEarned)}");
            lines.Add($"YEKUN ÖDƏNİLƏN MƏBLƏĞ:    {Money(o.Total)}");
            lines.Add("------------------------------------------");
            lines.Add("E-Kassa QR Linki:");
            lines.Add(qrUrl);
            lines.Add("==========================================");
            lines.Add("        Təşəkkür edirik! Nuş olsun!       ");
            return lines;
        }

        private void ExportReceipt(OrderRecord o)
        {
            if (o == null) return;
            string qrUrl = GetOrderQrUrl(o);
            string customerName = $"{user?.Name} {user?.Surname}".Trim();
            var lines = BuildReceiptLines(o, customerName, qrUrl);
            bool[,] qrMatrix = QrCodeGenerator.Encode(qrUrl);

            using var dlg = new Form
            {
                Text = $"Elektron Qəbz — {o.OrderNo}",
                Size = new Size(490, 690),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = cCard
            };

            Lbl(dlg, "🧾 E-Kassa Elektron Qəbz", 20, 14, 434, 28, 18, true, cAccent, ContentAlignment.MiddleCenter);
            Lbl(dlg, $"Fiscal ID: {o.FiscalId}  •  ƏDV (18%): {Money(o.VatAmount)}", 20, 44, 434, 22, 12.5f, true, cGreen, ContentAlignment.MiddleCenter);

            var txtReceiptBox = new TextBox
            {
                Location = new Point(20, 74),
                Size = new Size(434, 316),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 11.5f, GraphicsUnit.Pixel),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = cBg,
                ForeColor = cText,
                Text = string.Join(NL, lines)
            };
            dlg.Controls.Add(txtReceiptBox);

            var pnlQr = Pnl(dlg, 20, 400, 434, 178, cBg);
            using Bitmap qrBmp = QrCodeGenerator.RenderBitmap(qrMatrix, 6, 4);
            Bitmap qrDisplayBmp = (Bitmap)qrBmp.Clone();
            var picQr = new PictureBox
            {
                Location = new Point(14, 12),
                Size = new Size(154, 154),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Cursor = Cursors.Hand
            };
            picQr.Paint += (s, ev) =>
            {
                ev.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                ev.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                ev.Graphics.Clear(Color.White);
                ev.Graphics.DrawImage(qrDisplayBmp, new Rectangle(0, 0, picQr.ClientSize.Width, picQr.ClientSize.Height));
            };
            void CopyQrUrl(object s, EventArgs ev)
            {
                try { Clipboard.SetText(qrUrl); } catch { }
                MessageBox.Show("E-Kassa linki buferə kopyalandı:\n" + qrUrl, "Kopyalandı", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            picQr.Click += CopyQrUrl;
            pnlQr.Controls.Add(picQr);

            Lbl(pnlQr, "📱 E-Kassa QR Kodu", 180, 16, 240, 22, 13.5f, true, cAccent);
            Lbl(pnlQr, "Telefon kamerası ilə QR kodu oxudun:", 180, 40, 240, 20, 11.5f, false, cMuted);
            var lblUrl = Lbl(pnlQr, qrUrl, 180, 64, 240, 64, 11f, false, cText, ContentAlignment.TopLeft);
            lblUrl.Cursor = Cursors.Hand;
            lblUrl.Click += CopyQrUrl;
            Lbl(pnlQr, $"Məbləğ: {Money(o.Total)} • ƏDV: {Money(o.VatAmount)}", 180, 136, 240, 22, 11.5f, true, cGreen);

            Btn(dlg, "💾 Yadda saxla (.pdf / .txt)", 20, 592, 276, 44, (s, ev) =>
            {
                using var sfd = new SaveFileDialog
                {
                    Title = "Elektron qəbzi yadda saxla",
                    Filter = "PDF sənədi (QR kodlu) (*.pdf)|*.pdf|Mətn qəbzi (*.txt)|*.txt",
                    FileName = $"Qebz_{o.OrderNo.Replace("#", "")}_{o.FiscalId}"
                };
                if (sfd.ShowDialog(dlg) != DialogResult.OK) return;

                try
                {
                    if (sfd.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                        WriteSimplePdf(sfd.FileName, lines, qrMatrix);
                    else
                        File.WriteAllLines(sfd.FileName, lines, Encoding.UTF8);

                    MessageBox.Show("Elektron qəbz uğurla yadda saxlanıldı!", "Qəbz hazırlandı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch
                {
                    MessageBox.Show("Qəbz faylı yaradılarkən xəta baş verdi.", "Xəta", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            });

            Btn(dlg, "Bağla", 308, 592, 146, 44, (s, ev) => dlg.Close(), false);

            dlg.FormClosed += (s, ev) => qrDisplayBmp.Dispose();
            dlg.ShowDialog(this);
        }

        private static string ToPdfSafeAscii(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            foreach (char ch in text)
            {
                switch (ch)
                {
                    case 'ə': sb.Append('e'); break;
                    case 'Ə': sb.Append('E'); break;
                    case 'ş': sb.Append('s'); break;
                    case 'Ş': sb.Append('S'); break;
                    case 'ç': sb.Append('c'); break;
                    case 'Ç': sb.Append('C'); break;
                    case 'ğ': sb.Append('g'); break;
                    case 'Ğ': sb.Append('G'); break;
                    case 'ı': sb.Append('i'); break;
                    case 'İ': sb.Append('I'); break;
                    case 'ö': sb.Append('o'); break;
                    case 'Ö': sb.Append('O'); break;
                    case 'ü': sb.Append('u'); break;
                    case 'Ü': sb.Append('U'); break;
                    case '№': sb.Append("No"); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '(': sb.Append("\\("); break;
                    case ')': sb.Append("\\)"); break;
                    default:
                        if (ch >= 32 && ch <= 126) sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }

        private static void WriteSimplePdf(string path, List<string> lines, bool[,] qrMatrix = null)
        {
            var contentBuilder = new StringBuilder();
            contentBuilder.AppendLine("BT");
            contentBuilder.AppendLine("/F1 11 Tf");
            int y = 785;
            foreach (var line in lines)
            {
                if (y < 210) break;
                string safe = ToPdfSafeAscii(line);
                contentBuilder.AppendLine($"1 0 0 1 48 {y} Tm ({safe}) Tj");
                y -= 15;
            }
            contentBuilder.AppendLine("ET");

            if (qrMatrix != null)
            {
                int n = qrMatrix.GetLength(0);
                double modSize = 3.2;
                double qrSize = n * modSize;
                double startX = 48;
                double startY = Math.Max(48, y - qrSize - 10);

                contentBuilder.AppendLine("0 0 0 rg");
                for (int r = 0; r < n; r++)
                {
                    for (int c = 0; c < n; c++)
                    {
                        if (!qrMatrix[r, c]) continue;
                        double rx = startX + c * modSize;
                        double ry = startY + (n - 1 - r) * modSize;
                        contentBuilder.AppendLine(string.Format(
                            CultureInfo.InvariantCulture,
                            "{0:0.##} {1:0.##} {2:0.##} {2:0.##} re f",
                            rx, ry, modSize));
                    }
                }
            }

            byte[] streamBytes = Encoding.ASCII.GetBytes(contentBuilder.ToString());

            var objects = new List<byte[]>
            {
                Encoding.ASCII.GetBytes("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n"),
                Encoding.ASCII.GetBytes("2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n"),
                Encoding.ASCII.GetBytes("3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>\nendobj\n"),
                ConcatBytes(
                    Encoding.ASCII.GetBytes($"4 0 obj\n<< /Length {streamBytes.Length} >>\nstream\n"),
                    streamBytes,
                    Encoding.ASCII.GetBytes("\nendstream\nendobj\n")),
                Encoding.ASCII.GetBytes("5 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>\nendobj\n")
            };

            using var ms = new MemoryStream();
            byte[] header = Encoding.ASCII.GetBytes("%PDF-1.4\n");
            ms.Write(header, 0, header.Length);

            var offsets = new List<long> { 0 };
            foreach (var obj in objects)
            {
                offsets.Add(ms.Position);
                ms.Write(obj, 0, obj.Length);
            }

            long xrefPos = ms.Position;
            byte[] xrefHead = Encoding.ASCII.GetBytes($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
            ms.Write(xrefHead, 0, xrefHead.Length);
            for (int i = 1; i < offsets.Count; i++)
            {
                byte[] entry = Encoding.ASCII.GetBytes($"{offsets[i]:D10} 00000 n \n");
                ms.Write(entry, 0, entry.Length);
            }

            byte[] trailer = Encoding.ASCII.GetBytes($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF");
            ms.Write(trailer, 0, trailer.Length);
            File.WriteAllBytes(path, ms.ToArray());
        }

        private static byte[] ConcatBytes(params byte[][] parts)
        {
            int total = parts.Sum(p => p.Length);
            byte[] res = new byte[total];
            int offset = 0;
            foreach (var p in parts)
            {
                Buffer.BlockCopy(p, 0, res, offset, p.Length);
                offset += p.Length;
            }
            return res;
        }

        private void btnHistory_Click(object sender, EventArgs e)
        {
            if (orderHistory.Count == 0)
            {
                MessageBox.Show("Hələ heç bir sifarişiniz yoxdur.", "Sifariş tarixçəsi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dlg = new Form
            {
                Text = "Sifariş tarixçəsi",
                Size = new Size(572, 500),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = cBg
            };

            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(12),
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = cBg
            };
            dlg.Controls.Add(flow);

            foreach (var o in orderHistory)
            {
                EnsureOrderFiscalData(o);
                var card = Pnl(null, 0, 0, 516, 184, cCard);
                card.Margin = new Padding(0, 0, 0, 10);

                Lbl(card, $"{o.OrderNo}  •  {o.CreatedAt:dd.MM.yyyy HH:mm}  •  Fiscal: {o.FiscalId}", 12, 10, 380, 22, 13, true, cAccent);
                Lbl(card, Money(o.Total), 396, 10, 108, 22, 15, true, cText, ContentAlignment.MiddleRight);
                Lbl(card, "Məhsullar: " + string.Join(", ", o.ItemsSummary), 12, 36, 492, 34, 12, false, cText);
                Lbl(card, $"Ödəniş: {o.PaymentMethod}  •  ƏDV (18%): {Money(o.VatAmount)}", 12, 74, 492, 20, 11.5f, false, cMuted);

                string extra = o.Gifts.Count > 0 ? "🎁 " + string.Join(", ", o.Gifts) : $"Ünvan: {o.Address}";
                Lbl(card, extra, 12, 96, 492, 20, 11.5f, o.Gifts.Count > 0, o.Gifts.Count > 0 ? cGreen : cMuted);

                string ratingInfo = o.Rating > 0
                    ? $"⭐ {o.Rating}/5" + (string.IsNullOrWhiteSpace(o.Review) ? "" : $" — \"{o.Review}\"")
                    : "Qiymətləndirilməyib";
                Lbl(card, ratingInfo, 12, 118, 492, 20, 11.5f, o.Rating > 0, o.Rating > 0 ? cGold : cMuted);

                var btnReceipt = Btn(card, "🧾 Qəbz (QR)", 12, 144, 132, 30, (s, ev) => ExportReceipt(o), false);
                btnReceipt.Font = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);

                var btnRepeat = Btn(card, "🔄 Təkrar sifariş", 354, 144, 150, 30, (s, ev) =>
                {
                    dlg.Close();
                    RepeatOrder(o);
                });
                btnRepeat.Font = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);

                flow.Controls.Add(card);
            }

            dlg.ShowDialog(this);
        }
    }

    internal static class QrCodeGenerator
    {
        private static readonly int[] DataCapL = { 0, 17, 32, 53, 78, 106, 134 };
        private static readonly int[] DataCodewordsL = { 0, 19, 34, 55, 80, 108, 136 };
        private static readonly int[] EcCodewordsL = { 0, 7, 10, 15, 20, 26, 36 };

        public static bool[,] Encode(string text)
        {
            byte[] raw = Encoding.UTF8.GetBytes(text ?? "");
            int ver = 1;
            while (ver <= 5 && raw.Length > DataCapL[ver]) ver++;
            if (ver > 5)
            {
                Array.Resize(ref raw, DataCapL[5]);
                ver = 5;
            }

            int size = 17 + ver * 4;
            int dataLen = DataCodewordsL[ver];
            int ecLen = EcCodewordsL[ver];

            var bits = new List<bool>(dataLen * 8);
            AppendBits(bits, 0b0100, 4);
            AppendBits(bits, raw.Length, 8);
            foreach (byte b in raw) AppendBits(bits, b, 8);

            int maxBits = dataLen * 8;
            int term = Math.Min(4, maxBits - bits.Count);
            AppendBits(bits, 0, term);
            while (bits.Count % 8 != 0) bits.Add(false);

            byte[] dataBytes = new byte[dataLen];
            for (int i = 0; i < bits.Count / 8; i++)
            {
                int v = 0;
                for (int b = 0; b < 8; b++)
                    if (bits[i * 8 + b]) v |= 1 << (7 - b);
                dataBytes[i] = (byte)v;
            }
            for (int i = bits.Count / 8; i < dataLen; i++)
                dataBytes[i] = (i - bits.Count / 8) % 2 == 0 ? (byte)0xEC : (byte)0x11;

            byte[] ecBytes = ComputeReedSolomon(dataBytes, ecLen);
            byte[] allCodewords = new byte[dataLen + ecLen];
            Buffer.BlockCopy(dataBytes, 0, allCodewords, 0, dataLen);
            Buffer.BlockCopy(ecBytes, 0, allCodewords, dataLen, ecLen);

            bool[,] modules = new bool[size, size];
            bool[,] isFunc = new bool[size, size];

            PlaceFinder(modules, isFunc, 0, 0);
            PlaceFinder(modules, isFunc, 0, size - 7);
            PlaceFinder(modules, isFunc, size - 7, 0);

            if (ver >= 2)
                PlaceAlignment(modules, isFunc, size - 7, size - 7);

            for (int i = 8; i < size - 8; i++)
            {
                bool dark = i % 2 == 0;
                modules[6, i] = dark; isFunc[6, i] = true;
                modules[i, 6] = dark; isFunc[i, 6] = true;
            }

            modules[size - 8, 8] = true;
            isFunc[size - 8, 8] = true;

            for (int i = 0; i < 9; i++)
            {
                if (i != 6) { isFunc[8, i] = true; isFunc[i, 8] = true; }
            }
            for (int i = 0; i < 8; i++)
                isFunc[8, size - 1 - i] = true;
            for (int i = 0; i < 7; i++)
                isFunc[size - 1 - i, 8] = true;

            int bitIdx = 0;
            int totalBits = allCodewords.Length * 8;
            bool upward = true;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right--;
                for (int step = 0; step < size; step++)
                {
                    int r = upward ? (size - 1 - step) : step;
                    for (int dx = 0; dx < 2; dx++)
                    {
                        int c = right - dx;
                        if (!isFunc[r, c] && bitIdx < totalBits)
                        {
                            int cw = allCodewords[bitIdx >> 3];
                            modules[r, c] = ((cw >> (7 - (bitIdx & 7))) & 1) != 0;
                            bitIdx++;
                        }
                    }
                }
                upward = !upward;
            }

            int bestMask = 0;
            int bestPenalty = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                bool[,] candidate = (bool[,])modules.Clone();
                ApplyMask(candidate, isFunc, mask);
                WriteFormatBits(candidate, mask);
                int penalty = CalculatePenalty(candidate);
                if (penalty < bestPenalty)
                {
                    bestPenalty = penalty;
                    bestMask = mask;
                }
            }

            ApplyMask(modules, isFunc, bestMask);
            WriteFormatBits(modules, bestMask);
            return modules;
        }

        public static Bitmap RenderBitmap(bool[,] matrix, int scale = 6, int quietZone = 4)
        {
            int n = matrix.GetLength(0);
            int imgSize = (n + quietZone * 2) * scale;
            var bmp = new Bitmap(imgSize, imgSize, PixelFormat.Format24bppRgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(Color.White);
            for (int r = 0; r < n; r++)
            {
                for (int c = 0; c < n; c++)
                {
                    if (matrix[r, c])
                        g.FillRectangle(Brushes.Black, (c + quietZone) * scale, (r + quietZone) * scale, scale, scale);
                }
            }
            return bmp;
        }

        private static void AppendBits(List<bool> list, int val, int len)
        {
            for (int i = len - 1; i >= 0; i--)
                list.Add(((val >> i) & 1) != 0);
        }

        private static void PlaceFinder(bool[,] m, bool[,] f, int row, int col)
        {
            int size = m.GetLength(0);
            for (int dr = -1; dr <= 7; dr++)
            {
                for (int dc = -1; dc <= 7; dc++)
                {
                    int r = row + dr, c = col + dc;
                    if (r < 0 || r >= size || c < 0 || c >= size) continue;
                    bool inBox = dr >= 0 && dr <= 6 && dc >= 0 && dc <= 6;
                    bool dark = inBox && (dr == 0 || dr == 6 || dc == 0 || dc == 6 || (dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4));
                    m[r, c] = dark;
                    f[r, c] = true;
                }
            }
        }

        private static void PlaceAlignment(bool[,] m, bool[,] f, int row, int col)
        {
            for (int dr = -2; dr <= 2; dr++)
            {
                for (int dc = -2; dc <= 2; dc++)
                {
                    m[row + dr, col + dc] = Math.Max(Math.Abs(dr), Math.Abs(dc)) != 1;
                    f[row + dr, col + dc] = true;
                }
            }
        }

        private static void ApplyMask(bool[,] m, bool[,] f, int mask)
        {
            int size = m.GetLength(0);
            for (int r = 0; r < size; r++)
            {
                for (int c = 0; c < size; c++)
                {
                    if (f[r, c]) continue;
                    bool inv = mask switch
                    {
                        0 => (r + c) % 2 == 0,
                        1 => r % 2 == 0,
                        2 => c % 3 == 0,
                        3 => (r + c) % 3 == 0,
                        4 => (r / 2 + c / 3) % 2 == 0,
                        5 => (r * c) % 2 + (r * c) % 3 == 0,
                        6 => ((r * c) % 2 + (r * c) % 3) % 2 == 0,
                        _ => ((r + c) % 2 + (r * c) % 3) % 2 == 0
                    };
                    if (inv) m[r, c] = !m[r, c];
                }
            }
        }

        private static void WriteFormatBits(bool[,] m, int mask)
        {
            int size = m.GetLength(0);
            int data = (1 << 3) | mask;
            int rem = data;
            for (int i = 0; i < 10; i++)
                rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
            int bits = ((data << 10) | rem) ^ 0x5412;

            for (int i = 0; i <= 5; i++) m[i, 8] = ((bits >> i) & 1) != 0;
            m[7, 8] = ((bits >> 6) & 1) != 0;
            m[8, 8] = ((bits >> 7) & 1) != 0;
            m[8, 7] = ((bits >> 8) & 1) != 0;
            for (int i = 9; i < 15; i++) m[8, 14 - i] = ((bits >> i) & 1) != 0;

            for (int i = 0; i < 8; i++) m[8, size - 1 - i] = ((bits >> i) & 1) != 0;
            for (int i = 8; i < 15; i++) m[size - 15 + i, 8] = ((bits >> i) & 1) != 0;
        }

        private static byte[] ComputeReedSolomon(byte[] data, int ecCount)
        {
            byte[] gen = new byte[ecCount];
            gen[ecCount - 1] = 1;
            byte root = 1;
            for (int i = 0; i < ecCount; i++)
            {
                for (int j = 0; j < ecCount; j++)
                {
                    gen[j] = GfMultiply(gen[j], root);
                    if (j + 1 < ecCount) gen[j] ^= gen[j + 1];
                }
                root = GfMultiply(root, 0x02);
            }

            byte[] res = new byte[ecCount];
            foreach (byte b in data)
            {
                byte factor = (byte)(b ^ res[0]);
                Array.Copy(res, 1, res, 0, ecCount - 1);
                res[ecCount - 1] = 0;
                for (int j = 0; j < ecCount; j++)
                    res[j] ^= GfMultiply(gen[j], factor);
            }
            return res;
        }

        private static byte GfMultiply(byte x, byte y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        private static int CalculatePenalty(bool[,] m)
        {
            int size = m.GetLength(0);
            int penalty = 0;

            for (int r = 0; r < size; r++)
            {
                int run = 1;
                for (int c = 1; c < size; c++)
                {
                    if (m[r, c] == m[r, c - 1]) run++;
                    else { if (run >= 5) penalty += 3 + (run - 5); run = 1; }
                }
                if (run >= 5) penalty += 3 + (run - 5);
            }

            for (int c = 0; c < size; c++)
            {
                int run = 1;
                for (int r = 1; r < size; r++)
                {
                    if (m[r, c] == m[r - 1, c]) run++;
                    else { if (run >= 5) penalty += 3 + (run - 5); run = 1; }
                }
                if (run >= 5) penalty += 3 + (run - 5);
            }

            for (int r = 0; r < size - 1; r++)
                for (int c = 0; c < size - 1; c++)
                    if (m[r, c] == m[r, c + 1] && m[r, c] == m[r + 1, c] && m[r, c] == m[r + 1, c + 1])
                        penalty += 3;

            int dark = 0;
            for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                    if (m[r, c]) dark++;
            int total = size * size;
            int k = Math.Abs(dark * 20 - total * 10) / total;
            penalty += k * 10;

            return penalty;
        }
    }

    public class SavedAddress
    {
        public string Label { get; set; }
        public string Address { get; set; }
    }

    public class SavedAccount
    {
        public UserProfile User { get; set; }
        public List<OrderRecord> OrderHistory { get; set; } = new List<OrderRecord>();
    }

    public class SavedData
    {
        public UserProfile User { get; set; }
        public List<OrderRecord> OrderHistory { get; set; } = new List<OrderRecord>();
        public List<SavedAccount> Accounts { get; set; } = new List<SavedAccount>();
        public bool IsDarkMode { get; set; }
    }

    public class Product
    {
        public string Emoji { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public decimal Price { get; set; }
        public decimal OldPrice { get; set; }
        public string GiftNote { get; set; }
        public bool IsSpecialOffer { get; set; }
        public bool IsAgeRestricted { get; set; }

        public bool OnSale => OldPrice > Price;
        public int DiscountPercent => OnSale ? (int)Math.Round((OldPrice - Price) / OldPrice * 100m) : 0;
        public bool HasGift => !string.IsNullOrWhiteSpace(GiftNote);
    }

    public class CartItem
    {
        public Product Item { get; set; }
        public int Qty { get; set; }
    }

    public class UserProfile
    {
        public string Name { get; set; }
        public string Surname { get; set; }
        public string PhonePrefix { get; set; }
        public string PhoneNumber { get; set; }
        public string Phone { get; set; }
        public string Address { get; set; }
        public string CardNo { get; set; }
        public string CardDate { get; set; }
        public string Cvv { get; set; }
        public decimal Cashback { get; set; }
        public string ProfileImageBase64 { get; set; }
        public bool IsAgeVerified { get; set; }
        public string VerifiedFin { get; set; }
        public DateTime? BirthDate { get; set; }
        public List<string> Favorites { get; set; } = new List<string>();
        public List<SavedAddress> SavedAddresses { get; set; } = new List<SavedAddress>();

        [JsonIgnore]
        public Image ProfileImage { get; set; }
    }

    public class CourierInfo
    {
        public string Name { get; set; }
        public string Phone { get; set; }
        public string Vehicle { get; set; }
        public double Rating { get; set; }
    }

    public class OrderRecord
    {
        public string OrderNo { get; set; }
        public string FiscalId { get; set; }
        public decimal VatAmount { get; set; }
        public DateTime CreatedAt { get; set; }
        public decimal Total { get; set; }
        public decimal CashbackUsed { get; set; }
        public decimal CashbackEarned { get; set; }
        public string PaymentMethod { get; set; }
        public string Address { get; set; }
        public string Phone { get; set; }
        public string CourierName { get; set; }
        public List<string> ItemsSummary { get; set; } = new List<string>();
        public List<string> Gifts { get; set; } = new List<string>();
        public int Rating { get; set; }
        public string Review { get; set; }
    }
}