using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MizanurTechInstaller
{
    // ইন্সটলার Administrator হিসেবে চলে এবং নির্দেশ আসে ইন্টারনেট থেকে।
    // তাই GitHub এর লেখা যাচাই না করে কখনো ব্যবহার করা হয় না।
    public static class Safety
    {
        // " ' ও বাঁকা কোট: কমান্ড ভেঙে অন্য কিছু চালানো ঠেকাতে নিষিদ্ধ
        private static readonly char[] Forbidden = { '"', '\'', '‘', '’', '‚', '‛', '*', '?', '<', '>', '|', '\r', '\n', '\0' };

        public static void FileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || name.EndsWith(".")
                || name.IndexOfAny(Forbidden) >= 0 || name.IndexOfAny(new[] { '\\', '/', ':' }) >= 0)
                throw new InvalidDataException("নামটি সঠিক নয়: " + name);
        }

        public static bool IsHttps(string url)
        {
            Uri uri;
            return Uri.TryCreate(url, UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps;
        }

        // Defender থেকে বাদ দেওয়া বা ফাইল কপি করার ফোল্ডার। খুব বড় বা ঝুঁকিপূর্ণ ফোল্ডার নেওয়া হয় না।
        public static string Folder(string path)
        {
            var bad = new InvalidDataException("এই ফোল্ডার অনুমোদিত নয় (খুব বড় বা ঝুঁকিপূর্ণ): " + path);
            if (string.IsNullOrWhiteSpace(path) || path.IndexOfAny(Forbidden) >= 0) throw bad;

            string p = path.Replace('/', '\\').TrimEnd('\\');
            if (!Regex.IsMatch(p, @"^[A-Za-z]:\\")) throw bad;

            var parts = p.Substring(3).Split('\\');
            if (parts.Any(s => s.Length == 0 || s != s.TrimEnd('.', ' ') || s.Contains("~") || s.Contains(":") || s.Contains("%")))
                throw bad;

            var low = parts.Select(s => s.ToLowerInvariant()).ToArray();
            if (low.Length < 2 || low[0] == "windows") throw bad;
            if (low.Any(s => s == "temp" || s == "tmp" || s == "downloads")) throw bad;
            if (low[0] == "users")
            {
                // Users\নাম\Desktop বা AppData\Local এর মতো পুরো ফোল্ডার নয়
                int minimum = low.Length > 2 && low[2] == "appdata" ? 5 : 4;
                if (low.Length < minimum) throw bad;
            }
            return p;
        }

        public static string RuleName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Forbidden) >= 0 || name.Contains("\\"))
                throw new InvalidDataException("Firewall rule এর নাম সঠিক নয়: " + name);
            return name;
        }

        public static string Scope(string scope)
        {
            string s = (scope ?? "localsubnet").ToLowerInvariant();
            if (s != "localsubnet" && s != "any")
                throw new InvalidDataException("scope হতে হবে localsubnet অথবা any");
            return s;
        }

        public static string Protocol(string protocol)
        {
            string s = (protocol ?? "TCP").ToUpperInvariant();
            if (s != "TCP" && s != "UDP") throw new InvalidDataException("protocol হতে হবে TCP অথবা UDP");
            return s;
        }

        public static string UrlPath(string path)
        {
            path = path ?? "";
            if (!Regex.IsMatch(path, @"^([A-Za-z0-9_\-]+/)*$"))
                throw new InvalidDataException("urlPath এর শেষে / থাকতে হবে: " + path);
            return path;
        }
    }
}
