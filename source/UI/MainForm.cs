using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using QrCodeGenerator.Core;
using WUH.Shared;

namespace QrCodeGenerator.UI
{
    public sealed class MainForm : UtilityForm
    {
        private const int LeftWidth = 400;
        private const int PreviewSize = 260;
        private const int MaxSliderScale = 64;

        private readonly ComboBox _type;
        private readonly ComboBox _ecc;
        private readonly Control[] _panels = new Control[5];

        // Text
        private readonly TextBox _text;
        // Wi-Fi
        private readonly TextBox _ssid, _wifiPassword;
        private readonly ComboBox _security;
        private readonly CheckBox _hidden, _showPassword;
        private readonly Label _wifiWarning;
        // Contact
        private readonly ComboBox _contactFormat;
        private readonly TextBox _first, _last, _phone, _email, _org, _web;
        // Email
        private readonly TextBox _mailTo, _mailSubject, _mailBody;
        // Phone
        private readonly TextBox _number;

        private readonly QrPreview _preview;
        private readonly Label _info;
        private readonly TrackBar _scale;
        private readonly Label _scaleLabel;
        private readonly Button _savePng, _saveSvg, _copy;
        private readonly Label _status;

        private QrCode _code;
        private bool _currentIsWifi;
        private bool _building = true;

        public MainForm() : base("QR Code Generator", "Make QR codes on this PC, with no internet.", 700)
        {
            var body = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = Padding.Empty };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(LeftWidth)));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ContentWidth - S(LeftWidth)));

            // ── left: inputs ──
            var left = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = Padding.Empty };
            left.Controls.Add(FieldLabel("What is it for?"));
            _type = Combo(new[] { "Text or web address", "Wi-Fi network", "Contact", "Email", "Phone number" }, S(LeftWidth - 20));
            _type.AccessibleName = "Content type";
            left.Controls.Add(_type);

            _text = Box(S(LeftWidth - 20), S(110), true, "Text or web address");
            _panels[0] = Panel(FieldLabel("Text or web address"), _text);

            _ssid = Box(S(LeftWidth - 20), 0, false, "Network name");
            _security = Combo(new[] { "WPA / WPA2 / WPA3", "WEP (old)", "No password" }, S(LeftWidth - 20));
            _security.AccessibleName = "Security type";
            _wifiPassword = Box(S(LeftWidth - 20), 0, false, "Wi-Fi password");
            _wifiPassword.UseSystemPasswordChar = true;
            _showPassword = Option("Show the password");
            _hidden = Option("Hidden network");
            _panels[1] = Panel(FieldLabel("Network name (SSID)"), _ssid, FieldLabel("Security"), _security, FieldLabel("Password"), _wifiPassword, _showPassword, _hidden);

            _contactFormat = Combo(new[] { "vCard 3.0 (works with most phones)", "MECARD (smaller code)" }, S(LeftWidth - 20));
            _contactFormat.AccessibleName = "Contact format";
            _first = Box(S(LeftWidth - 20) / 2 - S(4), 0, false, "First name");
            _last = Box(S(LeftWidth - 20) / 2 - S(4), 0, false, "Last name");
            _phone = Box(S(LeftWidth - 20), 0, false, "Phone number");
            _email = Box(S(LeftWidth - 20), 0, false, "Email address");
            _org = Box(S(LeftWidth - 20), 0, false, "Organisation");
            _web = Box(S(LeftWidth - 20), 0, false, "Website");
            var names = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = Padding.Empty };
            names.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(LeftWidth - 20) / 2));
            names.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(LeftWidth - 20) / 2));
            var firstCol = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            firstCol.Controls.Add(FieldLabel("First name")); firstCol.Controls.Add(_first);
            var lastCol = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            lastCol.Controls.Add(FieldLabel("Last name")); lastCol.Controls.Add(_last);
            names.Controls.Add(firstCol, 0, 0); names.Controls.Add(lastCol, 1, 0);
            _panels[2] = Panel(FieldLabel("Format"), _contactFormat, names, FieldLabel("Phone"), _phone, FieldLabel("Email"), _email, FieldLabel("Organisation"), _org, FieldLabel("Website"), _web);

            _mailTo = Box(S(LeftWidth - 20), 0, false, "Email address");
            _mailSubject = Box(S(LeftWidth - 20), 0, false, "Subject");
            _mailBody = Box(S(LeftWidth - 20), S(80), true, "Message");
            _panels[3] = Panel(FieldLabel("To"), _mailTo, FieldLabel("Subject (optional)"), _mailSubject, FieldLabel("Message (optional)"), _mailBody);

            _number = Box(S(LeftWidth - 20), 0, false, "Phone number");
            _panels[4] = Panel(FieldLabel("Phone number"), _number, HintLabel("Digits, and a + at the start for an international number."));

            foreach (var p in _panels) { p.Visible = false; left.Controls.Add(p); }

            left.Controls.Add(FieldLabel("Error correction"));
            _ecc = Combo(new[] { "Low: repairs about 7% damage", "Medium: about 15%", "Quartile: about 25%", "High: about 30%" }, S(LeftWidth - 20));
            _ecc.AccessibleName = "Error correction level";
            _ecc.SelectedIndex = 1;
            left.Controls.Add(_ecc);
            left.Controls.Add(HintLabel("Higher levels survive scratches and smudges, but make the code bigger."));

            _wifiWarning = new Label
            {
                AutoSize = true,
                MaximumSize = new Size(S(LeftWidth - 20), 0),
                BackColor = Theme.WarningBackground,
                ForeColor = Theme.Warning,
                Padding = new Padding(S(8)),
                Margin = new Padding(0, S(6), 0, 0),
                Text = "This code contains the Wi-Fi password in readable form. Anyone who sees or scans it can read the password. Share it only with people you trust. The app does not save it.",
                UseMnemonic = false,
                Visible = false,
            };
            left.Controls.Add(_wifiWarning);
            body.Controls.Add(left, 0, 0);

            // ── right: preview and output ──
            var right = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = Padding.Empty };
            _preview = new QrPreview(Theme) { Size = new Size(S(PreviewSize), S(PreviewSize)), Margin = new Padding(0, S(6), 0, S(6)), AccessibleName = "QR code preview" };
            right.Controls.Add(_preview);
            _info = new Label { AutoSize = true, MaximumSize = new Size(S(PreviewSize), 0), ForeColor = Theme.MutedText, Font = new Font("Segoe UI", 8.75f), Margin = Padding.Empty, UseMnemonic = false };
            right.Controls.Add(_info);
            right.Controls.Add(FieldLabel("Image size"));
            _scale = new TrackBar
            {
                Minimum = 1, Maximum = MaxSliderScale, Value = 10, TickStyle = TickStyle.None, AutoSize = false,
                Size = new Size(S(PreviewSize), S(30)), BackColor = Theme.Background, Margin = Padding.Empty, LargeChange = 4, AccessibleName = "Pixels per module",
            };
            right.Controls.Add(_scale);
            _scaleLabel = new Label { AutoSize = true, MaximumSize = new Size(S(PreviewSize), 0), ForeColor = Theme.Text, Margin = Padding.Empty, UseMnemonic = false };
            right.Controls.Add(_scaleLabel);
            body.Controls.Add(right, 1, 0);
            Root.Controls.Add(body);

            // ── buttons ──
            _savePng = PrimaryButton("Save PNG", 112);
            _saveSvg = SecondaryButton("Save SVG", 104);
            _copy = SecondaryButton("Copy image", 112);
            _savePng.Click += (s, e) => Save(true);
            _saveSvg.Click += (s, e) => Save(false);
            _copy.Click += (s, e) => CopyImage();
            var buttons = ButtonRow(_savePng, _saveSvg, _copy);
            buttons.Margin = new Padding(0, S(12), 0, 0);
            Root.Controls.Add(buttons);
            _status = new Label { AutoSize = true, MaximumSize = new Size(ContentWidth, 0), ForeColor = Theme.MutedText, Margin = new Padding(0, S(8), 0, 0), UseMnemonic = false };
            Root.Controls.Add(_status);
            Root.Controls.Add(FooterLabel("Version " + Version + "  ·  Everything is made on this PC. Nothing is saved, logged or sent anywhere. Images are black on white with a 4-module quiet zone."));
            AcceptButton = null;

            // ── sample data for screenshots only ──
            var sample = Environment.GetEnvironmentVariable("WUH_SAMPLE");
            if (string.Equals(sample, "wifi", StringComparison.OrdinalIgnoreCase))
            {
                _type.SelectedIndex = 1;
                _ssid.Text = "Example-Guest";
                _wifiPassword.Text = "example-pass-2026";
                _showPassword.Checked = true;
            }
            else if (!string.IsNullOrEmpty(sample))
            {
                _text.Text = "https://example.com";
            }
            if (_type.SelectedIndex < 0) _type.SelectedIndex = 0;

            EventHandler changed = (s, e) => { if (!_building) Update_(); };
            foreach (var t in new[] { _text, _ssid, _wifiPassword, _first, _last, _phone, _email, _org, _web, _mailTo, _mailSubject, _mailBody, _number }) t.TextChanged += changed;
            foreach (var c in new[] { _security, _contactFormat, _ecc }) c.SelectedIndexChanged += changed;
            _hidden.CheckedChanged += changed;
            _type.SelectedIndexChanged += (s, e) => { if (!_building) { ShowPanel(); Update_(); } };
            _showPassword.CheckedChanged += (s, e) => _wifiPassword.UseSystemPasswordChar = !_showPassword.Checked;
            _security.SelectedIndexChanged += (s, e) => _wifiPassword.Enabled = _security.SelectedIndex != 2;
            _scale.ValueChanged += (s, e) => { UpdateSizeLabel(); };
            _wifiPassword.UseSystemPasswordChar = !_showPassword.Checked;

            ShowPanel();
            ActiveControl = _type.SelectedIndex == 1 ? (Control)_ssid : _text;
            Shown += (s, e) => { foreach (var t in new[] { _text, _ssid }) { t.SelectionStart = t.TextLength; t.SelectionLength = 0; } };
            _building = false;
            Update_();
        }

        // ── building blocks ──

        private TextBox Box(int width, int height, bool multiline, string name)
        {
            var t = new TextBox
            {
                Width = width,
                BackColor = Theme.InputBackground,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 0, 0, S(2)),
                AccessibleName = name,
            };
            if (multiline) { t.Multiline = true; t.Height = height; t.ScrollBars = ScrollBars.Vertical; t.AcceptsReturn = true; }
            return t;
        }

        private ComboBox Combo(string[] items, int width)
        {
            var c = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = width,
                FlatStyle = Theme.IsDark ? FlatStyle.Flat : FlatStyle.System,
                BackColor = Theme.InputBackground,
                ForeColor = Theme.Text,
                Margin = new Padding(0, 0, 0, S(2)),
            };
            c.Items.AddRange(items);
            c.SelectedIndex = 0;
            return c;
        }

        private static FlowLayoutPanel Panel(params Control[] controls)
        {
            var p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = Padding.Empty };
            p.Controls.AddRange(controls);
            return p;
        }

        private void ShowPanel()
        {
            for (var i = 0; i < _panels.Length; i++) _panels[i].Visible = i == _type.SelectedIndex;
            _wifiWarning.Visible = _type.SelectedIndex == 1;
            _wifiPassword.Enabled = _security.SelectedIndex != 2;
        }

        // ── generate ──

        private string BuildPayload()
        {
            switch (_type.SelectedIndex)
            {
                case 0: return Payloads.Text(_text.Text);
                case 1: return Payloads.Wifi(_ssid.Text, _wifiPassword.Text,
                    _security.SelectedIndex == 0 ? WifiSecurity.Wpa : _security.SelectedIndex == 1 ? WifiSecurity.Wep : WifiSecurity.None, _hidden.Checked);
                case 2:
                    return _contactFormat.SelectedIndex == 0
                        ? Payloads.VCard(_first.Text, _last.Text, _phone.Text, _email.Text, _org.Text, _web.Text)
                        : Payloads.Mecard(_first.Text, _last.Text, _phone.Text, _email.Text, _org.Text, _web.Text);
                case 3: return Payloads.Email(_mailTo.Text, _mailSubject.Text, _mailBody.Text);
                default: return Payloads.Phone(_number.Text);
            }
        }

        // (named with a trailing underscore: Control.Update already exists)
        private void Update_()
        {
            _status.Text = "";
            _status.ForeColor = Theme.MutedText;
            try
            {
                var payload = BuildPayload();
                _code = QrEncoder.Encode(payload, (QrEcc)_ecc.SelectedIndex);
                _currentIsWifi = _type.SelectedIndex == 1;
                _preview.Show(_code, null);
                _info.Text = "Version " + _code.Version + "  ·  " + _code.Size + " × " + _code.Size + " modules  ·  " + (_code.Mode == QrMode.Byte ? "text (UTF-8)" : _code.Mode == QrMode.Numeric ? "numbers" : "capitals") + "  ·  mask " + _code.Mask;
                var max = Math.Min(MaxSliderScale, QrRender.MaxScale(_code));
                _scale.Maximum = max;
                if (_scale.Value > max) _scale.Value = max;
            }
            catch (ArgumentException ex)
            {
                Fail(ex.Message, false);
            }
            catch (QrTooLongException ex)
            {
                Fail(ex.Message + " Shorten the text or choose a lower error-correction level.", true);
            }
            var ok = _code != null;
            _savePng.Enabled = _saveSvg.Enabled = _copy.Enabled = _scale.Enabled = ok;
            UpdateSizeLabel();
        }

        private void Fail(string message, bool warn)
        {
            _code = null;
            _preview.Show(null, message);
            _info.Text = "";
            if (warn) { _status.Text = message; _status.ForeColor = Theme.Warning; }
        }

        private void UpdateSizeLabel()
        {
            if (_code == null) { _scaleLabel.Text = ""; return; }
            var px = QrRender.ModulesAcross(_code) * _scale.Value;
            _scaleLabel.Text = _scale.Value + " pixel" + (_scale.Value == 1 ? "" : "s") + " per square  =  " + px + " × " + px + " px";
        }

        // ── output ──

        private void Save(bool png)
        {
            if (_code == null) return;
            using (var dlg = new SaveFileDialog
            {
                Title = png ? "Save QR code as PNG" : "Save QR code as SVG",
                Filter = png ? "PNG image (*.png)|*.png" : "SVG image (*.svg)|*.svg",
                DefaultExt = png ? "png" : "svg",
                FileName = "qr-code",
                OverwritePrompt = true,
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (png)
                        using (var bmp = QrRender.ToBitmap(_code, _scale.Value)) bmp.Save(dlg.FileName, ImageFormat.Png);
                    else
                        File.WriteAllText(dlg.FileName, QrRender.ToSvg(_code, _scale.Value), new UTF8Encoding(false));
                    _status.ForeColor = Theme.Success;
                    _status.Text = "Saved " + Path.GetFileName(dlg.FileName) + "." + (_currentIsWifi ? " The image contains the Wi-Fi password in readable form." : "");
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ExternalException)
                {
                    _status.ForeColor = Theme.Error;
                    _status.Text = "Could not save the file. Choose another folder or name. (" + ex.GetType().Name + ")";
                }
            }
        }

        private void CopyImage()
        {
            if (_code == null) return;
            try
            {
                using (var bmp = QrRender.ToBitmap(_code, _scale.Value)) Clipboard.SetImage(bmp);
                _status.ForeColor = Theme.Success;
                _status.Text = "Image copied." + (_currentIsWifi ? " It contains the Wi-Fi password in readable form." : "");
            }
            catch (ExternalException)
            {
                _status.ForeColor = Theme.Error;
                _status.Text = "Windows would not let this app use the clipboard. Try again.";
            }
        }

        // ── preview ──

        private sealed class QrPreview : Control
        {
            private readonly Theme _theme;
            private QrCode _code;
            private string _message;
            private Bitmap _cache;
            private int _cacheScale;

            public QrPreview(Theme theme)
            {
                _theme = theme;
                DoubleBuffered = true;
                SetStyle(ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                TabStop = false;
            }

            public void Show(QrCode code, string message)
            {
                _code = code; _message = message;
                _cache?.Dispose(); _cache = null;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(_code != null ? Color.White : _theme.Surface);
                using (var pen = new Pen(_theme.Border)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                if (_code == null)
                {
                    var text = string.IsNullOrEmpty(_message) ? "Your QR code appears here." : _message;
                    using (var brush = new SolidBrush(_theme.MutedText))
                    using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(text, Font, brush, new RectangleF(10, 10, Width - 20, Height - 20), fmt);
                    return;
                }
                var across = QrRender.ModulesAcross(_code);
                var scale = Math.Max(1, (Math.Min(Width, Height) - 2) / across);
                if (_cache == null || _cacheScale != scale) { _cache?.Dispose(); _cache = QrRender.ToBitmap(_code, scale); _cacheScale = scale; }
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImageUnscaled(_cache, (Width - _cache.Width) / 2, (Height - _cache.Height) / 2);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) _cache?.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
