using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DS3BotVoiceToggle
{
    public class TauPatchStateRecord
    {
        public string GameDir;
        public string TauPatchDllSha256;
        public string SourceLabel;
        public bool ChainedOriginalDinput8;
        public string ChainedOriginalSha256;
    }

    public class TauPatchReleaseInfo
    {
        public string TagName;
        public string AssetName;
        public string DownloadUrl;
        public long ExpectedSize;
    }

    public class TauPatchInstallPrecheck
    {
        public bool HasThirdPartyDinput8;
        public bool HasExistingChainDll;
        public bool BlockedByDoubleChainConflict;
        public string WarningMessage;
    }

    public class TauPatchUninstallPrecheck
    {
        public bool InstalledByTool;
        public bool TauPatchStillPresent;
        public bool WillRestoreChainedDinput8;
        public bool HasTauPatchIni;
        public List<string> OtherAsiPlugins;

        public TauPatchUninstallPrecheck()
        {
            OtherAsiPlugins = new List<string>();
        }
    }

    public static class TauPatchManager
    {
        public const string RepoUrl = "https://github.com/MikuArt/TauPatch";
        public const string ReleasesUrl = "https://github.com/MikuArt/TauPatch/releases";
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/MikuArt/TauPatch/releases/latest";
        public const string StateFileName = "DS3BotVoiceToggle.state.ini";

        public static string GetPortableBaseDir()
        {
            return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
        }

        public static string GetStateFilePath()
        {
            return Path.Combine(GetPortableBaseDir(), StateFileName);
        }

        private static string NormalizeDirKey(string dir)
        {
            if (string.IsNullOrEmpty(dir))
            {
                return string.Empty;
            }
            try
            {
                return Path.GetFullPath(dir).TrimEnd('\\', '/').ToLowerInvariant();
            }
            catch
            {
                return dir.Trim().TrimEnd('\\', '/').ToLowerInvariant();
            }
        }

        // ==================== 1. 同目录便携状态文件读写 ====================

        private static Dictionary<string, TauPatchStateRecord> LoadAllStateRecords()
        {
            Dictionary<string, TauPatchStateRecord> map = new Dictionary<string, TauPatchStateRecord>(StringComparer.OrdinalIgnoreCase);
            string path = GetStateFilePath();
            if (!File.Exists(path))
            {
                return map;
            }

            try
            {
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                TauPatchStateRecord cur = null;
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith(";"))
                    {
                        continue;
                    }
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        cur = new TauPatchStateRecord();
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq <= 0 || cur == null)
                    {
                        continue;
                    }
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (string.Equals(k, "GameDir", StringComparison.OrdinalIgnoreCase))
                    {
                        cur.GameDir = v;
                        string key = NormalizeDirKey(v);
                        if (!string.IsNullOrEmpty(key))
                        {
                            map[key] = cur;
                        }
                    }
                    else if (string.Equals(k, "TauPatchDllSha256", StringComparison.OrdinalIgnoreCase))
                    {
                        cur.TauPatchDllSha256 = v;
                    }
                    else if (string.Equals(k, "SourceLabel", StringComparison.OrdinalIgnoreCase))
                    {
                        cur.SourceLabel = v;
                    }
                    else if (string.Equals(k, "ChainedOriginalDinput8", StringComparison.OrdinalIgnoreCase))
                    {
                        cur.ChainedOriginalDinput8 = string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) || v == "1";
                    }
                    else if (string.Equals(k, "ChainedOriginalSha256", StringComparison.OrdinalIgnoreCase))
                    {
                        cur.ChainedOriginalSha256 = v;
                    }
                }
            }
            catch
            {
            }

            return map;
        }

        private static void SaveAllStateRecords(Dictionary<string, TauPatchStateRecord> map)
        {
            string path = GetStateFilePath();
            if (map == null || map.Count == 0)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
                catch
                {
                }
                return;
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# DS3BotVoiceToggle portable state file (records TauPatch installed by this tool)");
            int idx = 1;
            foreach (KeyValuePair<string, TauPatchStateRecord> kv in map)
            {
                TauPatchStateRecord r = kv.Value;
                if (string.IsNullOrEmpty(r.GameDir))
                {
                    continue;
                }
                sb.AppendLine();
                sb.AppendLine("[Entry" + idx + "]");
                sb.AppendLine("GameDir=" + r.GameDir);
                sb.AppendLine("TauPatchDllSha256=" + (r.TauPatchDllSha256 ?? string.Empty));
                sb.AppendLine("SourceLabel=" + (r.SourceLabel ?? string.Empty));
                sb.AppendLine("ChainedOriginalDinput8=" + (r.ChainedOriginalDinput8 ? "true" : "false"));
                sb.AppendLine("ChainedOriginalSha256=" + (r.ChainedOriginalSha256 ?? string.Empty));
                idx++;
            }

            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        public static TauPatchStateRecord GetStateForGameDir(string gameDir)
        {
            if (string.IsNullOrEmpty(gameDir))
            {
                return null;
            }
            Dictionary<string, TauPatchStateRecord> map = LoadAllStateRecords();
            TauPatchStateRecord rec;
            if (map.TryGetValue(NormalizeDirKey(gameDir), out rec))
            {
                return rec;
            }
            return null;
        }

        public static void SetStateForGameDir(TauPatchStateRecord record)
        {
            if (record == null || string.IsNullOrEmpty(record.GameDir))
            {
                return;
            }
            Dictionary<string, TauPatchStateRecord> map = LoadAllStateRecords();
            map[NormalizeDirKey(record.GameDir)] = record;
            SaveAllStateRecords(map);
        }

        public static void ClearStateForGameDir(string gameDir)
        {
            if (string.IsNullOrEmpty(gameDir))
            {
                return;
            }
            Dictionary<string, TauPatchStateRecord> map = LoadAllStateRecords();
            if (map.Remove(NormalizeDirKey(gameDir)))
            {
                SaveAllStateRecords(map);
            }
        }

        // ==================== 2. 本地同目录 TauPatch zip 检测与解析 ====================

        /// <summary>
        /// 在工具 exe 同目录查找名称包含 TauPatch 的 .zip 压缩包（按修改时间优先取最新一份）。
        /// </summary>
        public static string FindExistingLocalTauPatchZip()
        {
            string baseDir = GetPortableBaseDir();
            if (!Directory.Exists(baseDir))
            {
                return null;
            }

            try
            {
                string[] files = Directory.GetFiles(baseDir, "*TauPatch*.zip", SearchOption.TopDirectoryOnly);
                if (files == null || files.Length == 0)
                {
                    return null;
                }
                Array.Sort(files, delegate(string a, string b)
                {
                    DateTime ta = File.GetLastWriteTimeUtc(a);
                    DateTime tb = File.GetLastWriteTimeUtc(b);
                    return tb.CompareTo(ta);
                });

                for (int i = 0; i < files.Length; i++)
                {
                    if (ZipContainsValidDinput8(files[i]))
                    {
                        return files[i];
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static bool ZipContainsValidDinput8(string zipPath)
        {
            try
            {
                byte[] dll = ExtractDinput8FromZip(zipPath);
                return dll != null && dll.Length > 1024 && dll[0] == 0x4D && dll[1] == 0x5A;
            }
            catch
            {
                return false;
            }
        }

        public static byte[] ExtractDinput8FromZip(string zipPath)
        {
            if (string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath))
            {
                throw new FileNotFoundException("未找到 TauPatch 压缩包：" + zipPath);
            }

            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string fileName = Path.GetFileName(entry.FullName);
                    if (string.Equals(fileName, "dinput8.dll", StringComparison.OrdinalIgnoreCase))
                    {
                        using (Stream s = entry.Open())
                        using (MemoryStream ms = new MemoryStream())
                        {
                            s.CopyTo(ms);
                            byte[] data = ms.ToArray();
                            if (data.Length < 1024 || data[0] != 0x4D || data[1] != 0x5A)
                            {
                                throw new InvalidDataException("压缩包中的 dinput8.dll 无效或已损坏。");
                            }
                            return data;
                        }
                    }
                }
            }

            throw new InvalidDataException("压缩包中未找到 dinput8.dll，请确认这是官方 TauPatch 发布包。");
        }

        // ==================== 3. 系统代理配置 & GitHub Releases 在线下载 ====================

        private static void EnsureModernTls()
        {
            try
            {
                // TLS 1.2 (3072) | TLS 1.3 (12288)
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288;
            }
            catch
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                }
                catch
                {
                }
            }
        }

        private static IWebProxy ResolveEffectiveProxy(Uri targetUri)
        {
            try
            {
                IWebProxy sysProxy = WebRequest.GetSystemWebProxy();
                if (sysProxy != null)
                {
                    sysProxy.Credentials = CredentialCache.DefaultCredentials;
                    if (!sysProxy.IsBypassed(targetUri))
                    {
                        return sysProxy;
                    }
                }
            }
            catch
            {
            }

            // 若未开启 Windows 系统代理，兜底检查环境变量 HTTPS_PROXY / HTTP_PROXY
            string[] envNames = new string[] { "HTTPS_PROXY", "https_proxy", "HTTP_PROXY", "http_proxy" };
            for (int i = 0; i < envNames.Length; i++)
            {
                string val = Environment.GetEnvironmentVariable(envNames[i]);
                if (!string.IsNullOrWhiteSpace(val))
                {
                    try
                    {
                        if (!val.Contains("://"))
                        {
                            val = "http://" + val;
                        }
                        return new WebProxy(new Uri(val));
                    }
                    catch
                    {
                    }
                }
            }

            return WebRequest.DefaultWebProxy;
        }

        private static HttpWebRequest CreateGitHubRequest(string url, int timeoutMs)
        {
            EnsureModernTls();
            Uri uri = new Uri(url);
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(uri);
            req.Method = "GET";
            req.UserAgent = "DS3BotVoiceToggle/1.2";
            req.Accept = "application/vnd.github+json";
            req.AllowAutoRedirect = true;
            req.MaximumAutomaticRedirections = 10;
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.Proxy = ResolveEffectiveProxy(uri);
            return req;
        }

        public static TauPatchReleaseInfo FetchLatestReleaseInfo()
        {
            string json;
            HttpWebRequest req = CreateGitHubRequest(LatestReleaseApiUrl, 15000);
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream stream = resp.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                json = reader.ReadToEnd();
            }

            string tagName = MatchJsonString(json, "tag_name");
            // 从 assets 数组中匹配 .zip 下载链接与文件名
            MatchCollection urlMatches = Regex.Matches(
                json,
                "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.zip)\"",
                RegexOptions.IgnoreCase);

            string chosenUrl = null;
            string chosenName = null;
            foreach (Match m in urlMatches)
            {
                string u = UnescapeJsonString(m.Groups[1].Value);
                string fn = Path.GetFileName(new Uri(u).AbsolutePath);
                if (fn.IndexOf("TauPatch", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    chosenUrl = u;
                    chosenName = fn;
                    break;
                }
                if (chosenUrl == null)
                {
                    chosenUrl = u;
                    chosenName = fn;
                }
            }

            if (string.IsNullOrEmpty(chosenUrl))
            {
                throw new InvalidOperationException("未在 TauPatch 最新 Release 中找到 .zip 下载包。");
            }

            if (string.IsNullOrEmpty(chosenName))
            {
                chosenName = string.IsNullOrEmpty(tagName) ? "TauPatch-latest.zip" : ("TauPatch-" + tagName.TrimStart('v', 'V') + ".zip");
            }

            TauPatchReleaseInfo info = new TauPatchReleaseInfo();
            info.TagName = string.IsNullOrEmpty(tagName) ? "latest" : tagName;
            info.AssetName = SanitizeFileName(chosenName);
            info.DownloadUrl = chosenUrl;
            return info;
        }

        private static string MatchJsonString(string json, string key)
        {
            Match m = Regex.Match(json, "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"([^\"]+)\"");
            return m.Success ? UnescapeJsonString(m.Groups[1].Value) : string.Empty;
        }

        private static string UnescapeJsonString(string raw)
        {
            return raw.Replace("\\/", "/").Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool bad = false;
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (c == invalid[j]) { bad = true; break; }
                }
                sb.Append(bad ? '_' : c);
            }
            return sb.ToString();
        }

        /// <summary>
        /// 在线下载最新 TauPatch 压缩包到工具 exe 同目录，返回本地 zip 完整路径。
        /// </summary>
        public static string DownloadLatestReleaseZip(
            Action<string> onStatus,
            Action<long, long> onProgress,
            Func<bool> isCancelled,
            out string releaseTag)
        {
            if (onStatus != null) onStatus("正在通过系统代理查询 TauPatch 最新版本...");
            TauPatchReleaseInfo rel = FetchLatestReleaseInfo();
            releaseTag = rel.TagName;

            if (isCancelled != null && isCancelled())
            {
                throw new OperationCanceledException("已取消下载。");
            }

            string targetPath = Path.Combine(GetPortableBaseDir(), rel.AssetName);
            string tempPath = targetPath + ".downloading";

            if (onStatus != null) onStatus("正在下载 " + rel.AssetName + " (" + rel.TagName + ")...");

            HttpWebRequest req = CreateGitHubRequest(rel.DownloadUrl, 25000);
            req.Accept = "*/*";
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream src = resp.GetResponseStream())
                using (FileStream dst = File.Create(tempPath))
                {
                    long total = resp.ContentLength;
                    byte[] buf = new byte[16384];
                    long done = 0;
                    int read;
                    while ((read = src.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (isCancelled != null && isCancelled())
                        {
                            throw new OperationCanceledException("已取消下载。");
                        }
                        dst.Write(buf, 0, read);
                        done += read;
                        if (onProgress != null) onProgress(done, total);
                    }
                }

                // 校验下载的 zip 确实包含有效 dinput8.dll
                if (onStatus != null) onStatus("正在校验压缩包完整性...");
                ExtractDinput8FromZip(tempPath);

                if (File.Exists(targetPath))
                {
                    File.SetAttributes(targetPath, FileAttributes.Normal);
                    File.Delete(targetPath);
                }
                File.Move(tempPath, targetPath);
                return targetPath;
            }
            catch
            {
                try
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch
                {
                }
                throw;
            }
        }

        // ==================== 4. 安装与卸载预检（链式改名 & 其他插件检测） ====================

        public static TauPatchInstallPrecheck InspectInstallPrecheck(string gameDir)
        {
            TauPatchInstallPrecheck pre = new TauPatchInstallPrecheck();
            if (!ToggleCore.IsValidGameDir(gameDir))
            {
                return pre;
            }

            string dinputPath = Path.Combine(gameDir, "dinput8.dll");
            string chainPath = Path.Combine(gameDir, "dinput8_chain.dll");
            bool dinputExists = File.Exists(dinputPath);
            bool chainExists = File.Exists(chainPath);

            // 若已有 dinput8.dll 且它既不是 TauPatch 也不是已知 ASI Loader，则属于第三方 dinput8.dll
            if (dinputExists && string.IsNullOrEmpty(ToggleCore.DetectAsiLoader(gameDir)))
            {
                pre.HasThirdPartyDinput8 = true;
                pre.HasExistingChainDll = chainExists;
                if (chainExists)
                {
                    pre.BlockedByDoubleChainConflict = true;
                    pre.WarningMessage = "检测到游戏目录已同时存在第三方 dinput8.dll 与 dinput8_chain.dll，无法自动链式重命名，请先手动处理。";
                }
                else
                {
                    pre.WarningMessage = "注意：检测到游戏目录已有其他 dinput8.dll。安装时将自动把原文件改名为 dinput8_chain.dll 由 TauPatch 链式加载（极少数依赖自身文件名的 DLL 改名后可能失效），卸载 TauPatch 时会自动还原。";
                }
            }

            return pre;
        }

        public static TauPatchUninstallPrecheck InspectUninstallPrecheck(string gameDir)
        {
            TauPatchUninstallPrecheck pre = new TauPatchUninstallPrecheck();
            if (!ToggleCore.IsValidGameDir(gameDir))
            {
                return pre;
            }

            TauPatchStateRecord rec = GetStateForGameDir(gameDir);
            string dinputPath = Path.Combine(gameDir, "dinput8.dll");
            string chainPath = Path.Combine(gameDir, "dinput8_chain.dll");
            string iniPath = Path.Combine(gameDir, "TauPatch.ini");

            pre.HasTauPatchIni = File.Exists(iniPath);

            if (rec != null && File.Exists(dinputPath))
            {
                bool isTauPatch = ToggleCore.IsTauPatchDll(gameDir, dinputPath) ||
                                  string.Equals(ToggleCore.ComputeFileSha256HexPublic(dinputPath), rec.TauPatchDllSha256, StringComparison.OrdinalIgnoreCase);
                if (isTauPatch)
                {
                    pre.InstalledByTool = true;
                    pre.TauPatchStillPresent = true;
                    pre.WillRestoreChainedDinput8 = rec.ChainedOriginalDinput8 && File.Exists(chainPath);
                }
            }

            string pluginsDir = Path.Combine(gameDir, "plugins");
            if (Directory.Exists(pluginsDir))
            {
                try
                {
                    string[] asiFiles = Directory.GetFiles(pluginsDir, "*.asi", SearchOption.TopDirectoryOnly);
                    for (int i = 0; i < asiFiles.Length; i++)
                    {
                        string fn = Path.GetFileName(asiFiles[i]);
                        if (!string.Equals(fn, "DS3NoBotPersonality.asi", StringComparison.OrdinalIgnoreCase))
                        {
                            pre.OtherAsiPlugins.Add(fn);
                        }
                    }
                }
                catch
                {
                }
            }

            return pre;
        }

        // ==================== 5. 执行安装 / 卸载事务（支持 UAC Worker） ====================

        public static ToggleResult InstallTauPatchAndAsiFromZip(
            string gameDir,
            string zipPath,
            string sourceLabel,
            bool allowElevationFallback)
        {
            ToggleResult res = new ToggleResult();

            if (!ToggleCore.IsValidGameDir(gameDir))
            {
                res.Success = false;
                res.Message = "游戏目录无效，请先选择包含 deadspace3.exe 的目录。";
                return res;
            }
            if (ToggleCore.IsGameRunning())
            {
                res.Success = false;
                res.Message = "检测到《死亡空间3》（deadspace3.exe）正在运行，请先退出游戏后再操作。";
                return res;
            }

            DualInspectReport dual = ToggleCore.InspectDualState(gameDir);
            if (dual.DllMode.ActiveSlots.Count > 0)
            {
                res.Success = false;
                res.Message = "当前已启用「dll注入模式」，请先关闭该模式后再切换为 .asi 插件模式。";
                return res;
            }

            TauPatchInstallPrecheck pre = InspectInstallPrecheck(gameDir);
            if (pre.BlockedByDoubleChainConflict)
            {
                res.Success = false;
                res.Message = pre.WarningMessage;
                return res;
            }

            byte[] tauPatchBytes;
            try
            {
                tauPatchBytes = ExtractDinput8FromZip(zipPath);
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.Message = "解析 TauPatch 压缩包失败：" + ex.Message;
                return res;
            }

            string dinputPath = Path.Combine(gameDir, "dinput8.dll");
            string chainPath = Path.Combine(gameDir, "dinput8_chain.dll");
            string pluginsDir = Path.Combine(gameDir, "plugins");
            string asiPath = Path.Combine(pluginsDir, "DS3NoBotPersonality.asi");

            bool renamedThirdParty = false;
            string origThirdPartyHash = string.Empty;

            try
            {
                // 若存在非 TauPatch 第三方 dinput8.dll，先安全改名为 dinput8_chain.dll
                if (pre.HasThirdPartyDinput8 && File.Exists(dinputPath))
                {
                    if (File.Exists(chainPath))
                    {
                        res.Success = false;
                        res.Message = "目录已存在 dinput8_chain.dll，无法自动重命名原有 dinput8.dll。";
                        return res;
                    }
                    origThirdPartyHash = ToggleCore.ComputeFileSha256HexPublic(dinputPath);
                    File.SetAttributes(dinputPath, FileAttributes.Normal);
                    File.Move(dinputPath, chainPath);
                    renamedThirdParty = true;
                }

                // 写入 TauPatch dinput8.dll
                if (File.Exists(dinputPath))
                {
                    File.SetAttributes(dinputPath, FileAttributes.Normal);
                }
                File.WriteAllBytes(dinputPath, tauPatchBytes);

                // 写入 plugins\DS3NoBotPersonality.asi
                if (!Directory.Exists(pluginsDir))
                {
                    Directory.CreateDirectory(pluginsDir);
                }
                byte[] asiBytes = ToggleCore.GetEmbeddedPayloadBytes(PatchSlot.AsiPlugin);
                if (File.Exists(asiPath))
                {
                    File.SetAttributes(asiPath, FileAttributes.Normal);
                }
                File.WriteAllBytes(asiPath, asiBytes);

                string tauSha = ToggleCore.ComputeSha256HexPublic(tauPatchBytes);
                TauPatchStateRecord state = new TauPatchStateRecord();
                state.GameDir = gameDir;
                state.TauPatchDllSha256 = tauSha;
                state.SourceLabel = string.IsNullOrEmpty(sourceLabel) ? Path.GetFileName(zipPath) : sourceLabel;
                state.ChainedOriginalDinput8 = renamedThirdParty;
                state.ChainedOriginalSha256 = origThirdPartyHash;
                try
                {
                    SetStateForGameDir(state);
                }
                catch
                {
                }

                res.Success = true;
                res.Message = renamedThirdParty
                    ? "已安装 TauPatch 与本插件（原 dinput8.dll 已改名为 dinput8_chain.dll 链式加载）。"
                    : "已安装 TauPatch（dinput8.dll）并启用 plugins\\DS3NoBotPersonality.asi。";
                return res;
            }
            catch (UnauthorizedAccessException)
            {
                if (allowElevationFallback && !ToggleCore.IsAdministrator())
                {
                    return ToggleCore.RunElevatedTauPatchInstall(gameDir, zipPath, sourceLabel);
                }
                res.Success = false;
                res.Message = "没有游戏目录的写入权限，请尝试以管理员身份运行本工具。";
                return res;
            }
            catch (Exception ex)
            {
                // 若中途失败且已改名原 dinput8.dll，尽力还原
                if (renamedThirdParty && File.Exists(chainPath) && !File.Exists(dinputPath))
                {
                    try { File.Move(chainPath, dinputPath); } catch { }
                }
                res.Success = false;
                res.Message = "安装 TauPatch 与本插件失败：" + ex.Message;
                return res;
            }
        }

        public static ToggleResult UninstallTauPatchAndAsi(
            string gameDir,
            bool deleteTauPatchIni,
            bool allowElevationFallback)
        {
            ToggleResult res = new ToggleResult();

            if (!ToggleCore.IsValidGameDir(gameDir))
            {
                res.Success = false;
                res.Message = "游戏目录无效，请先选择包含 deadspace3.exe 的目录。";
                return res;
            }
            if (ToggleCore.IsGameRunning())
            {
                res.Success = false;
                res.Message = "检测到《死亡空间3》（deadspace3.exe）正在运行，请先退出游戏后再操作。";
                return res;
            }

            TauPatchStateRecord rec = GetStateForGameDir(gameDir);
            string dinputPath = Path.Combine(gameDir, "dinput8.dll");
            string chainPath = Path.Combine(gameDir, "dinput8_chain.dll");
            string logPath = Path.Combine(gameDir, "TauPatch.log");
            string iniPath = Path.Combine(gameDir, "TauPatch.ini");
            string pluginsDir = Path.Combine(gameDir, "plugins");
            string asiPath = Path.Combine(pluginsDir, "DS3NoBotPersonality.asi");

            try
            {
                // 1. 删除本工具的 .asi 插件（核验 SHA-256）
                if (File.Exists(asiPath))
                {
                    string h = ToggleCore.ComputeFileSha256HexPublic(asiPath);
                    if (string.Equals(h, ToggleCore.GetEmbeddedPayloadSha256(PatchSlot.AsiPlugin), StringComparison.OrdinalIgnoreCase))
                    {
                        File.SetAttributes(asiPath, FileAttributes.Normal);
                        File.Delete(asiPath);
                    }
                }
                if (Directory.Exists(pluginsDir) && Directory.GetFileSystemEntries(pluginsDir).Length == 0)
                {
                    try { Directory.Delete(pluginsDir); } catch { }
                }

                // 2. 核验并删除由本工具安装的 TauPatch dinput8.dll
                bool removedTauPatch = false;
                if (File.Exists(dinputPath))
                {
                    bool verifiedTau = ToggleCore.IsTauPatchDll(gameDir, dinputPath) ||
                                       (rec != null && string.Equals(ToggleCore.ComputeFileSha256HexPublic(dinputPath), rec.TauPatchDllSha256, StringComparison.OrdinalIgnoreCase));
                    if (verifiedTau)
                    {
                        File.SetAttributes(dinputPath, FileAttributes.Normal);
                        File.Delete(dinputPath);
                        removedTauPatch = true;
                    }
                }

                // 3. 清理 TauPatch.log，并按用户勾选决定是否清理 TauPatch.ini（绝不碰 deadspace3.exe.bak）
                if (File.Exists(logPath))
                {
                    try
                    {
                        File.SetAttributes(logPath, FileAttributes.Normal);
                        File.Delete(logPath);
                    }
                    catch { }
                }
                if (deleteTauPatchIni && File.Exists(iniPath))
                {
                    try
                    {
                        File.SetAttributes(iniPath, FileAttributes.Normal);
                        File.Delete(iniPath);
                    }
                    catch { }
                }

                // 4. 若当初曾将用户原有第三方 dinput8.dll 改名为 dinput8_chain.dll，现在将其还原为 dinput8.dll
                bool restoredChain = false;
                if (rec != null && rec.ChainedOriginalDinput8 && File.Exists(chainPath) && !File.Exists(dinputPath))
                {
                    File.SetAttributes(chainPath, FileAttributes.Normal);
                    File.Move(chainPath, dinputPath);
                    restoredChain = true;
                }

                // 5. 清理便携状态记录
                ClearStateForGameDir(gameDir);

                res.Success = true;
                if (restoredChain)
                {
                    res.Message = "已卸载 TauPatch 与本插件，并将原 dinput8_chain.dll 还原为 dinput8.dll。";
                }
                else if (removedTauPatch)
                {
                    res.Message = deleteTauPatchIni
                        ? "已卸载 TauPatch（含 TauPatch.ini 与日志）及本插件。"
                        : "已卸载 TauPatch 与本插件（保留了 TauPatch.ini）。";
                }
                else
                {
                    res.Message = "已卸载本插件并清理安装记录。";
                }
                return res;
            }
            catch (UnauthorizedAccessException)
            {
                if (allowElevationFallback && !ToggleCore.IsAdministrator())
                {
                    return ToggleCore.RunElevatedTauPatchUninstall(gameDir, deleteTauPatchIni);
                }
                res.Success = false;
                res.Message = "没有游戏目录的写入权限，请尝试以管理员身份运行本工具。";
                return res;
            }
            catch (Exception ex)
            {
                res.Success = false;
                res.Message = "卸载失败：" + ex.Message;
                return res;
            }
        }
    }
}
