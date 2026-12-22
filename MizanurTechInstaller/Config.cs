using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace MizanurTechInstaller
{
    // এই ক্লাসগুলো GitHub এর config.json এর হুবহু ছবি। (নামের ছোট/বড় হাতের অক্ষরে সমস্যা নেই)
    public class AppConfig
    {
        public BannerConfig Banner { get; set; }
        public string Notice { get; set; }
        public UpdateConfig Installer { get; set; }
        public List<Software> Software { get; set; }

        public static AppConfig Parse(string json)
        {
            var config = new JavaScriptSerializer().Deserialize<AppConfig>(json.TrimStart('\uFEFF'));
            if (config == null || config.Software == null)
                throw new InvalidDataException("config.json এ \"software\" তালিকা নেই।");
            if (config.Banner == null) config.Banner = new BannerConfig();

            // একটি ভুল এন্ট্রি যেন পুরো ইন্সটলার বন্ধ না করে
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var good = new List<Software>();
            config.Errors = new List<string>();
            foreach (var software in config.Software.Where(s => s != null && s.Enabled))
            {
                try
                {
                    software.Validate();
                    if (!names.Add(software.Name)) throw new InvalidDataException("একই নাম দুইবার আছে");
                    good.Add(software);
                }
                catch (Exception ex)
                {
                    config.Errors.Add("config.json: '" + software.Name + "' বাদ পড়েছে - " + ex.Message);
                }
            }
            config.Software = good;
            return config;
        }

        [ScriptIgnore]
        public List<string> Errors { get; private set; }
    }

    public class BannerConfig
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Image { get; set; }
        public List<LinkConfig> Links { get; set; }
    }

    public class LinkConfig
    {
        public string Text { get; set; }
        public string Url { get; set; }
        public string Color { get; set; }
    }

    public class UpdateConfig
    {
        public string Version { get; set; }
        public string Url { get; set; }
        public string Sha256 { get; set; }
    }
}
