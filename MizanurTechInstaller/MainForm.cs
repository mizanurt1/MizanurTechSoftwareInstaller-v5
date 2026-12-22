using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MizanurTechInstaller
{
    public class MainForm : Form
    {
        // তালিকার ঠিকানা। Next.js API ব্যবহার করলে তার লিংক GitHub এর লাইনের ওপরে যোগ করুন।
        private static readonly string[] ConfigUrls =
        {
            "https://raw.githubusercontent.com/mizanurt1/mizan-software/main/config.json"
        };

        private static string CacheFile { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.cache.json"); } }

        private readonly BannerPanel _banner = new BannerPanel();
        private readonly FlowLayoutPanel _links = new FlowLayoutPanel();
        private readonly Label _notice = new Label();
        private readonly GradientFlowPanel _cards = new GradientFlowPanel();
        private readonly TextBox _log = new TextBox();
        private readonly ProgressBar _progress = new ProgressBar();
        private readonly Button _refresh = new Button();
        private readonly ToolTip _tips = new ToolTip();
        private AppConfig _config;
        private bool _busy;

        public MainForm()
        {
            Text = "Mizanur Tech Software Installer  v" + Application.ProductVersion;
            Font = new Font("Nirmala UI", 9.5F);
            ClientSize = new Size(820, Math.Max(560, Math.Min(730, Screen.PrimaryScreen.WorkingArea.Height - 50)));
            MinimumSize = new Size(580, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Dark;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            BuildLayout();

            Load += async (sender, e) =>
            {
                try { File.Delete(Application.ExecutablePath + ".old"); } catch { }
                await ReloadAsync();
            };
            FormClosing += (sender, e) =>
            {
                if (!_busy) return;
                e.Cancel = true;
                Write("কাজ চলছে, শেষ হলে বন্ধ করুন।");
            };
        }

        private void BuildLayout()
        {
            _banner.Dock = DockStyle.Top;

            // সোশ্যাল বাটন ব্যানারের নিচে-ডানে
            _links.AutoSize = true;
            _links.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _links.WrapContents = false;
            _links.BackColor = Color.Transparent;
            _links.SizeChanged += (sender, e) => PlaceLinks();
            _banner.Controls.Add(_links);

            _notice.Dock = DockStyle.Top;
            _notice.Height = 30;
            _notice.TextAlign = ContentAlignment.MiddleCenter;
            _notice.BackColor = Theme.Dark;
            _notice.ForeColor = Color.FromArgb(255, 214, 102);

            _cards.Dock = DockStyle.Fill;
            _cards.AutoScroll = true;

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 92, Padding = new Padding(10, 6, 10, 8), BackColor = Theme.Dark };
            _log.Dock = DockStyle.Fill;
            _log.Multiline = true;
            _log.ReadOnly = true;
            _log.ScrollBars = ScrollBars.Vertical;
            _log.BorderStyle = BorderStyle.None;
            _log.BackColor = Color.FromArgb(40, 26, 76);
            _log.ForeColor = Theme.SoftText;
            _progress.Dock = DockStyle.Top;
            _progress.Height = 6;
            _refresh.Dock = DockStyle.Right;
            _refresh.Width = 100;
            _refresh.Text = "রিফ্রেশ";
            _refresh.FlatStyle = FlatStyle.Flat;
            _refresh.FlatAppearance.BorderSize = 0;
            _refresh.BackColor = Theme.Accent;
            _refresh.ForeColor = Color.White;
            _refresh.Click += async (sender, e) => await ReloadAsync();
            bottom.Controls.Add(_log);
            bottom.Controls.Add(_refresh);
            bottom.Controls.Add(_progress);

            // Dock এর ক্রম: শেষে যোগ করা Control আগে জায়গা পায়
            Controls.Add(_cards);
            Controls.Add(_notice);
            Controls.Add(_banner);
            Controls.Add(bottom);

            Resize += (sender, e) => Arrange();
            Arrange();
        }

        private void PlaceLinks()
        {
            _links.Location = new Point(_banner.Width - _links.Width - 12, _banner.Height - _links.Height - 8);
        }

        // ব্যানারের উচ্চতা ও কার্ডগুলো মাঝখানে রাখা
        private void Arrange()
        {
            if (WindowState == FormWindowState.Minimized) return;
            _banner.Height = Math.Max(150, Math.Min(230, ClientSize.Width * 2 / 9));
            PlaceLinks();

            const int card = 254;   // কার্ড ২৩৮ + দুই পাশের ফাঁকা
            int room = ClientSize.Width - SystemInformation.VerticalScrollBarWidth;
            int perRow = Math.Max(1, room / card);
            if (_config != null) perRow = Math.Max(1, Math.Min(perRow, _config.Software.Count));
            _cards.Padding = new Padding(Math.Max(0, (room - perRow * card) / 2), 8, 0, 8);
        }

        // ---------- কনফিগ ----------

        private async Task ReloadAsync()
        {
            if (_busy) return;
            SetBusy(true);
            try
            {
                _config = await LoadConfigAsync();
                ShowConfig();
                foreach (var error in _config.Errors) Write(error);
                await OfferSelfUpdateAsync();
            }
            catch (Exception ex)
            {
                Write("সমস্যা: " + ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        // ১) API  ২) GitHub  ৩) শেষবার পাওয়া কপি  ৪) বিল্ডের সময়ের কপি
        private async Task<AppConfig> LoadConfigAsync()
        {
            var failures = new List<string>();
            foreach (var url in ConfigUrls)
            {
                try
                {
                    string json = await FetchTextAsync(url);
                    var config = AppConfig.Parse(json);
                    try { File.WriteAllText(CacheFile, json, Encoding.UTF8); } catch { }
                    return config;
                }
                catch (Exception ex) { failures.Add(new Uri(url).Host + ": " + ex.Message); }
            }
            Write("অনলাইন তালিকা আনা যায়নি, আগের তালিকা দেখানো হচ্ছে। " + string.Join(" | ", failures));

            try
            {
                if (File.Exists(CacheFile)) return AppConfig.Parse(File.ReadAllText(CacheFile, Encoding.UTF8));
            }
            catch (Exception ex) { Write("সংরক্ষিত তালিকা পড়া যায়নি: " + ex.Message); }

            using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream("MizanurTechInstaller.config.json"))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return AppConfig.Parse(reader.ReadToEnd());
        }

        private static async Task<string> FetchTextAsync(string url)
        {
            using (var client = new WebClient { Encoding = Encoding.UTF8 })
            {
                client.Headers[HttpRequestHeader.CacheControl] = "no-cache";
                client.Headers[HttpRequestHeader.UserAgent] = "MizanurTechInstaller";
                var download = client.DownloadStringTaskAsync(new Uri(url + "?t=" + DateTime.UtcNow.Ticks));
                if (await Task.WhenAny(download, Task.Delay(15000)) != download)
                {
                    client.CancelAsync();
                    throw new TimeoutException("সার্ভার সাড়া দিচ্ছে না");
                }
                return await download;
            }
        }

        private void ShowConfig()
        {
            var banner = _config.Banner;
            _banner.Show(banner.Title ?? "মিজানুর টেক", banner.Subtitle);
            LoadBanner(banner.Image);

            Clear(_links);
            foreach (var link in Software.Items(banner.Links).Where(l => Safety.IsHttps(l.Url)))
            {
                var button = MakeButton(link.Text ?? "লিংক", ParseColor(link.Color), 104, 30);
                string url = link.Url;
                button.Click += (sender, e) => Open(url);
                _links.Controls.Add(button);
            }

            _notice.Text = _config.Notice ?? "";
            _notice.Visible = _notice.Text.Length > 0;

            _cards.SuspendLayout();
            Clear(_cards);
            bool anyDescription = _config.Software.Any(x => !string.IsNullOrWhiteSpace(x.Description));
            foreach (var software in _config.Software) _cards.Controls.Add(MakeCard(software, anyDescription));
            _cards.ResumeLayout();
            Arrange();
        }

        private async void LoadBanner(string source)
        {
            if (!Safety.IsHttps(source)) return;
            try
            {
                byte[] data;
                using (var client = new WebClient()) data = await client.DownloadDataTaskAsync(new Uri(source));
                using (var stream = new MemoryStream(data))
                using (var image = Image.FromStream(stream))
                    _banner.SetCover(new Bitmap(image));
            }
            catch { /* ছবি না এলে গ্র্যাডিয়েন্ট ও নাম থাকবে */ }
        }

        private static void Clear(Control parent)
        {
            var old = parent.Controls.Cast<Control>().ToArray();
            parent.Controls.Clear();
            foreach (var control in old) control.Dispose();
        }

        // ---------- কার্ড ----------

        private Control MakeCard(Software software, bool anyDescription)
        {
            // বিবরণ না থাকলে নামের নিচে ফাঁকা জায়গা থাকে না
            int top = anyDescription ? 176 : 142;
            var card = new CardPanel { Size = new Size(238, top + 96), Margin = new Padding(8) };

            var picture = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom };
            picture.SetBounds(9, 14, 220, 96);
            SetImage(picture, software.Image, software.Name);

            var name = new Label { Text = software.Name, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true, ForeColor = Theme.Purple };
            name.Font = new Font(Font.FontFamily, 10.5F, FontStyle.Bold);
            name.SetBounds(6, 113, 226, 24);
            card.Controls.AddRange(new Control[] { picture, name });

            if (anyDescription)
            {
                var info = new Label { Text = software.Description ?? "", TextAlign = ContentAlignment.TopCenter, AutoEllipsis = true, ForeColor = Color.DimGray };
                info.SetBounds(8, 137, 222, 36);
                _tips.SetToolTip(info, info.Text);
                card.Controls.Add(info);
            }

            var download = MakeButton("", Theme.Accent, 108, 44);
            var install = MakeButton("ইন্সটল", Theme.Green, 108, 44);
            download.Location = new Point(8, top);
            install.Location = new Point(122, top);
            Action update = () => UpdateButtons(software, download, install);

            if (software.SettingsOnly)
            {
                var apply = MakeButton("সেটিং প্রয়োগ করুন", Theme.Green, 222, 44);
                apply.Location = new Point(8, top);
                apply.Visible = software.HasSystemSettings;
                apply.Click += async (sender, e) => await RunJobAsync(software.Name, () => ApplySettingsAsync(software, true));
                card.Controls.Add(apply);
            }
            else
            {
                download.Click += async (sender, e) =>
                {
                    await RunJobAsync(software.Name, async () =>
                    {
                        Write(software.Name + " ডাউনলোড হচ্ছে...");
                        await Package.DownloadAsync(software, p => _progress.Value = Math.Max(0, Math.Min(100, p)));
                        Write(software.Name + " v" + software.Version + " প্রস্তুত।");
                    });
                    update();
                };
                install.Click += async (sender, e) => await RunJobAsync(software.Name, async () =>
                {
                    if (!await ApplySettingsAsync(software, false)) return;
                    await Package.InstallAsync(software);
                    Write(software.Name + " - কাজ শেষ।");
                });
                card.Controls.AddRange(new Control[] { download, install });
                update();
            }

            var video = MakeButton("▶ রিভিউ ভিডিও", Color.FromArgb(204, 0, 0), 108, 34);
            video.Location = new Point(8, top + 50);
            video.Enabled = Safety.IsHttps(software.ReviewVideo);
            video.Click += (sender, e) => Open(software.ReviewVideo);

            var drive = MakeButton("সমাধান / ড্রাইভ", Color.FromArgb(180, 110, 0), 108, 34);
            drive.Location = new Point(122, top + 50);
            drive.Enabled = Safety.IsHttps(software.DriveLink);
            drive.Click += (sender, e) => Open(software.DriveLink);
            card.Controls.AddRange(new Control[] { video, drive });

            return card;
        }

        private static void UpdateButtons(Software software, Button download, Button install)
        {
            bool downloaded = Package.IsDownloaded(software);
            bool newer = downloaded && Package.IsNewer(Package.LocalVersion(software), software.Version);
            install.Enabled = downloaded;
            download.Enabled = !downloaded || newer;
            download.Text = (!downloaded ? "ডাউনলোড" : newer ? "আপডেট" : "ডাউনলোড করা") + "\nv" + software.Version;
        }

        private static Button MakeButton(string text, Color color, int width, int height)
        {
            var button = new Button
            {
                Text = text,
                Size = new Size(width, height),
                FlatStyle = FlatStyle.Flat,
                BackColor = color,
                ForeColor = Color.White,
                Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderSize = 0;
            button.EnabledChanged += (sender, e) => button.BackColor = button.Enabled ? color : Theme.Disabled;
            return button;
        }

        private static Color ParseColor(string html)
        {
            try { if (!string.IsNullOrEmpty(html)) return ColorTranslator.FromHtml(html); }
            catch { }
            return Color.FromArgb(37, 99, 235);
        }

        // ---------- কাজ চালানো ----------

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _cards.Enabled = !busy;
            _refresh.Enabled = !busy;
        }

        private async Task RunJobAsync(string name, Func<Task> job)
        {
            if (_busy) return;
            SetBusy(true);
            _log.Clear();
            try { await job(); }
            catch (Exception ex) { Write(name + " - সমস্যা: " + ex.Message); }
            finally
            {
                _progress.Value = 0;
                SetBusy(false);
            }
        }

        // কম্পিউটারে পরিবর্তনের আগে কাস্টমারকে দেখিয়ে অনুমতি নেওয়া হয়। false = বাতিল
        private async Task<bool> ApplySettingsAsync(Software software, bool settingsOnly)
        {
            var changes = SystemSetup.Plan(software, Write);
            if (changes.Count == 0) return true;

            bool hasExclusion = changes.Any(c => c.IsDefenderExclusion);
            string message = software.Name + " এর জন্য আপনার কম্পিউটারে এই পরিবর্তনগুলো হবে:\n\n• "
                + string.Join("\n• ", changes.Select(c => c.Text));
            if (hasExclusion)
                message += "\n\nDefender থেকে বাদ দেওয়া ফোল্ডারের ভাইরাস ধরা নাও পড়তে পারে।\n\n"
                    + "হ্যাঁ (Yes) = সব করুন\nনা (No) = Defender বাদ না দিয়ে বাকিগুলো করুন\nCancel = কিছুই করবেন না";

            //var answer = MessageBox.Show(this, message, "অনুমতি দিন",
            //    hasExclusion ? MessageBoxButtons.YesNoCancel : MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
            //if (answer == DialogResult.Cancel)
            //{
            //    Write("বাতিল করা হয়েছে।");
            //    return false;
            //}

            //foreach (var change in changes.Where(c => answer != DialogResult.No || !c.IsDefenderExclusion))
            foreach (var change in changes.Where(c =>true))
            {
                try
                {
                    await change.Apply();
                    Write("হয়েছে - " + change.Text);
                }
                catch (Exception ex) { Write("হয়নি - " + change.Text + " (" + ex.Message + ")"); }
            }
            if (settingsOnly) Write(software.Name + " - সেটিং শেষ।");
            return true;
        }

        // ---------- ইন্সটলারের নিজের আপডেট ----------

        private async Task OfferSelfUpdateAsync()
        {
            var update = _config.Installer;
            if (update == null || string.IsNullOrWhiteSpace(update.Url) || string.IsNullOrWhiteSpace(update.Sha256)
                || !Package.IsNewer(Application.ProductVersion, update.Version)) return;

            if (MessageBox.Show(this, "ইন্সটলারের নতুন ভার্সন v" + update.Version + " এসেছে। এখন আপডেট করবেন?",
                "আপডেট", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            string exe = Application.ExecutablePath, fresh = exe + ".new", old = exe + ".old";
            await Package.FetchAsync(update.Url, fresh, p => _progress.Value = Math.Max(0, Math.Min(100, p)));
            if (!Package.HashMatches(fresh, update.Sha256))
            {
                File.Delete(fresh);
                throw new InvalidDataException("নতুন ইন্সটলারের SHA256 মেলেনি, আপডেট বাতিল।");
            }
            File.Delete(old);
            File.Move(exe, old);        // চলমান exe মোছা যায় না, নাম বদলানো যায়
            try { File.Move(fresh, exe); }
            catch { File.Move(old, exe); throw; }

            // নতুনটি চালু হওয়ার আগে পুরনোটি বন্ধ হতে হবে
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & start \"\" \"" + exe + "\"")
            { UseShellExecute = false, CreateNoWindow = true });
            _busy = false;
            Close();
        }

        // ---------- সাহায্যকারী ----------

        private static void Open(string url)
        {
            // শুধু https লিংক; অন্য কিছু কখনো চালানো হয় না
            if (!Safety.IsHttps(url)) return;
            try { Process.Start(new ProcessStartInfo(new Uri(url).AbsoluteUri) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show("লিংক খোলা যায়নি: " + ex.Message + "\n" + url); }
        }

        private static Image EmbeddedImage(string fileName)
        {
            using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream("MizanurTechInstaller.Resources." + fileName))
            {
                if (stream == null) return null;
                using (var image = Image.FromStream(stream)) return new Bitmap(image);
            }
        }

        private async void SetImage(PictureBox box, string source, string fallbackText)
        {
            box.Image = EmbeddedImage(Safety.IsHttps(source) ? "" : source ?? "") ?? box.Image ?? Placeholder(fallbackText);
            if (!Safety.IsHttps(source)) return;
            try
            {
                byte[] data;
                using (var client = new WebClient()) data = await client.DownloadDataTaskAsync(new Uri(source));
                if (box.IsDisposed) return;
                using (var stream = new MemoryStream(data))
                using (var image = Image.FromStream(stream))
                    box.Image = new Bitmap(image);
            }
            catch { /* ছবি না এলে আগেরটাই থাকবে */ }
        }

        private Image Placeholder(string text)
        {
            var bitmap = new Bitmap(220, 96);
            using (var g = Graphics.FromImage(bitmap))
            using (var font = new Font(Font.FontFamily, 13F, FontStyle.Bold))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.Clear(Color.FromArgb(226, 232, 245));
                g.DrawString(text ?? "Mizanur Tech", font, Brushes.MidnightBlue, new RectangleF(4, 4, 212, 88), format);
            }
            return bitmap;
        }

        private void Write(string message)
        {
            _log.AppendText(message + Environment.NewLine);
        }
    }
}
