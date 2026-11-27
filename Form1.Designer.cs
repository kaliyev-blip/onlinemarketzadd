#nullable disable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace OnlineMarket
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        private Color cBg = ColorTranslator.FromHtml("#F4F6F9");
        private Color cCard = Color.White;
        private Color cText = ColorTranslator.FromHtml("#1E293B");
        private Color cMuted = ColorTranslator.FromHtml("#64748B");
        private Color cAccent = ColorTranslator.FromHtml("#2563EB");
        private Color cAccentLight = ColorTranslator.FromHtml("#DBEAFE");
        private readonly Color cSale = ColorTranslator.FromHtml("#DC2626");
        private readonly Color cGreen = ColorTranslator.FromHtml("#16A34A");
        private readonly Color cGold = ColorTranslator.FromHtml("#F59E0B");
        private Color cBorder = ColorTranslator.FromHtml("#E2E8F0");

        private static readonly string[] PhonePrefixes = { "050", "051", "055", "070", "077", "099", "010", "060" };

        private Panel pnlAuth, pnlShop, pnlCheckout, pnlTracking;

        private TextBox txtName, txtSurname, txtPhone, txtAddress, txtCardNo, txtCardDate, txtCvv;
        private ComboBox cmbPhonePrefix;
        private CheckBox chkTerms;
        private FlowLayoutPanel flowSavedAccounts;
        private Button btnAuthTheme;

        private Panel pnlTop;
        private TextBox txtSearch;
        private ComboBox cmbSort;
        private Button btnTheme;
        private PictureBox picProfile;
        private Label lblUserName, lblCashback;
        private FlowLayoutPanel flowProducts, flowCart;
        private Button[] btnCats, btnTips;
        private CheckBox chkUseCashback;
        private Label lblFreeDeliveryHint, lblCartGifts, lblSubtotal, lblDelivery, lblTip, lblCashbackUsed, lblTotal;

        private TextBox txtOrderAddress, txtOrderPhone, txtNewCardNo, txtNewCardDate, txtNewCvv, txtPromo;
        private ComboBox cmbOrderPhonePrefix, cmbSavedAddresses;
        private RadioButton rbCard, rbCash, rbSavedCard, rbNewCard;
        private Panel pnlCardChoice, pnlNewCard, pnlCash;
        private CheckBox chkCheckoutCashback;
        private Label lblPromoStatus, lblOrderSum, lblOrderTotal, lblOrderEarn;

        private Label lblTrackTitle, lblCountdown, lblEta, lblCourierInfo, lblTrackDetails, lblRatingWaiting, lblRatingDesc;
        private ProgressBar prgTrack;
        private Label[] lblStages;
        private Panel pnlRating;
        private Button[] btnStars;
        private TextBox txtReview;
        private Button btnSubmitRating;
        private System.Windows.Forms.Timer tmrDelivery;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                var disposedImages = new HashSet<Image>();
                if (user?.ProfileImage != null && disposedImages.Add(user.ProfileImage))
                    user.ProfileImage.Dispose();
                if (savedAccounts != null)
                {
                    foreach (var acc in savedAccounts)
                    {
                        if (acc?.User?.ProfileImage != null && disposedImages.Add(acc.User.ProfileImage))
                            acc.User.ProfileImage.Dispose();
                    }
                }
                tmrDelivery?.Dispose();
                components?.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();

            Text = "Online Market";
            ClientSize = new Size(1260, 780);
            MinimumSize = new Size(1180, 740);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = cBg;
            Font = new Font("Segoe UI", 13f, GraphicsUnit.Pixel);

            tmrDelivery = new System.Windows.Forms.Timer(components) { Interval = 100 };
            tmrDelivery.Tick += tmrDelivery_Tick;

            BuildAuthScreen();
            BuildShopScreen();
            BuildCheckoutScreen();
            BuildTrackingScreen();
        }

        private void BuildAuthScreen()
        {
            pnlAuth = Pnl(this, 0, 0, 1260, 780, cBg);
            pnlAuth.Dock = DockStyle.Fill;

            btnAuthTheme = Btn(pnlAuth, "🌙 Gecə", 1144, 16, 96, 32, btnTheme_Click, false);
            btnAuthTheme.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnAuthTheme.Font = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);

            var authWrap = Pnl(pnlAuth, 200, 68, 860, 636, cBg);
            authWrap.Anchor = AnchorStyles.None;

            var card = Pnl(authWrap, 0, 0, 460, 636, cCard);

            Lbl(card, "🛒 Online Market", 28, 22, 404, 34, 24, true, cAccent, ContentAlignment.MiddleCenter);
            Lbl(card, "Alış-verişə başlamaq üçün qeydiyyatdan keçin", 28, 58, 404, 22, 13, false, cMuted, ContentAlignment.MiddleCenter);

            Lbl(card, "Ad", 28, 96, 196, 20, 12.5f, true);
            txtName = Txt(card, 28, 118, 196, 30);
            txtName.TextChanged += CapitalizeFirst_TextChanged;

            Lbl(card, "Soyad", 236, 96, 196, 20, 12.5f, true);
            txtSurname = Txt(card, 236, 118, 196, 30);
            txtSurname.TextChanged += CapitalizeFirst_TextChanged;

            Lbl(card, "Telefon nömrəsi", 28, 160, 404, 20, 12.5f, true);
            var lblCode = Lbl(card, "+994", 28, 182, 54, 30, 13, true, cText, ContentAlignment.MiddleCenter);
            lblCode.BackColor = cBg;
            lblCode.Tag = "bg";

            cmbPhonePrefix = Cmb(card, 88, 182, 74, 30, PhonePrefixes);
            txtPhone = Txt(card, 168, 182, 264, 30, 7, "1234567");
            txtPhone.KeyPress += OnlyDigits_KeyPress;

            Lbl(card, "Çatdırılma ünvanı", 28, 224, 404, 20, 12.5f, true);
            txtAddress = Txt(card, 28, 246, 404, 30, 160, "Məs: Bakı, Nizami küç. 45, mənzil 12");

            Lbl(card, "Bank kartı məlumatları", 28, 294, 404, 22, 13.5f, true, cAccent);

            Lbl(card, "Kart nömrəsi (16 rəqəm)", 28, 322, 404, 20, 12.5f, true);
            txtCardNo = Txt(card, 28, 344, 404, 30, 16, "4169738812345678");
            txtCardNo.KeyPress += OnlyDigits_KeyPress;

            Lbl(card, "Bitmə tarixi (MM/YY)", 28, 386, 196, 20, 12.5f, true);
            txtCardDate = Txt(card, 28, 408, 196, 30, 5, "12/28");
            txtCardDate.TextChanged += CardDate_TextChanged;

            Lbl(card, "CVV (3 rəqəm)", 236, 386, 196, 20, 12.5f, true);
            txtCvv = Txt(card, 236, 408, 196, 30, 3, "123");
            txtCvv.PasswordChar = '•';
            txtCvv.KeyPress += OnlyDigits_KeyPress;

            chkTerms = new CheckBox
            {
                Text = "Xidmət şərtləri və məxfilik siyasəti ilə razıyam",
                Location = new Point(28, 456),
                Size = new Size(404, 26),
                Font = new Font("Segoe UI", 12.5f, GraphicsUnit.Pixel),
                ForeColor = cText
            };
            card.Controls.Add(chkTerms);

            Btn(card, "Qeydiyyatdan keç", 28, 502, 404, 46, btnRegister_Click);
            Lbl(card, "🎁 Hər sifarişdən 3% cashback • 20 AZN+ pulsuz çatdırılma", 28, 566, 404, 24, 12, false, cGreen, ContentAlignment.MiddleCenter);

            var savedCard = Pnl(authWrap, 480, 0, 380, 636, cCard);
            Lbl(savedCard, "👤 Əvvəlki hesablar", 24, 22, 332, 32, 20, true, cAccent);
            Lbl(savedCard, "Bir kliklə əvvəlki hesabınıza daxil olun", 24, 56, 332, 20, 12.5f, false, cMuted);
            Pnl(savedCard, 24, 86, 332, 1, cBorder);

            flowSavedAccounts = new FlowLayoutPanel
            {
                Location = new Point(16, 96),
                Size = new Size(348, 486),
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = cCard
            };
            savedCard.Controls.Add(flowSavedAccounts);

            Lbl(savedCard, "💾 Hesablar JSON faylında yadda saxlanılır", 24, 592, 332, 24, 11.5f, false, cMuted, ContentAlignment.MiddleCenter);
        }

        private void BuildShopScreen()
        {
            pnlShop = Pnl(this, 0, 0, 1260, 780, cBg);
            pnlShop.Dock = DockStyle.Fill;

            flowProducts = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(12),
                BackColor = cBg
            };

            var pnlCart = Pnl(null, 0, 0, 344, 666, cCard);
            pnlCart.Dock = DockStyle.Right;

            var pnlCartHeader = Pnl(null, 0, 0, 344, 70, cCard);
            pnlCartHeader.Dock = DockStyle.Top;
            Lbl(pnlCartHeader, "🛒 Səbət", 14, 10, 200, 28, 18, true);
            var btnClear = Btn(pnlCartHeader, "Təmizlə", 244, 10, 86, 28, btnClearCart_Click, false);
            btnClear.Font = new Font("Segoe UI", 12f, GraphicsUnit.Pixel);
            lblFreeDeliveryHint = Lbl(pnlCartHeader, "Çatdırılma 2.00 AZN • 20 AZN+ pulsuz", 14, 42, 316, 20, 12, true, cMuted);
            Pnl(pnlCartHeader, 0, 69, 344, 1, cBorder).Dock = DockStyle.Bottom;

            var pnlCartBottom = Pnl(null, 0, 0, 344, 348, cCard);
            pnlCartBottom.Dock = DockStyle.Bottom;
            Pnl(pnlCartBottom, 0, 0, 344, 1, cBorder).Dock = DockStyle.Top;

            Lbl(pnlCartBottom, "Kuryerə bəxşiş:", 14, 10, 316, 20, 12.5f, true);
            decimal[] tipVals = { 0m, 1m, 2m, 5m };
            btnTips = new Button[tipVals.Length];
            for (int i = 0; i < tipVals.Length; i++)
            {
                string label = tipVals[i] == 0m ? "Yox" : tipVals[i].ToString("0") + " AZN";
                var b = Btn(pnlCartBottom, label, 14 + i * 80, 34, 74, 30, btnTip_Click, false);
                b.Tag = tipVals[i];
                b.Font = new Font("Segoe UI", 12f, GraphicsUnit.Pixel);
                btnTips[i] = b;
            }

            chkUseCashback = new CheckBox
            {
                Text = "Cashback istifadə et (0.00 AZN)",
                Location = new Point(14, 72),
                Size = new Size(316, 24),
                Font = new Font("Segoe UI", 12.5f, GraphicsUnit.Pixel),
                ForeColor = cText
            };
            chkUseCashback.CheckedChanged += chkCashback_CheckedChanged;
            pnlCartBottom.Controls.Add(chkUseCashback);

            lblCartGifts = Lbl(pnlCartBottom, "💡 30 AZN+ sifarişdə Şokolad hədiyyə!", 14, 98, 316, 38, 11.5f, true, cMuted);

            lblSubtotal = SummaryRow(pnlCartBottom, "Ara cəm:", 142, false);
            lblDelivery = SummaryRow(pnlCartBottom, "Çatdırılma:", 166, false);
            lblTip = SummaryRow(pnlCartBottom, "Bəxşiş:", 190, false);
            lblCashbackUsed = SummaryRow(pnlCartBottom, "Cashback:", 214, false, cGreen);
            Pnl(pnlCartBottom, 14, 242, 316, 1, cBorder);
            lblTotal = SummaryRow(pnlCartBottom, "Yekun:", 250, true, cAccent);

            Btn(pnlCartBottom, "Sifarişi rəsmiləşdir", 14, 290, 316, 44, btnCheckout_Click);

            flowCart = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = cCard
            };

            pnlCart.Controls.Add(flowCart);
            pnlCart.Controls.Add(pnlCartBottom);
            pnlCart.Controls.Add(pnlCartHeader);

            pnlTop = Pnl(null, 0, 0, 1260, 116, cCard);
            pnlTop.Dock = DockStyle.Top;

            Lbl(pnlTop, "🛒 Online Market", 18, 12, 202, 36, 22, true, cAccent);

            txtSearch = Txt(pnlTop, 226, 15, 220, 30, 80, "Məhsul axtar...");
            txtSearch.TextChanged += txtSearch_TextChanged;

            cmbSort = Cmb(pnlTop, 454, 15, 172, 30, new[]
            {
                "Sıralama: Standart",
                "Ucuzdan bahaya",
                "Bahadan ucuza",
                "Ən çox endirimlilər"
            });
            cmbSort.SelectedIndexChanged += cmbSort_SelectedIndexChanged;

            var btnHistory = Btn(pnlTop, "📜 Sifarişlərim", 634, 14, 122, 32, btnHistory_Click, false);
            btnHistory.Font = new Font("Segoe UI", 12f, GraphicsUnit.Pixel);

            btnTheme = Btn(pnlTop, "🌙", 764, 14, 42, 32, btnTheme_Click, false);
            btnTheme.Font = new Font("Segoe UI Emoji", 14f, GraphicsUnit.Pixel);

            var pnlProfile = Pnl(pnlTop, 840, 6, 404, 48, cBg);
            pnlProfile.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            picProfile = new PictureBox
            {
                Location = new Point(6, 4),
                Size = new Size(40, 40),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = cCard,
                BorderStyle = BorderStyle.FixedSingle,
                Cursor = Cursors.Hand
            };
            picProfile.Click += btnPhoto_Click;
            pnlProfile.Controls.Add(picProfile);

            lblUserName = Lbl(pnlProfile, "İstifadəçi", 52, 4, 166, 20, 13, true);
            lblCashback = Lbl(pnlProfile, "Cashback: 0.00 AZN", 52, 24, 166, 18, 11.5f, true, cGreen);

            var btnPhoto = Btn(pnlProfile, "📷", 222, 8, 38, 32, btnPhoto_Click, false);
            btnPhoto.Font = new Font("Segoe UI Emoji", 14f, GraphicsUnit.Pixel);

            var btnEditProfile = Btn(pnlProfile, "⚙️ Profil", 264, 8, 60, 32, btnEditProfile_Click, false);
            btnEditProfile.Font = new Font("Segoe UI", 11.5f, FontStyle.Bold, GraphicsUnit.Pixel);

            var btnLogout = Btn(pnlProfile, "🚪 Çıxış", 328, 8, 70, 32, btnLogout_Click, false);
            btnLogout.Font = new Font("Segoe UI", 11.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            btnLogout.ForeColor = cSale;

            var rowDivider = Pnl(pnlTop, 0, 60, 1260, 1, cBorder);
            rowDivider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            var flowCats = new FlowLayoutPanel
            {
                Location = new Point(14, 66),
                Size = new Size(1232, 44),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                WrapContents = false,
                AutoScroll = false,
                BackColor = cCard
            };
            pnlTop.Controls.Add(flowCats);

            string[] cats = { "Hamısı", "❤️ Sevimlilər", "Endirimlər", "🎁 Təkliflər", "Meyvə-Tərəvəz", "Süd", "İçkilər", "Qəlyanaltı", "Çörək", "Siqaretlər", "Spirtli içkilər" };
            int[] catWidths = { 68, 106, 86, 100, 118, 56, 72, 90, 66, 88, 114 };
            btnCats = new Button[cats.Length];
            for (int i = 0; i < cats.Length; i++)
            {
                var b = Btn(flowCats, cats[i], 0, 0, catWidths[i], 34, btnCat_Click, false);
                b.Margin = new Padding(3, 4, 3, 4);
                b.Font = new Font("Segoe UI", 12f, GraphicsUnit.Pixel);
                btnCats[i] = b;
            }

            Pnl(pnlTop, 0, 115, 1260, 1, cBorder).Dock = DockStyle.Bottom;

            pnlShop.Controls.Add(flowProducts);
            pnlShop.Controls.Add(pnlCart);
            pnlShop.Controls.Add(pnlTop);
        }

        private void BuildCheckoutScreen()
        {
            pnlCheckout = Pnl(this, 0, 0, 1260, 780, cBg);
            pnlCheckout.Dock = DockStyle.Fill;

            var wrap = Pnl(pnlCheckout, 150, 56, 960, 650, cBg);
            wrap.Anchor = AnchorStyles.None;

            var left = Pnl(wrap, 0, 0, 540, 650, cCard);
            Lbl(left, "Sifarişin rəsmiləşdirilməsi", 24, 20, 492, 32, 22, true, cAccent);

            Lbl(left, "Çatdırılma ünvanı", 24, 64, 220, 20, 12.5f, true);
            cmbSavedAddresses = Cmb(left, 256, 60, 260, 26, Array.Empty<string>());
            cmbSavedAddresses.SelectedIndexChanged += cmbSavedAddresses_SelectedIndexChanged;
            txtOrderAddress = Txt(left, 24, 90, 492, 30);

            Lbl(left, "Əlaqə nömrəsi", 24, 132, 492, 20, 12.5f, true);
            var lblCode = Lbl(left, "+994", 24, 154, 54, 30, 13, true, cText, ContentAlignment.MiddleCenter);
            lblCode.BackColor = cBg;
            lblCode.Tag = "bg";
            cmbOrderPhonePrefix = Cmb(left, 84, 154, 74, 30, PhonePrefixes);
            txtOrderPhone = Txt(left, 164, 154, 352, 30, 7, "1234567");
            txtOrderPhone.KeyPress += OnlyDigits_KeyPress;

            Lbl(left, "Ödəniş üsulu", 24, 202, 492, 22, 13.5f, true, cAccent);

            rbCard = new RadioButton { Text = "💳 Bank kartı", Location = new Point(24, 230), Size = new Size(160, 26), Checked = true };
            rbCash = new RadioButton { Text = "💵 Nağd ödəniş", Location = new Point(200, 230), Size = new Size(160, 26) };
            rbCard.CheckedChanged += rbPayment_CheckedChanged;
            rbCash.CheckedChanged += rbPayment_CheckedChanged;
            left.Controls.Add(rbCard);
            left.Controls.Add(rbCash);

            pnlCardChoice = Pnl(left, 24, 264, 492, 214, cBg);
            rbSavedCard = new RadioButton { Text = "Saxlanılmış kart", Location = new Point(14, 12), Size = new Size(464, 24), Checked = true };
            rbNewCard = new RadioButton { Text = "Yeni kart əlavə et", Location = new Point(14, 42), Size = new Size(464, 24) };
            rbSavedCard.CheckedChanged += rbPayment_CheckedChanged;
            rbNewCard.CheckedChanged += rbPayment_CheckedChanged;
            pnlCardChoice.Controls.Add(rbSavedCard);
            pnlCardChoice.Controls.Add(rbNewCard);

            pnlNewCard = Pnl(pnlCardChoice, 14, 74, 464, 128, cCard);
            pnlNewCard.Visible = false;
            Lbl(pnlNewCard, "Kart nömrəsi (16 rəqəm)", 12, 8, 440, 18, 12, true);
            txtNewCardNo = Txt(pnlNewCard, 12, 28, 440, 28, 16, "4169738812345678");
            txtNewCardNo.KeyPress += OnlyDigits_KeyPress;

            Lbl(pnlNewCard, "MM/YY", 12, 66, 212, 18, 12, true);
            txtNewCardDate = Txt(pnlNewCard, 12, 86, 212, 28, 5, "12/28");
            txtNewCardDate.TextChanged += CardDate_TextChanged;

            Lbl(pnlNewCard, "CVV", 240, 66, 212, 18, 12, true);
            txtNewCvv = Txt(pnlNewCard, 240, 86, 212, 28, 3, "123");
            txtNewCvv.PasswordChar = '•';
            txtNewCvv.KeyPress += OnlyDigits_KeyPress;

            pnlCash = Pnl(left, 24, 264, 492, 66, cBg);
            pnlCash.Visible = false;
            Lbl(pnlCash, "💵 Ödəniş qapıda nağd şəkildə kuryerə təqdim olunacaq.", 14, 16, 464, 34, 13, false, cText);

            Lbl(left, "Promo kod", 24, 496, 492, 20, 12.5f, true);
            txtPromo = Txt(left, 24, 518, 344, 32, 20, "BAKU10 və ya PULSUZ");
            Btn(left, "Tətbiq et", 378, 516, 138, 36, btnApplyPromo_Click, false);
            lblPromoStatus = Lbl(left, "Mövcud kodlar: BAKU10 (10% endirim), PULSUZ (pulsuz çatdırılma)", 24, 558, 492, 34, 11.5f, false, cMuted);

            var right = Pnl(wrap, 560, 0, 400, 650, cCard);
            Lbl(right, "Sifariş xülasəsi", 24, 20, 352, 32, 20, true);

            chkCheckoutCashback = new CheckBox
            {
                Text = "Cashback istifadə et (0.00 AZN)",
                Location = new Point(24, 68),
                Size = new Size(352, 26),
                Font = new Font("Segoe UI", 13f, GraphicsUnit.Pixel)
            };
            chkCheckoutCashback.CheckedChanged += chkCashback_CheckedChanged;
            right.Controls.Add(chkCheckoutCashback);

            Pnl(right, 24, 104, 352, 1, cBorder);

            lblOrderSum = Lbl(right, "", 24, 118, 352, 230, 13.5f, false, cText, ContentAlignment.TopLeft);
            Pnl(right, 24, 362, 352, 1, cBorder);

            lblOrderTotal = Lbl(right, "Yekun: 0.00 AZN", 24, 378, 352, 34, 22, true, cAccent);
            lblOrderEarn = Lbl(right, "", 24, 420, 352, 42, 12.5f, true, cGreen);

            Btn(right, "✅ Sifarişi təsdiqlə", 24, 516, 352, 48, btnConfirm_Click);
            Btn(right, "← Mağazaya qayıt", 24, 578, 352, 42, btnBack_Click, false);
        }

        private void BuildTrackingScreen()
        {
            pnlTracking = Pnl(this, 0, 0, 1260, 780, cBg);
            pnlTracking.Dock = DockStyle.Fill;

            var wrap = Pnl(pnlTracking, 140, 48, 980, 670, cBg);
            wrap.Anchor = AnchorStyles.None;

            var topCard = Pnl(wrap, 0, 0, 980, 226, cCard);
            lblTrackTitle = Lbl(topCard, "Sifariş icra olunur", 24, 18, 600, 34, 22, true);
            lblCountdown = Lbl(topCard, "✅ Çatdırıldı", 640, 18, 316, 34, 22, true, cGreen, ContentAlignment.MiddleRight);
            lblCountdown.Visible = false;
            lblEta = Lbl(topCard, "", 24, 58, 932, 24, 13.5f, false, cMuted);

            prgTrack = new ProgressBar
            {
                Location = new Point(24, 96),
                Size = new Size(932, 24),
                Minimum = 0,
                Maximum = 100,
                Style = ProgressBarStyle.Continuous
            };
            topCard.Controls.Add(prgTrack);

            string[] stageNames = { "1. Təsdiqləndi", "2. Hazırlanır", "3. Kuryer yoldadır", "4. Çatdırıldı" };
            lblStages = new Label[stageNames.Length];
            for (int i = 0; i < stageNames.Length; i++)
            {
                lblStages[i] = Lbl(topCard, stageNames[i], 24 + i * 236, 142, 224, 56, 13.5f, true, cMuted, ContentAlignment.MiddleCenter);
                lblStages[i].BackColor = cBg;
            }

            var leftCard = Pnl(wrap, 0, 244, 480, 356, cCard);
            Lbl(leftCard, "🛵 Kuryer məlumatları", 20, 16, 440, 26, 16, true, cAccent);
            lblCourierInfo = Lbl(leftCard, "", 20, 48, 440, 96, 13, false, cText, ContentAlignment.TopLeft);

            Btn(leftCard, "📞 Zəng et", 20, 152, 212, 38, btnCallCourier_Click);
            Btn(leftCard, "💬 Mesaj göndər", 248, 152, 212, 38, btnMsgCourier_Click, false);

            Pnl(leftCard, 20, 204, 440, 1, cBorder);
            Lbl(leftCard, "📦 Sifariş detalları", 20, 216, 440, 24, 15, true);
            lblTrackDetails = Lbl(leftCard, "", 20, 244, 440, 102, 12, false, cMuted, ContentAlignment.TopLeft);

            var rightCard = Pnl(wrap, 500, 244, 480, 356, cCard);
            Lbl(rightCard, "⭐ Sifarişi qiymətləndirin", 20, 16, 440, 26, 16, true, cAccent);

            lblRatingWaiting = Lbl(
                rightCard,
                "⏳ Sifariş çatdırıldıqdan sonra xidməti qiymətləndirə və rəyinizə görə +0.50 AZN bonus cashback qazana bilərsiniz.",
                20, 120, 440, 90, 13.5f, false, cMuted, ContentAlignment.MiddleCenter);

            pnlRating = Pnl(rightCard, 20, 52, 440, 288, cCard);
            pnlRating.Visible = false;

            btnStars = new Button[5];
            for (int i = 0; i < 5; i++)
            {
                var sb = Btn(pnlRating, "☆", 32 + i * 76, 8, 66, 54, btnStar_Click, false);
                sb.Tag = i + 1;
                sb.Font = new Font("Segoe UI", 28f, GraphicsUnit.Pixel);
                btnStars[i] = sb;
            }

            lblRatingDesc = Lbl(pnlRating, "Qiymət seçin", 0, 70, 440, 26, 14, true, cMuted, ContentAlignment.MiddleCenter);
            Lbl(pnlRating, "Rəyiniz (istəyə bağlı):", 0, 104, 440, 20, 12.5f, true);

            txtReview = new TextBox
            {
                Location = new Point(0, 128),
                Size = new Size(440, 92),
                Multiline = true,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 13f, GraphicsUnit.Pixel)
            };
            pnlRating.Controls.Add(txtReview);

            btnSubmitRating = Btn(pnlRating, "Qiymətləndirməni göndər", 0, 234, 440, 44, btnSubmitRating_Click);

            Btn(wrap, "🧾 Qəbzi yüklə", 332, 616, 196, 44, btnDownloadReceipt_Click, false);
            Btn(wrap, "📜 Sifariş tarixçəsi", 540, 616, 204, 44, btnHistory_Click, false);
            Btn(wrap, "🛒 Yeni sifariş ver", 756, 616, 224, 44, btnNewOrder_Click);
        }

        private Panel Pnl(Control parent, int x, int y, int w, int h, Color bg)
        {
            var p = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = bg };
            if (bg == cBg) p.Tag = "bg";
            else if (bg == cCard) p.Tag = "card";
            else if (bg == cBorder) p.Tag = "border";
            parent?.Controls.Add(p);
            return p;
        }

        private Label Lbl(Control parent, string text, int x, int y, int w, int h, float size, bool bold = false, Color? color = null, ContentAlignment align = ContentAlignment.MiddleLeft)
        {
            var l = new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel),
                ForeColor = color ?? cText,
                TextAlign = align
            };
            if (!color.HasValue || color.Value == cText) l.Tag = "text";
            else if (color.Value == cMuted) l.Tag = "muted";
            else if (color.Value == cAccent) l.Tag = "accent";
            parent?.Controls.Add(l);
            return l;
        }

        private TextBox Txt(Control parent, int x, int y, int w, int h, int maxLength = 200, string placeholder = "")
        {
            var t = new TextBox
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                MaxLength = maxLength,
                PlaceholderText = placeholder,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 13.5f, GraphicsUnit.Pixel)
            };
            parent?.Controls.Add(t);
            return t;
        }

        private ComboBox Cmb(Control parent, int x, int y, int w, int h, string[] items)
        {
            var c = new ComboBox
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 13f, GraphicsUnit.Pixel)
            };
            c.Items.AddRange(items);
            if (c.Items.Count > 0) c.SelectedIndex = 0;
            parent?.Controls.Add(c);
            return c;
        }

        private Button Btn(Control parent, string text, int x, int y, int w, int h, EventHandler click, bool primary = true)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold, GraphicsUnit.Pixel),
                Tag = primary ? "primary" : "secondary"
            };
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = cBorder;
            b.BackColor = primary ? cAccent : cBg;
            b.ForeColor = primary ? Color.White : cText;
            if (click != null) b.Click += click;
            parent?.Controls.Add(b);
            return b;
        }

        private Label SummaryRow(Control parent, string title, int y, bool bold, Color? valColor = null)
        {
            Lbl(parent, title, 14, y, 160, bold ? 28 : 22, bold ? 16 : 13, bold, bold ? cText : cMuted);
            return Lbl(parent, "0.00 AZN", 176, y, 154, bold ? 28 : 22, bold ? 17 : 13, true, valColor ?? cText, ContentAlignment.MiddleRight);
        }

        private void SetActive(Button b, bool active)
        {
            if (b.Tag is string || b.Tag == null)
                b.Tag = active ? "primary" : "secondary";
            b.BackColor = active ? cAccent : cBg;
            b.ForeColor = active ? Color.White : cText;
            b.FlatAppearance.BorderSize = active ? 0 : 1;
            b.FlatAppearance.BorderColor = cBorder;
        }
    }
}