using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace MizanurTechInstaller
{
    // পোর্ট, ফায়ারওয়াল ও Defender এর কাজ
    public class SystemChange
    {
        public string Text;                 // কাস্টমারকে যা দেখানো হবে
        public bool IsDefenderExclusion;
        public Func<Task> Apply;
    }

    public static class SystemSetup
    {
        private const string Prefix = "MizanurTech - ";

        // প্রথমে সব যাচাই করে কাজের তালিকা বানানো হয়; ভুল এন্ট্রি বাদ যায়
        public static List<SystemChange> Plan(Software software, Action<string> log)
        {
            var list = new List<SystemChange>();

            foreach (var name in Software.Items(software.RemoveFirewallRules))
                Try(log, () =>
                {
                    string rule = Prefix + Safety.RuleName(name);
                    list.Add(new SystemChange { Text = "Firewall rule মোছা: " + name, Apply = () => DeleteRule(rule) });
                });

            foreach (var port in Software.Items(software.Ports))
                Try(log, () =>
                {
                    if (port.Port < 1 || port.Port > 65535) throw new InvalidDataException("পোর্ট নম্বর ভুল: " + port.Port);
                    string protocol = Safety.Protocol(port.Protocol), scope = Safety.Scope(port.Scope);
                    string rule = Prefix + Safety.RuleName(port.RuleName ?? software.Name + " " + protocol + " " + port.Port);
                    string url = port.UrlReservation ? "http://*:" + port.Port + "/" + Safety.UrlPath(port.UrlPath) : null;
                    list.Add(new SystemChange
                    {
                        Text = "পোর্ট খোলা: " + protocol + " " + port.Port + (scope == "any" ? " (সব নেটওয়ার্ক)" : " (লোকাল নেটওয়ার্ক)"),
                        Apply = async () =>
                        {
                            if (url != null) await ReserveUrl(url);
                            await AddRule(rule, "in", "protocol=" + protocol + " localport=" + port.Port, scope);
                        }
                    });
                });

            foreach (var program in Software.Items(software.FirewallPrograms))
                Try(log, () =>
                {
                    string path = Safety.Folder(software.Resolve(program.Path));
                    if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Firewall program অবশ্যই .exe হতে হবে: " + path);
                    string scope = Safety.Scope(program.Scope);
                    string direction = (program.Direction ?? "in").ToLowerInvariant();
                    if (direction != "in" && direction != "out" && direction != "both")
                        throw new InvalidDataException("direction হতে হবে in, out অথবা both");
                    string rule = Prefix + Safety.RuleName(program.RuleName ?? software.Name + " " + Path.GetFileName(path));
                    list.Add(new SystemChange
                    {
                        Text = "Firewall অনুমতি: " + path + (scope == "any" ? " (সব নেটওয়ার্ক)" : " (লোকাল নেটওয়ার্ক)"),
                        Apply = async () =>
                        {
                            if (direction != "out") await AddRule(rule, "in", "program=\"" + path + "\"", scope);
                            if (direction != "in") await AddRule(rule + " (out)", "out", "program=\"" + path + "\"", scope);
                        }
                    });
                });

            foreach (var item in Software.Items(software.RemoveDefenderExclusions))
                Try(log, () =>
                {
                    string folder = Safety.Folder(software.Resolve(item));
                    list.Add(new SystemChange
                    {
                        Text = "Defender স্ক্যানে ফিরিয়ে আনা: " + folder,
                        Apply = () => PowerShell("Remove-MpPreference -ExclusionPath " + Quote(folder) + " -ErrorAction Stop")
                    });
                });

            foreach (var item in Software.Items(software.DefenderExclusions))
                Try(log, () =>
                {
                    string folder = Safety.Folder(software.Resolve(item));
                    list.Add(new SystemChange
                    {
                        Text = "Defender স্ক্যান থেকে বাদ: " + folder,
                        IsDefenderExclusion = true,
                        Apply = () => PowerShell("Add-MpPreference -ExclusionPath " + Quote(folder) + " -ErrorAction Stop")
                    });
                });

            return list;
        }

        private static void Try(Action<string> log, Action action)
        {
            try { action(); }
            catch (Exception ex) { log("config.json এর একটি সেটিং বাদ পড়েছে: " + ex.Message); }
        }

        private static async Task ReserveUrl(string url)
        {
            var check = await Run("netsh", "http show urlacl url=" + url);
            if (check.Item2.Contains(url)) return;
            // WD = Everyone (যেকোনো ভাষার Windows-এ কাজ করে)
            await RunRequired("netsh", "http add urlacl url=" + url + " sddl=D:(A;;GX;;;WD)");
        }

        private static Task DeleteRule(string name)
        {
            return Run("netsh", "advfirewall firewall delete rule name=\"" + name + "\"");
        }

        // পুরনো rule মুছে নতুন করে যোগ, যাতে GitHub এর পরিবর্তন কার্যকর হয়
        private static async Task AddRule(string name, string direction, string target, string scope)
        {
            await DeleteRule(name);
            await RunRequired("netsh", "advfirewall firewall add rule name=\"" + name + "\" dir=" + direction +
                " action=allow " + target + " remoteip=" + scope);
        }

        public static string Quote(string text)
        {
            return "'" + text.Replace("'", "''") + "'";
        }

        public static Task PowerShell(string script)
        {
            // EncodedCommand: বাংলা বা বিশেষ অক্ষরের পথেও ঠিকভাবে চলে
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue'; " + script));
            return RunRequired("powershell", "-NoProfile -NonInteractive -EncodedCommand " + encoded);
        }

        public static Task<Tuple<int, string>> Run(string file, string arguments)
        {
            return Task.Run(() =>
            {
                var info = new ProcessStartInfo(file, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                };
                using (var process = Process.Start(info))
                {
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    return Tuple.Create(process.ExitCode, output);
                }
            });
        }

        private static async Task RunRequired(string file, string arguments)
        {
            var result = await Run(file, arguments);
            if (result.Item1 != 0)
                throw new InvalidOperationException(file + " ব্যর্থ হয়েছে (code " + result.Item1 + "). " + result.Item2);
        }
    }
}
