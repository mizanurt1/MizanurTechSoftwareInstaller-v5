using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace MizanurTechInstaller
{
    public class Software
    {
        public Software() { Enabled = true; }

        public string Name { get; set; }          // ফোল্ডার ও ইন্সটলার ফাইলের নাম
        public string Description { get; set; }
        public string Image { get; set; }         // Resources এর ফাইলের নাম অথবা https লিংক
        public bool Enabled { get; set; }

        public string Type { get; set; }          // msi | exe | zip | settings
        public string Version { get; set; }
        public string Url { get; set; }
        public string Sha256 { get; set; }
        public string Arguments { get; set; }     // exe/msi এর বাড়তি প্যারামিটার
        public string InstallDir { get; set; }
        public string ExeName { get; set; }
        public bool LaunchAfterInstall { get; set; }

        public string ReviewVideo { get; set; }
        public string DriveLink { get; set; }

        public List<PortConfig> Ports { get; set; }
        public List<ProgramRule> FirewallPrograms { get; set; }
        public List<string> DefenderExclusions { get; set; }
        public List<string> RemoveDefenderExclusions { get; set; }
        public List<string> RemoveFirewallRules { get; set; }

        [ScriptIgnore]
        public string Kind { get { return (Type ?? "msi").Trim().ToLowerInvariant(); } }
        [ScriptIgnore]
        public bool SettingsOnly { get { return Kind == "settings"; } }
        [ScriptIgnore]
        public string MainExe { get { return string.IsNullOrEmpty(ExeName) ? Name + ".exe" : ExeName; } }

        [ScriptIgnore]
        public string TargetDir
        {
            get
            {
                return Expand(string.IsNullOrEmpty(InstallDir)
                    ? @"%ProgramFiles(x86)%\Mizanur Tech\" + Name
                    : InstallDir.Replace("{name}", Name));
            }
        }

        // %ProgramFiles% ইত্যাদি ও {installDir}, {name} বসানো
        public string Resolve(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            if (path.Contains("{installDir}")) path = path.Replace("{installDir}", TargetDir);
            return Expand(path.Replace("{name}", Name));
        }

        private static string Expand(string path)
        {
            // ৩২-বিট Windows এ ProgramFiles(x86) নেই
            if (Environment.GetEnvironmentVariable("ProgramFiles(x86)") == null)
                path = path.Replace("%ProgramFiles(x86)%", "%ProgramFiles%");
            return Environment.ExpandEnvironmentVariables(path).TrimEnd('\\');
        }

        [ScriptIgnore]
        public bool HasSystemSettings
        {
            get
            {
                return Any(Ports) || Any(FirewallPrograms) || Any(DefenderExclusions)
                    || Any(RemoveDefenderExclusions) || Any(RemoveFirewallRules);
            }
        }

        private static bool Any<T>(List<T> list) { return list != null && list.Count > 0; }

        public static IEnumerable<T> Items<T>(List<T> list)
        {
            return list == null ? Enumerable.Empty<T>() : list.Where(x => x != null);
        }

        public void Validate()
        {
            Safety.FileName(Name);
            if (!string.IsNullOrEmpty(ExeName)) Safety.FileName(ExeName);
            if (!new[] { "msi", "exe", "zip", "settings" }.Contains(Kind))
                throw new InvalidDataException("type হতে হবে msi, exe, zip অথবা settings");
            if (!SettingsOnly)
            {
                if (string.IsNullOrWhiteSpace(Version) || !Safety.IsHttps(Url))
                    throw new InvalidDataException("version ও https url দরকার");
            }
        }
    }

    public class PortConfig
    {
        public PortConfig() { Protocol = "TCP"; Scope = "localsubnet"; }

        public int Port { get; set; }
        public string Protocol { get; set; }          // TCP | UDP
        public string Scope { get; set; }             // localsubnet | any
        public string RuleName { get; set; }
        public bool UrlReservation { get; set; }      // http://*:port/ রিজার্ভ করতে হলে true
        public string UrlPath { get; set; }
    }

    public class ProgramRule
    {
        public ProgramRule() { Direction = "in"; Scope = "localsubnet"; }

        public string Path { get; set; }
        public string Direction { get; set; }         // in | out | both
        public string Scope { get; set; }
        public string RuleName { get; set; }
    }
}
