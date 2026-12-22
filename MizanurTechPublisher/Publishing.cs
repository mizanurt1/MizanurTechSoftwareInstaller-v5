using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using MizanurTechInstaller;

namespace MizanurTechPublisher
{
    public static class ConfigFile
    {
        public static AppConfig Read(string json)
        {
            var config = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<AppConfig>(json.TrimStart('\uFEFF'));
            if (config.Banner == null) config.Banner = new BannerConfig();
            if (config.Software == null) config.Software = new List<Software>();
            return config;
        }

        // Next.js প্যানেলের মতো camelCase ও সাজানো JSON
        public static string Write(AppConfig config)
        {
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var text = new StringBuilder();
            Append(text, serializer.DeserializeObject(serializer.Serialize(config)), "", serializer);
            return text.Append('\n').ToString();
        }

        private static void Append(StringBuilder text, object value, string indent, JavaScriptSerializer serializer)
        {
            string inner = indent + "  ";
            var map = value as IDictionary<string, object>;
            if (map != null)
            {
                var items = map.Where(p => p.Value != null).ToList();
                text.Append('{');
                for (int i = 0; i < items.Count; i++)
                {
                    text.Append(i == 0 ? "\n" : ",\n").Append(inner)
                        .Append('"').Append(char.ToLowerInvariant(items[i].Key[0])).Append(items[i].Key.Substring(1)).Append("\": ");
                    Append(text, items[i].Value, inner, serializer);
                }
                if (items.Count > 0) text.Append('\n').Append(indent);
                text.Append('}');
            }
            else if (value is IEnumerable && !(value is string))
            {
                var items = ((IEnumerable)value).Cast<object>().ToList();
                text.Append('[');
                for (int i = 0; i < items.Count; i++)
                {
                    text.Append(i == 0 ? "\n" : ",\n").Append(inner);
                    Append(text, items[i], inner, serializer);
                }
                if (items.Count > 0) text.Append('\n').Append(indent);
                text.Append(']');
            }
            else text.Append(serializer.Serialize(value));
        }

        // ইন্সটলার যা মানবে না, তা প্রকাশ করতে দেওয়া হয় না
        public static List<string> Check(AppConfig config)
        {
            var errors = new List<string>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var software in config.Software)
            {
                if (!names.Add(software.Name ?? "")) errors.Add(software.Name + ": একই নাম দুইবার");
                if (!software.Enabled) continue;
                try
                {
                    software.Validate();
                    SystemSetup.Plan(software, message => errors.Add(software.Name + ": " + message));
                }
                catch (Exception ex) { errors.Add(software.Name + ": " + ex.Message); }
            }
            foreach (var link in Software.Items(config.Banner.Links))
                if (!string.IsNullOrEmpty(link.Url) && !Safety.IsHttps(link.Url)) errors.Add("লিংক https দিয়ে শুরু হবে: " + link.Url);
            return errors;
        }
    }

    public static class Releases
    {
        public static string Slug(string name)
        {
            string slug = Regex.Replace((name ?? "").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (slug.Length > 0) return slug;
            using (var sha = SHA256.Create())    // পুরো বাংলা নাম হলে
                return "app-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(name ?? ""))).Replace("-", "").Substring(0, 8).ToLowerInvariant();
        }

        public static string Sha256(string file)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        public static string NextVersion(string current)
        {
            Version v;
            if (!Version.TryParse(current, out v)) return "1.0.0";
            return v.Major + "." + v.Minor + "." + (Math.Max(v.Build, 0) + 1);
        }

        // exe এর ভেতরের ভার্সন আগের চেয়ে নতুন হলে সেটি, না হলে এক ধাপ বেশি
        public static string SuggestVersion(string file, string current)
        {
            if (file != null && file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                var info = FileVersionInfo.GetVersionInfo(file);
                string own = info.FileMajorPart + "." + info.FileMinorPart + "." + info.FileBuildPart;
                if (own != "0.0.0" && Package.IsNewer(current, own)) return own;
            }
            return string.IsNullOrEmpty(current) ? "1.0.0" : NextVersion(current);
        }

        // প্রোগ্রামের ফোল্ডার বা একক exe কে zip বানানো
        public static string Zip(string source, string name)
        {
            string work = Path.Combine(Path.GetTempPath(), "mtp-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            string zip = Path.Combine(work, Slug(name) + ".zip");
            if (Directory.Exists(source)) ZipFile.CreateFromDirectory(source, zip, CompressionLevel.Optimal, false);
            else
                using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
                    archive.CreateEntryFromFile(source, Path.GetFileName(source));
            return zip;
        }

        // ফাইল আপলোড করে software এর version, url, sha256, type বসায়
        public static void Publish(GitHub github, Software software, string file, string type, string version, Action<int> progress)
        {
            if (!Regex.IsMatch(version ?? "", @"^\d+(\.\d+){1,3}$"))
                throw new InvalidDataException("ভার্সন এভাবে লিখুন: 1.0.1");
            string url = github.Upload(Slug(software.Name) + "-v" + version, Slug(software.Name) + "-" + version + "." + type, file, progress);
            software.Sha256 = Sha256(file);
            software.Url = url;
            software.Version = version;
            software.Type = type;
        }
    }
}
