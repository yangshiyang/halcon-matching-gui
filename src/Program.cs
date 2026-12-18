// 程序入口：配置 HALCON 运行库路径并启动主窗体。
using System;
using System.IO;
using System.Windows.Forms;

namespace HalconMatchingApp
{
    internal static class Program
    {
        // 初始化HALCON路径并加入环境变量PATH
        [STAThread]
        private static void Main(string[] args)
        {
            string halconRoot = Environment.GetEnvironmentVariable("HALCONROOT");
            if (string.IsNullOrEmpty(halconRoot))
            {
                halconRoot = @"D:\govion_software\officeSoftware\halcon";
            }
            string halconBin = Path.Combine(halconRoot, "bin", "x64-win64");
            if (Directory.Exists(halconBin))
            {
                string currentPath = Environment.GetEnvironmentVariable("PATH") ?? "";
                if (currentPath.IndexOf(halconBin, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Environment.SetEnvironmentVariable("PATH", halconBin + ";" + currentPath);
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                MainForm form = new MainForm();
                if (args != null && args.Length > 0 && args[0] == "--self-test")
                {
                    form.suppressInitialPreview = true;
                    form.Shown += async delegate
                    {
                        string reportPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "self_test_result.txt");
                        bool ok = await form.RunSelfTestAsync(reportPath);
                        Environment.ExitCode = ok ? 0 : 1;
                        form.Close();
                    };
                }
                Application.Run(form);
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup_error.txt"), ex.ToString());
                MessageBox.Show(ex.ToString(), "启动错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
