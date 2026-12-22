using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using MizanurTechInstaller;

namespace MizanurTechPublisher
{
    public class MainForm : Form
    {
        private Settings _settings = Settings.Load();
        private GitHub _github;
        private AppConfig _config;
        private string _sha;
        private bool _dirty, _busy, _filling;
        private Software _current;

        private readonly ListBox _list = new ListBox();
        private readonly TabControl _tabs = new TabControl();
        private readonly TextBox _log = new TextBox();
        private readonly ProgressBar _progress = new ProgressBar();
        private readonly Panel _body = new Panel();
        private readonly ToolStrip _tools = new ToolStrip();

        private TextBox _name, _description, _image, _version, _url, _sha256, _exe, _installDir, _arguments, _video, _drive;
        private TextBox _exclusions, _restore, _oldRules;
        private TextBox _title, _subtitle, _logo, _notice;
        private ComboBox _type;
        private CheckBox _enabled, _launch;
        private DataGridView _ports, _programs, _links;

        public MainForm()
        {
            Text = "Mizanur Tech Publisher";
            Font = new Font("Nirmala UI", 9.5F);
            ClientSize = new Size(940, 680);
            MinimumSize = new Size(820, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BuildLayout();
            Load += async (s, e) => await ReloadAsync();
            FormClosing += (s, e) =>
            {
                if (_busy) { e.Cancel = true; Write("কাজ চলছে, শেষ হলে বন্ধ করুন।"); }
                else if (_dirty && !Ask("প্রকাশ না করা পরিবর্তন আছে। তবুও বন্ধ করবেন?")) e.Cancel = true;
            };
        }

        // ---------- বিন্যাস ----------

        private void BuildLayout()
        {
            _tools.GripStyle = ToolStripGripStyle.Hidden;
            _tools.Padding = new Padding(6, 4, 6, 4);
            AddTool("✔ সব পরিবর্তন প্রকাশ করুন", async () => await PublishConfigAsync());
            AddTool("⟳ রিফ্রেশ", async () => { if (!_dirty || Ask("প্রকাশ না করা পরিবর্তন বাদ যাবে। চালাবেন?")) await ReloadAsync(); });
            AddTool("⬆ ইন্সটলারের নতুন ভার্সন", async () => await PublishInstallerAsync());
            AddTool("⚙ GitHub সেটিং", async () => { if (Settings.Edit(this, _settings)) await ReloadAsync(); });

            var left = new Panel { Dock = DockStyle.Left, Width = 230, Padding = new Padding(8) };
            _list.Dock = DockStyle.Fill;
            _list.IntegralHeight = false;
            _list.SelectedIndexChanged += (s, e) => { if (!_filling) Select(_list.SelectedIndex); };
            var listButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 76 };
            listButtons.Controls.Add(Button("+ নতুন সফটওয়্যার", 208, AddSoftware));
            listButtons.Controls.Add(Button("↑", 44, () => MoveSoftware(-1)));
            listButtons.Controls.Add(Button("↓", 44, () => MoveSoftware(1)));
            listButtons.Controls.Add(Button("মুছুন", 108, RemoveSoftware));
            left.Controls.Add(_list);
            left.Controls.Add(listButtons);

            _tabs.Dock = DockStyle.Fill;
            var main = Page("সফটওয়্যার");
            _name = Field(main, "নাম");
            _description = Field(main, "বিবরণ");
            _type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
            _type.Items.AddRange(new object[] { "msi", "exe", "zip", "settings" });
            _type.SelectedIndexChanged += (s, e) => Changed();
            Row(main, "ধরন", _type);
            _enabled = Tick(main, "কাস্টমার দেখতে পাবে");

            var upload = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            upload.Controls.Add(Button("⬆ ফাইল আপলোড (exe / msi / zip)", 250, async () => await PublishFileAsync(false)));
            upload.Controls.Add(Button("⬆ পুরো ফোল্ডার আপলোড", 190, async () => await PublishFileAsync(true)));
            Row(main, "নতুন ভার্সন", upload);
            _version = Field(main, "ভার্সন");
            _url = Field(main, "ডাউনলোড লিংক");
            _sha256 = Field(main, "sha256");
            _version.ReadOnly = _url.ReadOnly = _sha256.ReadOnly = true;   // আপলোডে নিজে বসে
            _exe = Field(main, "exe এর নাম");
            _installDir = Field(main, "ইন্সটল ফোল্ডার");
            _arguments = Field(main, "প্যারামিটার");
            _launch = Tick(main, "ইন্সটলের পর চালু হবে");
            _video = Field(main, "রিভিউ ভিডিও");
            _drive = Field(main, "Google Drive");
            _image = Field(main, "ছবি");
            Row(main, "", Button("ছবি আপলোড", 130, async () => await UploadImageAsync(_image)));

            var network = Page("পোর্ট ও ফায়ারওয়াল");
            _ports = Grid(network, "পোর্ট (scope: localsubnet = নিজের নেটওয়ার্ক, any = সব)", 190,
                Column("Port", "পোর্ট"), Combo("Protocol", "Protocol", "TCP", "UDP"), Combo("Scope", "scope", "localsubnet", "any"),
                Column("RuleName", "Rule এর নাম"), new DataGridViewCheckBoxColumn { Name = "UrlReservation", HeaderText = "URL reserve" },
                Column("UrlPath", "urlPath"));
            _programs = Grid(network, "ফায়ারওয়াল অনুমতি পাবে (যেমন {installDir}\\App.exe)", 190,
                Column("Path", "exe এর পথ"), Combo("Direction", "দিক", "in", "out", "both"), Combo("Scope", "scope", "localsubnet", "any"),
                Column("RuleName", "Rule এর নাম"));
            _oldRules = Area(network, "মুছে ফেলার rule (প্রতি লাইনে একটি)", 70);

            var defender = Page("Defender");
            _exclusions = Area(defender, "স্ক্যান থেকে বাদ যাবে (প্রতি লাইনে একটি ফোল্ডার, যেমন {installDir})", 180);
            _restore = Area(defender, "আবার স্ক্যানে ফিরবে", 90);

            var banner = Page("ব্যানার ও নোটিশ");
            _title = Field(banner, "শিরোনাম");
            _subtitle = Field(banner, "ছোট লেখা");
            _notice = Field(banner, "নোটিশ");
            _logo = Field(banner, "ব্যানার ছবি (1640x360)");
            Row(banner, "", Button("ব্যানার আপলোড", 130, async () => await UploadImageAsync(_logo)));
            _links = Grid(banner, "YouTube, Facebook ইত্যাদি বাটন", 220, Column("Text", "লেখা"), Column("Url", "https লিংক"), Column("Color", "রং"));

            _body.Dock = DockStyle.Fill;
            _body.Controls.Add(_tabs);
            _body.Controls.Add(left);

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 110, Padding = new Padding(8, 2, 8, 8) };
            _log.Dock = DockStyle.Fill;
            _log.Multiline = true;
            _log.ReadOnly = true;
            _log.ScrollBars = ScrollBars.Vertical;
            _progress.Dock = DockStyle.Top;
            _progress.Height = 10;
            bottom.Controls.Add(_log);
            bottom.Controls.Add(_progress);

            Controls.Add(_body);
            Controls.Add(bottom);
            Controls.Add(_tools);
            _body.Enabled = false;
        }

        private void AddTool(string text, Action action)
        {
            var item = new ToolStripButton(text) { DisplayStyle = ToolStripItemDisplayStyle.Text, Margin = new Padding(0, 0, 14, 0) };
            item.Click += (s, e) => action();
            _tools.Items.Add(item);
        }

        private static Button Button(string text, int width, Action action)
        {
            var button = new Button { Text = text, Width = width, Height = 30 };
            button.Click += (s, e) => action();
            return button;
        }

        private TableLayoutPanel Page(string title)
        {
            var page = new TabPage(title) { UseVisualStyleBackColor = true };
            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, Padding = new Padding(10) };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            page.Controls.Add(table);
            _tabs.TabPages.Add(page);
            return table;
        }

        private static void Row(TableLayoutPanel table, string label, Control control)
        {
            int row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new Padding(3, 8, 3, 0) }, 0, row);
            table.Controls.Add(control, 1, row);
        }

        private TextBox Field(TableLayoutPanel table, string label)
        {
            var box = new TextBox { Dock = DockStyle.Top };
            box.TextChanged += (s, e) => Changed();
            Row(table, label, box);
            return box;
        }

        private CheckBox Tick(TableLayoutPanel table, string text)
        {
            var box = new CheckBox { Text = text, AutoSize = true };
            box.CheckedChanged += (s, e) => Changed();
            Row(table, "", box);
            return box;
        }

        private static void Wide(TableLayoutPanel table, Control control)
        {
            int row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(control, 0, row);
            table.SetColumnSpan(control, 2);
        }

        private TextBox Area(TableLayoutPanel table, string label, int height)
        {
            Wide(table, new Label { Text = label, AutoSize = true, Margin = new Padding(3, 8, 3, 2) });
            var box = new TextBox { Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Top, Height = height };
            box.TextChanged += (s, e) => Changed();
            Wide(table, box);
            return box;
        }

        private DataGridView Grid(TableLayoutPanel table, string label, int height, params DataGridViewColumn[] columns)
        {
            Wide(table, new Label { Text = label, AutoSize = true, Margin = new Padding(3, 8, 3, 2) });
            var grid = new DataGridView { Dock = DockStyle.Top, Height = height, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = Color.White, RowHeadersWidth = 28 };
            grid.Columns.AddRange(columns);
            grid.CellValueChanged += (s, e) => Changed();
            grid.UserDeletedRow += (s, e) => Changed();
            grid.DataError += (s, e) => e.ThrowException = false;
            grid.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (grid.IsCurrentCellDirty && !(grid.CurrentCell is DataGridViewTextBoxCell))
                    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            Wide(table, grid);
            return grid;
        }

        private static DataGridViewColumn Column(string name, string header)
        {
            return new DataGridViewTextBoxColumn { Name = name, HeaderText = header };
        }

        private static DataGridViewColumn Combo(string name, string header, params string[] items)
        {
            var column = new DataGridViewComboBoxColumn { Name = name, HeaderText = header };
            column.Items.AddRange(items);
            return column;
        }

        // ---------- ফর্ম <-> ডাটা ----------

        private void Changed()
        {
            if (!_filling && _config != null) _dirty = true;
        }

        private static string Text_(DataGridViewRow row, string column, string fallback = "")
        {
            var value = Convert.ToString(row.Cells[column].Value).Trim();
            return value.Length == 0 ? fallback : value;
        }

        private static string Optional(TextBox box) { return box.Text.Trim().Length == 0 ? null : box.Text.Trim(); }

        private static List<string> Lines(TextBox box)
        {
            return box.Text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        }

        private static IEnumerable<DataGridViewRow> Rows(DataGridView grid)
        {
            grid.EndEdit();
            return grid.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow);
        }

        private void Store()
        {
            if (_config == null) return;
            var banner = _config.Banner;
            banner.Title = Optional(_title);
            banner.Subtitle = Optional(_subtitle);
            banner.Image = Optional(_logo);
            _config.Notice = _notice.Text.Trim();
            banner.Links = Rows(_links).Select(r => new LinkConfig { Text = Text_(r, "Text"), Url = Text_(r, "Url"), Color = Text_(r, "Color") }).ToList();

            var s = _current;
            if (s == null) return;
            s.Name = _name.Text.Trim();
            s.Description = Optional(_description);
            s.Type = (string)_type.SelectedItem;
            s.Enabled = _enabled.Checked;
            s.ExeName = Optional(_exe);
            s.InstallDir = Optional(_installDir);
            s.Arguments = Optional(_arguments);
            s.LaunchAfterInstall = _launch.Checked;
            s.ReviewVideo = Optional(_video);
            s.DriveLink = Optional(_drive);
            s.Image = Optional(_image);
            s.Ports = Rows(_ports).Select(r =>
            {
                int port;
                int.TryParse(Text_(r, "Port"), out port);    // ভুল হলে 0, প্রকাশের আগে ধরা পড়বে
                return new PortConfig { Port = port, Protocol = Text_(r, "Protocol", "TCP"), Scope = Text_(r, "Scope", "localsubnet"),
                    RuleName = Text_(r, "RuleName", null), UrlPath = Text_(r, "UrlPath"),
                    UrlReservation = true.Equals(r.Cells["UrlReservation"].Value) };
            }).ToList();
            s.FirewallPrograms = Rows(_programs).Select(r => new ProgramRule { Path = Text_(r, "Path"),
                Direction = Text_(r, "Direction", "in"), Scope = Text_(r, "Scope", "localsubnet"), RuleName = Text_(r, "RuleName", null) }).ToList();
            s.DefenderExclusions = Lines(_exclusions);
            s.RemoveDefenderExclusions = Lines(_restore);
            s.RemoveFirewallRules = Lines(_oldRules);
        }

        private void ShowSoftware(Software s)
        {
            _filling = true;
            _current = s;
            var v = s ?? new Software();
            _name.Text = v.Name; _description.Text = v.Description; _type.SelectedItem = v.Kind; _enabled.Checked = v.Enabled;
            _version.Text = v.Version; _url.Text = v.Url; _sha256.Text = v.Sha256; _exe.Text = v.ExeName;
            _installDir.Text = v.InstallDir; _arguments.Text = v.Arguments; _launch.Checked = v.LaunchAfterInstall;
            _video.Text = v.ReviewVideo; _drive.Text = v.DriveLink; _image.Text = v.Image;
            _ports.Rows.Clear();
            foreach (var p in Software.Items(v.Ports))
                _ports.Rows.Add(p.Port.ToString(), (p.Protocol ?? "TCP").ToUpperInvariant(), (p.Scope ?? "localsubnet").ToLowerInvariant(), p.RuleName, p.UrlReservation, p.UrlPath);
            _programs.Rows.Clear();
            foreach (var p in Software.Items(v.FirewallPrograms))
                _programs.Rows.Add(p.Path, (p.Direction ?? "in").ToLowerInvariant(), (p.Scope ?? "localsubnet").ToLowerInvariant(), p.RuleName);
            _exclusions.Lines = Software.Items(v.DefenderExclusions).ToArray();
            _restore.Lines = Software.Items(v.RemoveDefenderExclusions).ToArray();
            _oldRules.Lines = Software.Items(v.RemoveFirewallRules).ToArray();
            for (int i = 0; i < 3; i++) _tabs.TabPages[i].Enabled = s != null;
            _filling = false;
        }

        private void ShowBanner()
        {
            _filling = true;
            _title.Text = _config.Banner.Title; _subtitle.Text = _config.Banner.Subtitle;
            _logo.Text = _config.Banner.Image; _notice.Text = _config.Notice;
            _links.Rows.Clear();
            foreach (var l in Software.Items(_config.Banner.Links)) _links.Rows.Add(l.Text, l.Url, l.Color);
            _filling = false;
        }

        private void FillList(int select)
        {
            _filling = true;
            _list.Items.Clear();
            foreach (var s in _config.Software) _list.Items.Add(s.Name + (s.Version == null ? "" : "  v" + s.Version) + (s.Enabled ? "" : "  (লুকানো)"));
            select = Math.Min(select, _list.Items.Count - 1);
            _list.SelectedIndex = select;
            _filling = false;
            ShowSoftware(select < 0 ? null : _config.Software[select]);
        }

        private void Select(int index)
        {
            Store();
            if (index < 0 || index >= _config.Software.Count) return;
            FillList(index);
        }

        private void AddSoftware()
        {
            Store();
            int n = 1;
            string name = "New Software";
            while (_config.Software.Any(s => s.Name == name)) name = "New Software " + ++n;
            // ফাইল আপলোড না হওয়া পর্যন্ত কাস্টমারের কাছে লুকানো
            _config.Software.Add(new Software { Name = name, Type = "msi", Enabled = false, DefenderExclusions = new List<string>() });
            _dirty = true;
            FillList(_config.Software.Count - 1);
            _tabs.SelectedIndex = 0;
            _name.Focus();
        }

        private void RemoveSoftware()
        {
            if (_current == null || !Ask("'" + _current.Name + "' তালিকা থেকে মুছবেন?")) return;
            Store();
            _config.Software.Remove(_current);
            _current = null;
            _dirty = true;
            FillList(0);
        }

        private void MoveSoftware(int by)
        {
            Store();
            int i = _config.Software.IndexOf(_current), j = i + by;
            if (i < 0 || j < 0 || j >= _config.Software.Count) return;
            _config.Software[i] = _config.Software[j];
            _config.Software[j] = _current;
            _dirty = true;
            FillList(j);
        }

        // ---------- GitHub এর কাজ ----------

        private async Task RunAsync(Func<Task> job)
        {
            if (_busy) return;
            _busy = true;
            _body.Enabled = _tools.Enabled = false;
            try { await job(); }
            catch (Exception ex) { Write("সমস্যা: " + ex.Message); MessageBox.Show(this, ex.Message, "সমস্যা", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally
            {
                _busy = false;
                _progress.Value = 0;
                _tools.Enabled = true;
                _body.Enabled = _config != null;
            }
        }

        private Task ReloadAsync()
        {
            return RunAsync(async () =>
            {
                _config = null;
                _current = null;
                _dirty = false;
                if (_settings.Token.Length == 0)
                {
                    Write("প্রথমে \"GitHub সেটিং\" এ টোকেন দিন।");
                    return;
                }
                _github = new GitHub(_settings.Token, _settings.Owner, _settings.Repo, _settings.Branch);
                Write("GitHub থেকে তালিকা আনা হচ্ছে...");
                string sha = null;
                string json = await Task.Run(() => { _github.Check(); return _github.ReadFile("config.json", out sha); });
                if (json == null)
                {
                    using (var stream = typeof(MainForm).Assembly.GetManifestResourceStream("MizanurTechPublisher.default.json"))
                    using (var reader = new StreamReader(stream, Encoding.UTF8)) json = reader.ReadToEnd();
                    Write("GitHub এ এখনো config.json নেই। দেখে নিয়ে \"প্রকাশ করুন\" চাপুন।");
                }
                _sha = sha;
                var config = ConfigFile.Read(json);
                _config = config;
                ShowBanner();
                FillList(0);
                _dirty = sha == null;
                Write("প্রস্তুত।");
            });
        }

        private bool Valid()
        {
            var errors = ConfigFile.Check(_config);
            if (errors.Count == 0) return true;
            MessageBox.Show(this, "আগে এগুলো ঠিক করুন:\n\n• " + string.Join("\n• ", errors), "প্রকাশ হয়নি", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private async Task SaveAsync()
        {
            byte[] data = new UTF8Encoding(false).GetBytes(ConfigFile.Write(_config));
            _sha = await Task.Run(() => _github.WriteFile("config.json", data, _sha, "Publisher থেকে আপডেট"));
            _dirty = false;
            Write("প্রকাশ হয়েছে। ১-৫ মিনিটের মধ্যে কাস্টমারের ইন্সটলারে দেখাবে।");
        }

        private async Task PublishConfigAsync()
        {
            if (_config == null) return;
            await RunAsync(async () =>
            {
                Store();
                if (Valid()) await SaveAsync();
                FillList(Math.Max(0, _list.SelectedIndex));
            });
        }

        private async Task PublishFileAsync(bool folder)
        {
            Store();
            var software = _current;
            if (software == null) return;
            string source, type;
            try { Safety.FileName(software.Name); }
            catch (Exception) { MessageBox.Show(this, "আগে সফটওয়্যারের সঠিক নাম দিন।"); return; }

            if (folder)
            {
                using (var dialog = new FolderBrowserDialog { Description = "প্রোগ্রামের ফোল্ডার বাছুন (যেমন bin\\Release)" })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    source = dialog.SelectedPath;
                }
                type = "zip";
                if (!File.Exists(Path.Combine(source, software.MainExe)))
                {
                    MessageBox.Show(this, "ফোল্ডারে '" + software.MainExe + "' নেই। \"exe এর নাম\" ঘরে মূল প্রোগ্রামের নাম লিখুন।");
                    return;
                }
            }
            else
            {
                using (var dialog = new OpenFileDialog { Filter = "সফটওয়্যার (*.exe;*.msi;*.zip)|*.exe;*.msi;*.zip" })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    source = dialog.FileName;
                }
                type = Path.GetExtension(source).TrimStart('.').ToLowerInvariant();
                if (type != "exe" && type != "msi" && type != "zip") return;
                if (type == "exe")
                {
                    var answer = MessageBox.Show(this, Path.GetFileName(source) + "\n\nএটি কি ইন্সটলার (Setup) ফাইল?\n\n"
                        + "হ্যাঁ = Setup ফাইল, কাস্টমারের কম্পিউটারে চালু হবে\n"
                        + "না = এটিই মূল প্রোগ্রাম, Program Files এ কপি হয়ে ডেস্কটপে শর্টকাট হবে",
                        "exe এর ধরন", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                    if (answer == DialogResult.Cancel) return;
                    if (answer == DialogResult.No)
                    {
                        type = "zip";
                        software.ExeName = Path.GetFileName(source);
                        _filling = true; _exe.Text = software.ExeName; _filling = false;
                    }
                }
            }

            string version = AskVersion(software, Releases.SuggestVersion(folder ? Path.Combine(source, software.MainExe) : source, software.Version));
            if (version == null) return;

            await RunAsync(async () =>
            {
                // আপলোডের আগেই বাকি ভুল ধরা, যাতে বড় ফাইল বৃথা না যায়
                string oldUrl = software.Url, oldVersion = software.Version, oldType = software.Type;
                bool wasEnabled = software.Enabled;
                software.Url = "https://pending"; software.Version = version; software.Type = type; software.Enabled = true;
                bool ok = Valid();
                software.Url = oldUrl; software.Version = oldVersion; software.Type = oldType;
                if (!ok) { software.Enabled = wasEnabled; return; }

                string file = source, temporary = null;
                try
                {
                    if (type == "zip" && !source.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        Write("zip বানানো হচ্ছে...");
                        file = temporary = await Task.Run(() => Releases.Zip(source, software.Name));
                    }
                    Write("আপলোড হচ্ছে (" + new FileInfo(file).Length / 1048576 + " MB)...");
                    var progress = new Progress<int>(p => { if (_busy) _progress.Value = p; });
                    await Task.Run(() => Releases.Publish(_github, software, file, type, version, ((IProgress<int>)progress).Report));
                    Write("আপলোড শেষ।");
                    _dirty = true;
                    ShowSoftware(software);
                    await SaveAsync();
                    FillList(_config.Software.IndexOf(software));
                }
                catch
                {
                    if (software.Url == oldUrl) software.Enabled = wasEnabled;
                    throw;
                }
                finally
                {
                    if (temporary != null) Directory.Delete(Path.GetDirectoryName(temporary), true);
                }
            });
        }

        private string AskVersion(Software software, string suggestion)
        {
            using (var form = new Form { Text = software.Name, ClientSize = new Size(380, 150), Font = Font,
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false })
            {
                var label = new Label { Text = "নতুন ভার্সন (আগেরটি: " + (software.Version ?? "নেই") + ")", Location = new Point(14, 14), Width = 350 };
                var box = new TextBox { Text = suggestion, Location = new Point(14, 42), Width = 350 };
                var ok = new Button { Text = "আপলোড ও প্রকাশ", DialogResult = DialogResult.OK, Location = new Point(134, 96), Size = new Size(130, 34) };
                var cancel = new Button { Text = "বাতিল", DialogResult = DialogResult.Cancel, Location = new Point(274, 96), Size = new Size(90, 34) };
                form.Controls.AddRange(new Control[] { label, box, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                if (form.ShowDialog(this) != DialogResult.OK) return null;
                string version = box.Text.Trim();
                if (software.Version != null && !Package.IsNewer(software.Version, version)
                    && !Ask("এই ভার্সন আগেরটির চেয়ে নতুন নয়, কাস্টমার \"আপডেট\" দেখবে না। তবুও চালাবেন?")) return null;
                return version;
            }
        }

        private async Task PublishInstallerAsync()
        {
            if (_config == null) return;
            string file;
            using (var dialog = new OpenFileDialog { Title = "নতুন বিল্ড করা ইন্সটলার exe বাছুন", Filter = "Installer (*.exe)|*.exe" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                file = dialog.FileName;
            }
            var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(file);
            if (info.ProductName != "Mizanur Tech Software Installer")
            {
                MessageBox.Show(this, "এটি Mizanur Tech ইন্সটলার নয়।");
                return;
            }
            string version = info.ProductVersion;
            if (!Ask("ইন্সটলার v" + version + " প্রকাশ করবেন? সব কাস্টমার আপডেটের প্রস্তাব পাবে।")) return;

            await RunAsync(async () =>
            {
                Store();
                if (!Valid()) return;
                var progress = new Progress<int>(p => { if (_busy) _progress.Value = p; });
                Write("ইন্সটলার আপলোড হচ্ছে...");
                // স্থায়ী লিংক: .bat ফাইল এখান থেকেই নামায়
                await Task.Run(() => _github.Upload("installer", "Mizanur.Tech.Software.Installer.exe",
                    file, ((IProgress<int>)progress).Report));
                string url = await Task.Run(() => _github.Upload("installer-v" + version, "MizanurTechInstaller-" + version + ".exe",
                    file, ((IProgress<int>)progress).Report));
                _config.Installer = new UpdateConfig { Version = version, Url = url, Sha256 = Releases.Sha256(file) };
                await SaveAsync();
            });
        }

        private async Task UploadImageAsync(TextBox target)
        {
            string file;
            using (var dialog = new OpenFileDialog { Filter = "ছবি (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                file = dialog.FileName;
            }
            if (new FileInfo(file).Length > 900 * 1024) { MessageBox.Show(this, "ছবিটি 900 KB এর ছোট হতে হবে।"); return; }

            await RunAsync(async () =>
            {
                string path = "images/" + DateTime.UtcNow.Ticks + Path.GetExtension(file).ToLowerInvariant();
                await Task.Run(() => _github.WriteFile(path, File.ReadAllBytes(file), null, "ছবি আপলোড"));
                target.Text = _github.RawUrl(path);
                Write("ছবি আপলোড হয়েছে। কাস্টমারকে দেখাতে \"প্রকাশ করুন\" চাপুন।");
            });
        }

        private bool Ask(string question)
        {
            return MessageBox.Show(this, question, "Mizanur Tech Publisher", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        private void Write(string message) { _log.AppendText(message + Environment.NewLine); }
    }
}
