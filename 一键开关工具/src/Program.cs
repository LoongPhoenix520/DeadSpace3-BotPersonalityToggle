using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DS3BotVoiceToggle
{
    internal static class Program
    {
        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);
        private const int ATTACH_PARENT_PROCESS = -1;

        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0)
            {
                return RunCli(args);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        private static int RunCli(string[] args)
        {
            bool workerEnableDll = false;
            bool workerDisableDll = false;
            bool workerEnableAsi = false;
            bool workerDisableAsi = false;
            bool workerInstallTpAsi = false;
            bool workerUninstallTpAsi = false;
            bool cliEnable = false;
            bool cliDisable = false;
            bool cliStatus = false;
            bool modeSpecified = false;
            bool deleteIni = false;
            PatchMode mode = PatchMode.DllInjection;
            string gameDir = null;
            string zipPath = null;
            string sourceLabel = null;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "--worker-enable-dll", StringComparison.OrdinalIgnoreCase)) workerEnableDll = true;
                else if (string.Equals(a, "--worker-disable-dll", StringComparison.OrdinalIgnoreCase)) workerDisableDll = true;
                else if (string.Equals(a, "--worker-enable-asi", StringComparison.OrdinalIgnoreCase)) workerEnableAsi = true;
                else if (string.Equals(a, "--worker-disable-asi", StringComparison.OrdinalIgnoreCase)) workerDisableAsi = true;
                else if (string.Equals(a, "--worker-install-taupatch-asi", StringComparison.OrdinalIgnoreCase)) workerInstallTpAsi = true;
                else if (string.Equals(a, "--worker-uninstall-taupatch-asi", StringComparison.OrdinalIgnoreCase)) workerUninstallTpAsi = true;
                else if (string.Equals(a, "--enable", StringComparison.OrdinalIgnoreCase)) cliEnable = true;
                else if (string.Equals(a, "--disable", StringComparison.OrdinalIgnoreCase)) cliDisable = true;
                else if (string.Equals(a, "--status", StringComparison.OrdinalIgnoreCase)) cliStatus = true;
                else if (string.Equals(a, "--mode", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    string m = args[++i];
                    modeSpecified = true;
                    if (string.Equals(m, "asi", StringComparison.OrdinalIgnoreCase)) mode = PatchMode.AsiPlugin;
                    else if (string.Equals(m, "dll", StringComparison.OrdinalIgnoreCase)) mode = PatchMode.DllInjection;
                }
                else if (string.Equals(a, "--game-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    gameDir = args[++i];
                }
                else if (string.Equals(a, "--zip-path", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    zipPath = args[++i];
                }
                else if (string.Equals(a, "--source-label", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    sourceLabel = args[++i];
                }
                else if (string.Equals(a, "--delete-ini", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    string v = args[++i];
                    deleteIni = (v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase));
                }
            }

            if (string.IsNullOrEmpty(gameDir))
            {
                gameDir = ToggleCore.AutoDetectGameDir();
            }

            if (workerEnableDll || workerDisableDll)
            {
                ToggleResult res = ToggleCore.SetModeEnabled(gameDir, PatchMode.DllInjection, workerEnableDll, false);
                return res.Success ? 0 : 1;
            }
            if (workerEnableAsi || workerDisableAsi)
            {
                ToggleResult res = ToggleCore.SetModeEnabled(gameDir, PatchMode.AsiPlugin, workerEnableAsi, false);
                return res.Success ? 0 : 1;
            }
            if (workerInstallTpAsi)
            {
                ToggleResult res = TauPatchManager.InstallTauPatchAndAsiFromZip(gameDir, zipPath, sourceLabel, false);
                return res.Success ? 0 : 1;
            }
            if (workerUninstallTpAsi)
            {
                ToggleResult res = TauPatchManager.UninstallTauPatchAndAsi(gameDir, deleteIni, false);
                return res.Success ? 0 : 1;
            }

            AttachConsole(ATTACH_PARENT_PROCESS);

            if (cliStatus)
            {
                DualInspectReport report = ToggleCore.InspectDualState(gameDir);
                Console.WriteLine("GameDir: " + report.GameDir);
                Console.WriteLine("ValidDir: " + report.IsValidDir);
                if (!string.IsNullOrEmpty(report.DetectedAsiLoader))
                {
                    Console.WriteLine("AsiLoader: " + report.DetectedAsiLoader);
                }
                Console.WriteLine("TauPatchInstalledByTool: " + report.TauPatchInstalledByTool);
                Console.WriteLine("DllMode.State: " + report.DllMode.State);
                Console.WriteLine("DllMode.SwitchEnabled: " + report.DllMode.SwitchEnabled);
                if (report.DllMode.NextSlot != PatchSlot.None)
                {
                    Console.WriteLine("DllMode.NextSlot: " + ToggleCore.GetSlotRelativePath(report.DllMode.NextSlot));
                }
                Console.WriteLine("DllMode.Summary: " + report.DllMode.Summary);

                Console.WriteLine("AsiMode.State: " + report.AsiMode.State);
                Console.WriteLine("AsiMode.SwitchEnabled: " + report.AsiMode.SwitchEnabled);
                Console.WriteLine("AsiMode.Summary: " + report.AsiMode.Summary);
                return report.IsValidDir ? 0 : 2;
            }

            if (cliEnable)
            {
                ToggleResult result = ToggleCore.SetModeEnabled(gameDir, mode, true, true);
                Console.WriteLine(result.Message);
                return result.Success ? 0 : 1;
            }

            if (cliDisable)
            {
                if (!modeSpecified)
                {
                    DualInspectReport r = ToggleCore.InspectDualState(gameDir);
                    if (r.AsiMode.ActiveSlots.Count > 0 && r.DllMode.ActiveSlots.Count == 0)
                    {
                        mode = PatchMode.AsiPlugin;
                    }
                }
                ToggleResult result = ToggleCore.SetModeEnabled(gameDir, mode, false, true);
                Console.WriteLine(result.Message);
                return result.Success ? 0 : 1;
            }

            Console.WriteLine("Usage: DS3BotVoiceToggle.exe [--status | --enable | --disable] [--mode dll|asi] [--game-dir <path>]");
            return 0;
        }
    }
}
