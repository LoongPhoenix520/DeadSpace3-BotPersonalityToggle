using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace DS3BotVoiceToggle
{
    public enum PatchMode
    {
        DllInjection,
        AsiPlugin
    }

    public enum PatchSlot
    {
        None,
        VersionDll,
        DsoundDll,
        AsiPlugin
    }

    public enum ModeState
    {
        InvalidGameDir,
        ReadyToEnable,
        ReadyNeedTauPatch,
        Enabled,
        BlockedByOtherMode,
        BlockedByConflict,
        EnabledMissingLoader
    }

    internal enum SlotOccupancy
    {
        Empty,
        Ours,
        ThirdParty
    }

    public class ModeInspectInfo
    {
        public PatchMode Mode;
        public ModeState State;
        public List<PatchSlot> ActiveSlots;
        public PatchSlot NextSlot;
        public bool SwitchChecked;
        public bool SwitchEnabled;
        public string BadgeText;
        public string Description;
        public string Summary;

        public ModeInspectInfo()
        {
            ActiveSlots = new List<PatchSlot>();
        }
    }

    public class DualInspectReport
    {
        public bool IsValidDir;
        public string GameDir;
        public string DetectedAsiLoader;
        public bool HasTauPatchInstalled;
        public bool TauPatchInstalledByTool;
        public ModeInspectInfo DllMode;
        public ModeInspectInfo AsiMode;
    }

    public class ToggleResult
    {
        public bool Success;
        public bool CancelledByUser;
        public string Message;
    }

    public static class ToggleCore
    {
        public const string GameExecutableName = "deadspace3.exe";

        // 兼容识别旧版 v1.0 发布的独立 version.dll，避免老用户升级开关工具时被误判为第三方冲突
        private static readonly string[] LegacyVersionDllHashes = new string[]
        {
            "f91cadd0ff057702ec943bb87476c28018f6b6205ff05a8f3b3b2c2ca34117dc"
        };

        private static readonly Dictionary<PatchSlot, byte[]> cachedPayloads = new Dictionary<PatchSlot, byte[]>();
        private static readonly Dictionary<PatchSlot, string> cachedHashes = new Dictionary<PatchSlot, string>();

        public static string GetSlotRelativePath(PatchSlot slot)
        {
            switch (slot)
            {
                case PatchSlot.VersionDll: return "version.dll";
                case PatchSlot.DsoundDll:  return "dsound.dll";
                case PatchSlot.AsiPlugin:  return @"plugins\DS3NoBotPersonality.asi";
                default:                   return string.Empty;
            }
        }

        private static string GetSlotResourceName(PatchSlot slot)
        {
            switch (slot)
            {
                case PatchSlot.VersionDll: return "DS3BotVoiceToggle.version.dll";
                case PatchSlot.DsoundDll:  return "DS3BotVoiceToggle.dsound.dll";
                case PatchSlot.AsiPlugin:  return "DS3BotVoiceToggle.DS3NoBotPersonality.asi";
                default:                   throw new ArgumentOutOfRangeException("slot");
            }
        }

        public static byte[] GetEmbeddedPayloadBytes(PatchSlot slot)
        {
            byte[] cached;
            if (cachedPayloads.TryGetValue(slot, out cached))
            {
                return cached;
            }

            string resName = GetSlotResourceName(slot);
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(resName))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("程序内未找到内嵌资源 " + resName + "，请重新编译。");
                }
                using (MemoryStream ms = new MemoryStream())
                {
                    stream.CopyTo(ms);
                    byte[] data = ms.ToArray();
                    cachedPayloads[slot] = data;
                    cachedHashes[slot] = ComputeSha256HexPublic(data);
                    return data;
                }
            }
        }

        public static string GetEmbeddedPayloadSha256(PatchSlot slot)
        {
            GetEmbeddedPayloadBytes(slot);
            return cachedHashes[slot];
        }

        private static bool IsOurPayloadHash(PatchSlot slot, string actualHash)
        {
            if (string.IsNullOrEmpty(actualHash))
            {
                return false;
            }
            if (string.Equals(GetEmbeddedPayloadSha256(slot), actualHash, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (slot == PatchSlot.VersionDll)
            {
                for (int i = 0; i < LegacyVersionDllHashes.Length; i++)
                {
                    if (string.Equals(LegacyVersionDllHashes[i], actualHash, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static string ComputeSha256HexPublic(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        public static string ComputeFileSha256HexPublic(string filePath)
        {
            using (FileStream fs = File.OpenRead(filePath))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        public static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool IsValidGameDir(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                return false;
            }
            return File.Exists(Path.Combine(dir, GameExecutableName));
        }

        public static bool IsGameRunning()
        {
            Process[] procs = Process.GetProcessesByName("deadspace3");
            return procs != null && procs.Length > 0;
        }

        public static string AutoDetectGameDir()
        {
            string selfDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            if (IsValidGameDir(selfDir))
            {
                return selfDir;
            }

            string[] eaRegPaths = new string[]
            {
                @"SOFTWARE\WOW6432Node\EA Games\Dead Space 3",
                @"SOFTWARE\EA Games\Dead Space 3"
            };
            foreach (string subKey in eaRegPaths)
            {
                string dir = ReadRegistryString(Registry.LocalMachine, subKey, "Install Dir");
                if (IsValidGameDir(dir))
                {
                    return dir;
                }
            }

            string steamUninstallDir = ReadRegistryString(
                Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 1238060",
                "InstallLocation");
            if (IsValidGameDir(steamUninstallDir))
            {
                return steamUninstallDir;
            }

            string steamPath = FindSteamInstallPath();
            if (!string.IsNullOrEmpty(steamPath))
            {
                List<string> libraries = FindSteamLibraryFolders(steamPath);
                foreach (string lib in libraries)
                {
                    string candidate = Path.Combine(lib, @"steamapps\common\Dead Space 3");
                    if (IsValidGameDir(candidate))
                    {
                        return candidate;
                    }
                }
            }

            string[] commonDirs = new string[]
            {
                @"C:\Program Files\EA Games\Dead Space 3",
                @"C:\Program Files (x86)\Origin Games\Dead Space 3"
            };
            foreach (string candidate in commonDirs)
            {
                if (IsValidGameDir(candidate))
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        private static string ReadRegistryString(RegistryKey root, string subKey, string valueName)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(subKey))
                {
                    if (key != null)
                    {
                        object val = key.GetValue(valueName);
                        if (val != null)
                        {
                            return val.ToString().Replace('/', '\\').Trim().TrimEnd('\\');
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        private static string FindSteamInstallPath()
        {
            string p = ReadRegistryString(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath");
            if (!string.IsNullOrEmpty(p))
            {
                return p;
            }
            return ReadRegistryString(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
        }

        private static List<string> FindSteamLibraryFolders(string steamRoot)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(steamRoot))
            {
                return result;
            }
            result.Add(steamRoot);

            string vdfPath = Path.Combine(steamRoot, @"steamapps\libraryfolders.vdf");
            if (!File.Exists(vdfPath))
            {
                return result;
            }

            try
            {
                string[] lines = File.ReadAllLines(vdfPath, Encoding.UTF8);
                foreach (string line in lines)
                {
                    string trimmed = line.Trim();
                    if (trimmed.StartsWith("\"path\"", StringComparison.OrdinalIgnoreCase))
                    {
                        string[] parts = trimmed.Split('"');
                        if (parts.Length >= 4)
                        {
                            string p = parts[3].Replace("\\\\", "\\").TrimEnd('\\');
                            if (!string.IsNullOrEmpty(p) && Directory.Exists(p) && !ContainsIgnoreCase(result, p))
                            {
                                result.Add(p);
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            return result;
        }

        private static bool ContainsIgnoreCase(List<string> list, string target)
        {
            foreach (string s in list)
            {
                if (string.Equals(s, target, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ContainsToken(string text, string token)
        {
            return !string.IsNullOrEmpty(text) &&
                   text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool FileVersionContains(string filePath, string[] tokens)
        {
            try
            {
                FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(filePath);
                string[] fields = new string[]
                {
                    fvi.ProductName,
                    fvi.FileDescription,
                    fvi.InternalName,
                    fvi.OriginalFilename,
                    fvi.LegalCopyright
                };
                for (int i = 0; i < fields.Length; i++)
                {
                    for (int j = 0; j < tokens.Length; j++)
                    {
                        if (ContainsToken(fields[i], tokens[j]))
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool IsTauPatchDll(string gameDir, string dinputPath)
        {
            if (string.IsNullOrEmpty(dinputPath) || !File.Exists(dinputPath))
            {
                return false;
            }
            if (FileVersionContains(dinputPath, new string[] { "TauPatch" }))
            {
                return true;
            }
            if (!string.IsNullOrEmpty(gameDir) && File.Exists(Path.Combine(gameDir, "TauPatch.ini")))
            {
                return true;
            }
            return false;
        }

        public static string DetectAsiLoader(string gameDir)
        {
            if (string.IsNullOrEmpty(gameDir) || !Directory.Exists(gameDir))
            {
                return null;
            }

            string dinputPath = Path.Combine(gameDir, "dinput8.dll");
            if (File.Exists(dinputPath) && IsTauPatchDll(gameDir, dinputPath))
            {
                return "TauPatch";
            }

            string[] ualCandidates = new string[] { "dinput8.dll", "version.dll", "dsound.dll" };
            string[] ualTokens = new string[] { "Ultimate ASI Loader", "ASI Loader", "ThirteenAG" };
            for (int i = 0; i < ualCandidates.Length; i++)
            {
                string full = Path.Combine(gameDir, ualCandidates[i]);
                if (File.Exists(full) && FileVersionContains(full, ualTokens))
                {
                    return "ASI Loader (" + ualCandidates[i] + ")";
                }
            }

            return null;
        }

        private static SlotOccupancy CheckSlot(string gameDir, PatchSlot slot)
        {
            string fullPath = Path.Combine(gameDir, GetSlotRelativePath(slot));
            if (!File.Exists(fullPath))
            {
                return SlotOccupancy.Empty;
            }
            try
            {
                string actualHash = ComputeFileSha256HexPublic(fullPath);
                return IsOurPayloadHash(slot, actualHash) ? SlotOccupancy.Ours : SlotOccupancy.ThirdParty;
            }
            catch
            {
                return SlotOccupancy.ThirdParty;
            }
        }

        private static string JoinSlots(List<PatchSlot> slots)
        {
            List<string> names = new List<string>();
            for (int i = 0; i < slots.Count; i++)
            {
                names.Add(GetSlotRelativePath(slots[i]));
            }
            return string.Join("、", names.ToArray());
        }

        public static DualInspectReport InspectDualState(string gameDir)
        {
            DualInspectReport report = new DualInspectReport();
            report.GameDir = gameDir ?? string.Empty;
            report.DllMode = new ModeInspectInfo { Mode = PatchMode.DllInjection };
            report.AsiMode = new ModeInspectInfo { Mode = PatchMode.AsiPlugin };

            if (!IsValidGameDir(gameDir))
            {
                report.IsValidDir = false;

                report.DllMode.State = ModeState.InvalidGameDir;
                report.DllMode.BadgeText = "未就绪";
                report.DllMode.Description = "请点击下方“浏览...”选择包含 deadspace3.exe 的游戏安装目录。";
                report.DllMode.Summary = "未检测到有效的《死亡空间3》安装目录（缺少 deadspace3.exe）。";

                report.AsiMode.State = ModeState.InvalidGameDir;
                report.AsiMode.BadgeText = "未就绪";
                report.AsiMode.Description = "请点击下方“浏览...”选择包含 deadspace3.exe 的游戏安装目录。";
                report.AsiMode.Summary = report.DllMode.Summary;
                return report;
            }

            report.IsValidDir = true;
            report.DetectedAsiLoader = DetectAsiLoader(gameDir);
            report.HasTauPatchInstalled = IsTauPatchDll(gameDir, Path.Combine(gameDir, "dinput8.dll"));

            TauPatchUninstallPrecheck tpCheck = TauPatchManager.InspectUninstallPrecheck(gameDir);
            report.TauPatchInstalledByTool = tpCheck.InstalledByTool;

            SlotOccupancy verState = CheckSlot(gameDir, PatchSlot.VersionDll);
            SlotOccupancy dsState  = CheckSlot(gameDir, PatchSlot.DsoundDll);
            SlotOccupancy asiState = CheckSlot(gameDir, PatchSlot.AsiPlugin);

            if (verState == SlotOccupancy.Ours) report.DllMode.ActiveSlots.Add(PatchSlot.VersionDll);
            if (dsState  == SlotOccupancy.Ours) report.DllMode.ActiveSlots.Add(PatchSlot.DsoundDll);
            if (asiState == SlotOccupancy.Ours) report.AsiMode.ActiveSlots.Add(PatchSlot.AsiPlugin);

            bool dllActive = report.DllMode.ActiveSlots.Count > 0;
            bool asiActive = report.AsiMode.ActiveSlots.Count > 0;

            // ================= 1. 评估 dll注入模式 =================
            if (dllActive)
            {
                report.DllMode.State = ModeState.Enabled;
                report.DllMode.SwitchChecked = true;
                report.DllMode.SwitchEnabled = true;
                report.DllMode.BadgeText = "已启用";
                if (report.DllMode.ActiveSlots.Count > 1)
                {
                    string joined = JoinSlots(report.DllMode.ActiveSlots);
                    report.DllMode.Description = "已启用（" + joined + "），关闭开关即可一并移除恢复原版。";
                    report.DllMode.Summary = "dll注入模式已启用（" + joined + "）。";
                }
                else if (report.DllMode.ActiveSlots[0] == PatchSlot.VersionDll)
                {
                    report.DllMode.Description = "已启用（version.dll）：本机去授权并阻止联机语音广播，关闭即可恢复。";
                    report.DllMode.Summary = "dll注入模式已启用（version.dll）。";
                }
                else
                {
                    report.DllMode.Description = "已启用（dsound.dll 自动避让）：本机去授权并阻止联机语音广播，关闭即可恢复。";
                    report.DllMode.Summary = "dll注入模式已启用（dsound.dll，已避让原有 version.dll）。";
                }
            }
            else if (asiActive)
            {
                report.DllMode.State = ModeState.BlockedByOtherMode;
                report.DllMode.SwitchChecked = false;
                report.DllMode.SwitchEnabled = false;
                report.DllMode.BadgeText = "不可用";
                report.DllMode.Description = "当前已启用「asi插件模式」，请先关闭该模式后再切换为 dll 注入模式。";
                report.DllMode.Summary = "因 asi插件模式已启用，dll注入模式已锁定。";
            }
            else if (verState == SlotOccupancy.Empty)
            {
                report.DllMode.State = ModeState.ReadyToEnable;
                report.DllMode.NextSlot = PatchSlot.VersionDll;
                report.DllMode.SwitchChecked = false;
                report.DllMode.SwitchEnabled = true;
                report.DllMode.BadgeText = "未启用";
                report.DllMode.Description = "独立静默补丁，打开开关将写入 version.dll。";
                report.DllMode.Summary = "dll注入模式未启用（开启后将写入 version.dll）。";
            }
            else if (dsState == SlotOccupancy.Empty)
            {
                report.DllMode.State = ModeState.ReadyToEnable;
                report.DllMode.NextSlot = PatchSlot.DsoundDll;
                report.DllMode.SwitchChecked = false;
                report.DllMode.SwitchEnabled = true;
                report.DllMode.BadgeText = "未启用";
                report.DllMode.Description = "检测到已有第三方 version.dll，打开开关将自动改用 dsound.dll 避让（不改动原文件）。";
                report.DllMode.Summary = "dll注入模式未启用（检测到第三方 version.dll，开启后将自动改用 dsound.dll）。";
            }
            else
            {
                report.DllMode.State = ModeState.BlockedByConflict;
                report.DllMode.NextSlot = PatchSlot.None;
                report.DllMode.SwitchChecked = false;
                report.DllMode.SwitchEnabled = false;
                report.DllMode.BadgeText = "有冲突";
                report.DllMode.Description = "version.dll 与 dsound.dll 均被第三方占用；可切换至「asi插件模式」使用。";
                report.DllMode.Summary = "version.dll 与 dsound.dll 均已被第三方占用，dll注入模式已锁定。";
            }

            // ================= 2. 评估 .asi插件模式（依赖TauPatch） =================
            if (asiActive)
            {
                report.AsiMode.SwitchChecked = true;
                report.AsiMode.SwitchEnabled = true;
                if (!string.IsNullOrEmpty(report.DetectedAsiLoader))
                {
                    report.AsiMode.State = ModeState.Enabled;
                    report.AsiMode.BadgeText = "已启用";
                    string suffix = report.TauPatchInstalledByTool ? "，关闭时可选择同时卸载 TauPatch" : "，关闭即可移除";
                    report.AsiMode.Description = "已启用（plugins\\DS3NoBotPersonality.asi，由 " + report.DetectedAsiLoader + " 加载" + suffix + "）。";
                    report.AsiMode.Summary = ".asi插件模式已启用（plugins\\DS3NoBotPersonality.asi，加载器：" + report.DetectedAsiLoader + "）。";
                }
                else
                {
                    report.AsiMode.State = ModeState.EnabledMissingLoader;
                    report.AsiMode.BadgeText = "缺加载器";
                    report.AsiMode.Description = "已存在 plugins\\DS3NoBotPersonality.asi，但未检测到 TauPatch，建议关闭后重装或改用 dll 模式。";
                    report.AsiMode.Summary = "已存在 plugins\\DS3NoBotPersonality.asi，但未检测到 TauPatch / ASI 加载器。";
                }
            }
            else if (dllActive)
            {
                report.AsiMode.State = ModeState.BlockedByOtherMode;
                report.AsiMode.SwitchChecked = false;
                report.AsiMode.SwitchEnabled = false;
                report.AsiMode.BadgeText = "不可用";
                report.AsiMode.Description = "当前已启用「dll注入模式」（" + JoinSlots(report.DllMode.ActiveSlots) + "），请先关闭该模式后再切换。";
                report.AsiMode.Summary = "因 dll注入模式已启用，.asi插件模式已锁定。";
            }
            else if (asiState == SlotOccupancy.ThirdParty)
            {
                report.AsiMode.State = ModeState.BlockedByConflict;
                report.AsiMode.NextSlot = PatchSlot.None;
                report.AsiMode.SwitchChecked = false;
                report.AsiMode.SwitchEnabled = false;
                report.AsiMode.BadgeText = "有冲突";
                report.AsiMode.Description = "plugins\\DS3NoBotPersonality.asi 已被其他文件占用，为防误删已锁定操作。";
                report.AsiMode.Summary = "plugins\\DS3NoBotPersonality.asi 存在非本工具文件，已锁定。";
            }
            else if (string.IsNullOrEmpty(report.DetectedAsiLoader))
            {
                // 未检测到 TauPatch 时仍允许开启，由界面弹窗引导一键下载安装或手动安装
                report.AsiMode.State = ModeState.ReadyNeedTauPatch;
                report.AsiMode.NextSlot = PatchSlot.AsiPlugin;
                report.AsiMode.SwitchChecked = false;
                report.AsiMode.SwitchEnabled = true;
                report.AsiMode.BadgeText = "未启用";
                report.AsiMode.Description = "未检测到 TauPatch，打开开关可选择自动下载安装 TauPatch 与本插件，或手动安装。";
                report.AsiMode.Summary = ".asi插件模式未启用（未检测到 TauPatch，开启时将提示安装方式）。";
            }
            else
            {
                report.AsiMode.State = ModeState.ReadyToEnable;
                report.AsiMode.NextSlot = PatchSlot.AsiPlugin;
                report.AsiMode.SwitchChecked = false;
                report.AsiMode.SwitchEnabled = true;
                report.AsiMode.BadgeText = "未启用";
                report.AsiMode.Description = "已检测到 " + report.DetectedAsiLoader + "，打开开关将写入 plugins\\DS3NoBotPersonality.asi。";
                report.AsiMode.Summary = "asi插件模式未启用（已检测到 " + report.DetectedAsiLoader + "，开启后将写入 plugins\\DS3NoBotPersonality.asi）。";
            }

            return report;
        }

        public static ToggleResult SetModeEnabled(string gameDir, PatchMode mode, bool enable, bool allowElevationFallback)
        {
            ToggleResult res = new ToggleResult();

            if (!IsValidGameDir(gameDir))
            {
                res.Success = false;
                res.Message = "游戏目录无效，请先选择包含 deadspace3.exe 的目录。";
                return res;
            }

            if (IsGameRunning())
            {
                res.Success = false;
                res.Message = "检测到《死亡空间3》（deadspace3.exe）正在运行，请先退出游戏后再切换开关。";
                return res;
            }

            DualInspectReport dual = InspectDualState(gameDir);
            ModeInspectInfo info = (mode == PatchMode.DllInjection) ? dual.DllMode : dual.AsiMode;

            try
            {
                if (enable)
                {
                    if (info.State == ModeState.Enabled || info.State == ModeState.EnabledMissingLoader)
                    {
                        res.Success = true;
                        res.Message = "该模式已处于启用状态（" + JoinSlots(info.ActiveSlots) + "）。";
                        return res;
                    }
                    if (info.State != ModeState.ReadyToEnable || info.NextSlot == PatchSlot.None)
                    {
                        res.Success = false;
                        res.Message = info.Description;
                        return res;
                    }

                    PatchSlot targetSlot = info.NextSlot;
                    string relPath = GetSlotRelativePath(targetSlot);
                    string fullPath = Path.Combine(gameDir, relPath);

                    string parentDir = Path.GetDirectoryName(fullPath);
                    if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
                    {
                        Directory.CreateDirectory(parentDir);
                    }

                    byte[] payload = GetEmbeddedPayloadBytes(targetSlot);
                    if (File.Exists(fullPath))
                    {
                        File.SetAttributes(fullPath, FileAttributes.Normal);
                    }
                    File.WriteAllBytes(fullPath, payload);

                    DualInspectReport after = InspectDualState(gameDir);
                    ModeInspectInfo afterInfo = (mode == PatchMode.DllInjection) ? after.DllMode : after.AsiMode;
                    if (afterInfo.ActiveSlots.Contains(targetSlot))
                    {
                        res.Success = true;
                        if (targetSlot == PatchSlot.VersionDll)
                        {
                            res.Message = "已启用 dll注入模式：已写入 version.dll。";
                        }
                        else if (targetSlot == PatchSlot.DsoundDll)
                        {
                            res.Message = "已启用 dll注入模式：已避让原有 version.dll，写入 dsound.dll。";
                        }
                        else
                        {
                            res.Message = "已启用 .asi插件模式：已写入 " + relPath + "。";
                        }
                    }
                    else
                    {
                        res.Success = false;
                        res.Message = "写入后校验失败：" + afterInfo.Summary;
                    }
                }
                else
                {
                    if (info.ActiveSlots.Count == 0)
                    {
                        if (info.State == ModeState.BlockedByConflict)
                        {
                            res.Success = false;
                            res.Message = "目标文件非本工具生成，工具不会删除第三方文件。";
                            return res;
                        }
                        res.Success = true;
                        res.Message = "该模式当前未启用，无需移除文件。";
                        return res;
                    }

                    List<string> removedNames = new List<string>();
                    bool removedAsi = false;
                    foreach (PatchSlot slot in info.ActiveSlots)
                    {
                        string relPath = GetSlotRelativePath(slot);
                        string fullPath = Path.Combine(gameDir, relPath);
                        if (File.Exists(fullPath))
                        {
                            string actualHash = ComputeFileSha256HexPublic(fullPath);
                            if (!IsOurPayloadHash(slot, actualHash))
                            {
                                continue;
                            }
                            File.SetAttributes(fullPath, FileAttributes.Normal);
                            File.Delete(fullPath);
                            removedNames.Add(relPath);
                            if (slot == PatchSlot.AsiPlugin)
                            {
                                removedAsi = true;
                            }
                        }
                    }

                    if (removedAsi)
                    {
                        string pluginsDir = Path.Combine(gameDir, "plugins");
                        try
                        {
                            if (Directory.Exists(pluginsDir) &&
                                Directory.GetFileSystemEntries(pluginsDir).Length == 0)
                            {
                                Directory.Delete(pluginsDir);
                            }
                        }
                        catch
                        {
                        }
                    }

                    DualInspectReport after = InspectDualState(gameDir);
                    ModeInspectInfo afterInfo = (mode == PatchMode.DllInjection) ? after.DllMode : after.AsiMode;
                    if (afterInfo.ActiveSlots.Count == 0)
                    {
                        res.Success = true;
                        string modeLabel = (mode == PatchMode.DllInjection) ? "dll注入模式" : ".asi插件模式";
                        res.Message = "已关闭 " + modeLabel + "：已移除 " + string.Join("、", removedNames.ToArray()) + "。";
                    }
                    else
                    {
                        res.Success = false;
                        res.Message = "未能完全移除补丁文件，请检查文件是否被占用。";
                    }
                }
                return res;
            }
            catch (UnauthorizedAccessException)
            {
                if (allowElevationFallback && !IsAdministrator())
                {
                    return RunElevatedWorker(gameDir, mode, enable);
                }
                res.Success = false;
                res.Message = "没有游戏目录的写入权限，请尝试以管理员身份运行本工具。";
                return res;
            }
            catch (IOException ex)
            {
                res.Success = false;
                res.Message = "文件操作失败（可能被占用或权限不足）：" + ex.Message;
                return res;
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.Message = "操作失败：" + ex.Message;
                return res;
            }
        }

        private static ToggleResult RunElevatedArgs(string args, string successMsg)
        {
            ToggleResult res = new ToggleResult();
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = Process.GetCurrentProcess().MainModule.FileName;
            psi.Arguments = args;
            psi.UseShellExecute = true;
            psi.Verb = "runas";
            psi.WindowStyle = ProcessWindowStyle.Hidden;

            try
            {
                using (Process proc = Process.Start(psi))
                {
                    if (proc == null)
                    {
                        res.Success = false;
                        res.Message = "无法启动提权子进程。";
                        return res;
                    }
                    proc.WaitForExit();
                    if (proc.ExitCode == 0)
                    {
                        res.Success = true;
                        res.Message = successMsg;
                    }
                    else
                    {
                        res.Success = false;
                        res.Message = "提权操作未完成（退出码 " + proc.ExitCode + "），请检查游戏目录权限或是否被占用。";
                    }
                    return res;
                }
            }
            catch (Win32Exception wex)
            {
                if (wex.NativeErrorCode == 1223)
                {
                    res.Success = false;
                    res.CancelledByUser = true;
                    res.Message = "已取消管理员授权，未做任何改动。";
                    return res;
                }
                res.Success = false;
                res.Message = "提权失败：" + wex.Message;
                return res;
            }
        }

        private static ToggleResult RunElevatedWorker(string gameDir, PatchMode mode, bool enable)
        {
            string modeArg = (mode == PatchMode.DllInjection)
                ? (enable ? "--worker-enable-dll" : "--worker-disable-dll")
                : (enable ? "--worker-enable-asi" : "--worker-disable-asi");
            string args = string.Format("{0} --game-dir \"{1}\"", modeArg, gameDir.TrimEnd('\\'));
            string modeLabel = (mode == PatchMode.DllInjection) ? "dll注入模式" : ".asi插件模式";
            ToggleResult res = RunElevatedArgs(args, enable ? ("已启用 " + modeLabel + "。") : ("已关闭 " + modeLabel + "。"));
            if (res.Success && enable)
            {
                DualInspectReport after = InspectDualState(gameDir);
                ModeInspectInfo afterInfo = (mode == PatchMode.DllInjection) ? after.DllMode : after.AsiMode;
                if (afterInfo.ActiveSlots.Count > 0)
                {
                    res.Message = "已启用 " + modeLabel + "：已写入 " + JoinSlots(afterInfo.ActiveSlots) + "。";
                }
            }
            return res;
        }

        public static ToggleResult RunElevatedTauPatchInstall(string gameDir, string zipPath, string sourceLabel)
        {
            string args = string.Format(
                "--worker-install-taupatch-asi --game-dir \"{0}\" --zip-path \"{1}\" --source-label \"{2}\"",
                gameDir.TrimEnd('\\'),
                zipPath.TrimEnd('\\'),
                (sourceLabel ?? string.Empty).Replace("\"", ""));
            return RunElevatedArgs(args, "已安装 TauPatch（dinput8.dll）并启用 plugins\\DS3NoBotPersonality.asi。");
        }

        public static ToggleResult RunElevatedTauPatchUninstall(string gameDir, bool deleteIni)
        {
            string args = string.Format(
                "--worker-uninstall-taupatch-asi --game-dir \"{0}\" --delete-ini {1}",
                gameDir.TrimEnd('\\'),
                deleteIni ? "1" : "0");
            return RunElevatedArgs(args, "已卸载 TauPatch 与本插件。");
        }
    }
}
