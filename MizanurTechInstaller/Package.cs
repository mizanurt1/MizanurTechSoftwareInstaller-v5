using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace MizanurTechInstaller
{
    // ডাউনলোড ও ইন্সটলের কাজ
    public static class Package
    {
        private static string Root { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Software"); } }

        private static string FolderOf(Software s) { return Path.Combine(Root, s.Name); }

        private static string SetupFile(Software s)
        {
            return Path.Combine(FolderOf(s), s.Kind == "zip" ? s.MainExe : s.Name + "." + s.Kind);
        }

        // zip এর ভেতরে একটি মাত্র ফোল্ডার থাকলে সেটিই আসল ফোল্ডার
        private static string ZipRoot(Software s)
        {
            string folder = FolderOf(s);
            if (!Directory.Exists(folder) || File.Exists(SetupFile(s))) return folder;
            var inner = Directory.GetDirectories(folder);
            return inner.Length == 1 ? inner[0] : folder;
        }

        public static bool IsDownloaded(Software s)
        {
            if (s.Kind == "zip") return File.Exists(Path.Combine(ZipRoot(s), s.MainExe));
            return File.Exists(SetupFile(s));
        }

        public static string LocalVersion(Software s)
        {
            string file = Path.Combine(FolderOf(s), "version.txt");
            return File.Exists(file) ? File.ReadAllText(file).Trim() : null;
        }

        public static bool IsNewer(string local, string remote)
        {
            if (string.IsNullOrEmpty(local)) return true;
            if (string.IsNullOrEmpty(remote)) return false;
            System.Version l, r;
            if (System.Version.TryParse(local.TrimStart('v', 'V'), out l) && System.Version.TryParse(remote.TrimStart('v', 'V'), out r))
                return r > l;
            return !string.Equals(local, remote, StringComparison.OrdinalIgnoreCase);
        }

        public static bool HashMatches(string file, string expected)
        {
            expected = (expected ?? "").Trim();
            if (expected.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) expected = expected.Substring(7);
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
                return string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""),
                    expected, StringComparison.OrdinalIgnoreCase);
        }

        public static async Task FetchAsync(string url, string destination, Action<int> progress)
        {
            if (!Safety.IsHttps(url)) throw new InvalidDataException("শুধু https লিংক চলবে।");
            using (var client = new WebClient())
            {
                if (progress != null) client.DownloadProgressChanged += (sender, e) => progress(e.ProgressPercentage);
                await client.DownloadFileTaskAsync(new Uri(url), destination);
            }
        }

        public static async Task DownloadAsync(Software s, Action<int> progress)
        {
            Directory.CreateDirectory(Root);
            string folder = FolderOf(s), temp = folder + ".download", fresh = folder + ".new";
            try
            {
                await FetchAsync(s.Url, temp, progress);
                if (!string.IsNullOrWhiteSpace(s.Sha256) && !await Task.Run(() => HashMatches(temp, s.Sha256)))
                    throw new InvalidDataException("ফাইলের SHA256 মেলেনি। ডাউনলোড নষ্ট বা বদলানো হতে পারে।");

                // নতুন ফোল্ডার পুরো তৈরি হলে তবেই পুরনোটি সরানো হয়
                await Task.Run(() =>
                {
                    if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                    Directory.CreateDirectory(fresh);
                    if (s.Kind == "zip") ZipFile.ExtractToDirectory(temp, fresh);
                    else File.Move(temp, Path.Combine(fresh, s.Name + "." + s.Kind));
                    File.WriteAllText(Path.Combine(fresh, "version.txt"), s.Version);
                    if (Directory.Exists(folder)) Directory.Delete(folder, true);
                    Directory.Move(fresh, folder);
                });

                if (!IsDownloaded(s))
                    throw new FileNotFoundException("zip এর ভেতরে '" + s.MainExe + "' নেই। config.json এ exeName ঠিক করুন।");
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        public static async Task InstallAsync(Software s)
        {
            if (!IsDownloaded(s)) throw new FileNotFoundException("আগে ডাউনলোড বাটনে ক্লিক করুন।");

            string setup = SetupFile(s);
            if (s.Kind != "zip" && !string.IsNullOrWhiteSpace(s.Sha256) && LocalVersion(s) == s.Version
                && !await Task.Run(() => HashMatches(setup, s.Sha256)))
                throw new InvalidDataException("ডাউনলোড করা ফাইল বদলে গেছে। আবার ডাউনলোড করুন।");

            // ডাউনলোড করা ফাইলের Mark of the Web মোছা
            await SystemSetup.PowerShell("Get-ChildItem -LiteralPath " + SystemSetup.Quote(FolderOf(s)) + " -Recurse | Unblock-File");

            if (s.Kind == "zip") await CopyInstallAsync(s);
            else await RunSetupAsync(s, setup);
        }

        private static async Task RunSetupAsync(Software s, string setup)
        {
            if (s.Kind == "exe")
            {
                using (var process = Process.Start(new ProcessStartInfo(setup, s.Arguments ?? "") { UseShellExecute = true }))
                    if (process != null) await Task.Run(() => process.WaitForExit());
                return;
            }

            var result = await SystemSetup.Run("msiexec", "/i \"" + setup + "\" /qb " + (s.Arguments ?? ""));
            if (result.Item1 != 0 && result.Item1 != 3010)
                throw new InvalidOperationException("MSI ইন্সটল হয়নি (code " + result.Item1 + ")।");

            string app = Path.Combine(s.TargetDir, s.MainExe);
            if (s.LaunchAfterInstall && File.Exists(app)) Launch(app);
        }

        private static async Task CopyInstallAsync(Software s)
        {
            string target = Safety.Folder(s.TargetDir);
            string source = ZipRoot(s);
            await Task.Run(() => CopyFolder(source, target));

            string app = Path.Combine(target, s.MainExe);
            foreach (var special in new[] { Environment.SpecialFolder.CommonDesktopDirectory, Environment.SpecialFolder.CommonPrograms })
            {
                string link = Path.Combine(Environment.GetFolderPath(special), s.Name + ".lnk");
                await SystemSetup.PowerShell("$s = (New-Object -ComObject WScript.Shell).CreateShortcut(" + SystemSetup.Quote(link) +
                    "); $s.TargetPath = " + SystemSetup.Quote(app) + "; $s.WorkingDirectory = " + SystemSetup.Quote(target) + "; $s.Save()");
            }
            if (s.LaunchAfterInstall) Launch(app);
        }

        private static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var file in Directory.GetFiles(from).Where(f => Path.GetFileName(f) != "version.txt"))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
            foreach (var dir in Directory.GetDirectories(from))
                CopyFolder(dir, Path.Combine(to, Path.GetFileName(dir)));
        }

        private static void Launch(string app)
        {
            Process.Start(new ProcessStartInfo(app) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(app) });
        }
    }
}
