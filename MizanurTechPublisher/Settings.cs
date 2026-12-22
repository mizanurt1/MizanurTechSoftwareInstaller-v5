using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace MizanurTechPublisher
{
    public class Settings
    {
        public string Owner { get; set; }
        public string Repo { get; set; }
        public string Branch { get; set; }
        public string ProtectedToken { get; set; }

        public Settings() { Owner = "mizanurt1"; Repo = "mizan-software"; Branch = "main"; }

        private static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MizanurTechPublisher", "settings.json"); }
        }

        // টোকেন Windows এর DPAPI দিয়ে তালাবদ্ধ: শুধু এই কম্পিউটারের এই ইউজার খুলতে পারে
        [ScriptIgnore]
        public string Token
        {
            get
            {
                try
                {
                    return string.IsNullOrEmpty(ProtectedToken) ? "" : Encoding.UTF8.GetString(
                        ProtectedData.Unprotect(Convert.FromBase64String(ProtectedToken), null, DataProtectionScope.CurrentUser));
                }
                catch (CryptographicException) { return ""; }
            }
            set
            {
                ProtectedToken = Convert.ToBase64String(
                    ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
            }
        }

        public static Settings Load()
        {
            try { return new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(FilePath)); }
            catch (IOException) { return new Settings(); }
            catch (ArgumentException) { return new Settings(); }
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(this));
        }

        public static bool Edit(IWin32Window owner, Settings settings)
        {
            using (var form = new Form { Text = "GitHub সেটিং (একবারই দিতে হবে)", ClientSize = new Size(440, 215),
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false, MinimizeBox = false, Font = new Font("Nirmala UI", 9.5F) })
            {
                var labels = new[] { "Owner", "Repo", "Branch", "Token" };
                var boxes = new TextBox[4];
                var values = new[] { settings.Owner, settings.Repo, settings.Branch, settings.Token };
                for (int i = 0; i < 4; i++)
                {
                    form.Controls.Add(new Label { Text = labels[i], Location = new Point(14, 18 + i * 36), Width = 70 });
                    boxes[i] = new TextBox { Location = new Point(90, 14 + i * 36), Width = 334, Text = values[i] };
                    form.Controls.Add(boxes[i]);
                }
                boxes[3].UseSystemPasswordChar = true;
                var ok = new Button { Text = "সংরক্ষণ", DialogResult = DialogResult.OK, Location = new Point(234, 166), Size = new Size(90, 32) };
                var cancel = new Button { Text = "বাতিল", DialogResult = DialogResult.Cancel, Location = new Point(334, 166), Size = new Size(90, 32) };
                form.Controls.AddRange(new Control[] { ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                if (form.ShowDialog(owner) != DialogResult.OK) return false;
                settings.Owner = boxes[0].Text.Trim();
                settings.Repo = boxes[1].Text.Trim();
                settings.Branch = boxes[2].Text.Trim();
                settings.Token = boxes[3].Text.Trim();
                settings.Save();
                return true;
            }
        }
    }
}
