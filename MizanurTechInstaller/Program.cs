using System;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace MizanurTechInstaller
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // GitHub থেকে ডাউনলোডের জন্য TLS 1.2 (পুরনো Windows এও কাজ করে)
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool first;
            using (new Mutex(true, @"Global\MizanurTechInstaller", out first))
            {
                if (!first)
                {
                    MessageBox.Show("ইন্সটলার আগে থেকেই খোলা আছে।", "Mizanur Tech");
                    return;
                }
                Application.Run(new MainForm());
            }
        }
    }
}
