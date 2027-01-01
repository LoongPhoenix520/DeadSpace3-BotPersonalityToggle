# Dead Space 3 禁用机器人个性包工具

**简体中文** | [English](./README_EN.md)

适用于 Windows 版《死亡空间 3》（Dead Space 3，Steam / EA App 通用）的轻量静默补丁与极简一键开关，用于关闭 **机器人个性组合包（Bot Personality Pack）** 的资源回收机器人语音及字幕，并阻止向联机队友广播语音事件。

> **背景说明**  
> 《死亡空间 3》的机器人个性包属于 EA 账号云端授权型 DLC，资源已内置在游戏本体中。即使在 Steam 中取消勾选该 DLC，游戏启动后仍会直接向 EA App 拉取账号授权，导致资源回收机器人的语音字幕频繁覆盖剧情字幕并干扰联机队友。本工具可在不改动游戏原文件的前提下，于内存中安全禁用该 DLC。

---

## 核心特性

- **源头静音，无副作用**：将机器人个性包判定为未授权，资源回收机器人恢复原版无语音、无字幕状态，工作台同步显示未装备；**加速 / 扩容等其他 DLC 正常生效**，且**完全不影响新旧存档读取**。
- **阻止联机语音广播**：禁止未授权状态下向联机队友发送语音同步事件，协议与原版客户端 100% 兼容；你放出的机器人不会再干扰已购该 DLC 的队友。（*注：若队友自己拥有该 DLC，只需队友同样启用即可让队友的机器人静音。*）
- **双模式可选，自动避让冲突**：
  - **`dll注入模式`**（免前置推荐）：优先使用 `version.dll`；若游戏目录已有第三方 `version.dll`，自动避让改用 `dsound.dll`，绝不改动原文件。
  - **`asi插件模式`**（依赖 [TauPatch](https://github.com/MikuArt/TauPatch)）：写入 `plugins\DS3NoBotPersonality.asi`，不占用根目录 DLL；未安装 TauPatch 时支持按需从官方 GitHub Releases 在线安装（自动继承系统代理，无需开 TUN），卸载时可一键清理并还原。
- **绿色静默，安全防呆**：单文件 EXE 约 96.5 KB，不写入 C 盘配置或注册表；补丁全程静默，**不生成任何日志文件**；写入与删除均经 SHA-256 精确校验，且在游戏运行中自动拦截切换。

---

## 使用方法

### 方式一：一键开关工具（推荐）

从 [GitHub Releases](https://github.com/LoongPhoenix520/DeadSpace3-BotPersonalityToggle/releases) 下载 `DS3BotVoiceToggle.exe`（免安装，可放在任意目录）：

1. 退出正在运行的《死亡空间 3》；
2. 双击运行 `DS3BotVoiceToggle.exe`，程序会自动识别 Steam / EA App 游戏目录（也可点击「浏览...」手动指定）；
3. 在顶部选择模式并拨动开关即可启用或关闭（两模式互斥，切换前先关闭当前模式）：
   - **`dll注入模式`**：免前置依赖，自动选用 `version.dll`（冲突时自动避让为 `dsound.dll`）；
   - **`asi插件模式`**：需依赖 TauPatch 运行。未检测到 TauPatch 时会弹窗引导在线安装或手动安装（若工具同目录已有 `TauPatch*.zip` 会询问复用或重新下载；若游戏目录原有第三方 `dinput8.dll`，会提示并改名为 `dinput8_chain.dll` 由 TauPatch 链式加载）。通过本工具安装的 TauPatch 会在同目录 `DS3BotVoiceToggle.state.ini` 记录状态，关闭开关时可选择一并卸载并自动还原 `dinput8_chain.dll`（默认保留 `TauPatch.ini`，可按需勾选删除）。

> **权限说明**：普通磁盘目录无需管理员权限；若游戏安装在 `C:\Program Files (x86)` 等受保护目录，程序会在写入/删除时按需请求一次 UAC 授权。

<details>
<summary>命令行参数（可选，点击展开）</summary>

```powershell
# 查看当前游戏目录与双模式状态
DS3BotVoiceToggle.exe --status

# 开启 dll注入模式（优先 version.dll，冲突自动避让 dsound.dll）
DS3BotVoiceToggle.exe --enable --mode dll

# 开启 asi插件模式（写入 plugins\DS3NoBotPersonality.asi，需已装 TauPatch / ASI Loader）
DS3BotVoiceToggle.exe --enable --mode asi

# 关闭当前已启用的模式（也可配合 --mode dll 或 --mode asi 指定）
DS3BotVoiceToggle.exe --disable

# 手动指定游戏目录
DS3BotVoiceToggle.exe --enable --mode dll --game-dir "C:\Program Files (x86)\Steam\steamapps\common\Dead Space 3"
```

</details>

### 方式二：手动放置补丁文件

若不需要图形开关，可从 [GitHub Releases](https://github.com/LoongPhoenix520/DeadSpace3-BotPersonalityToggle/releases) 下载 `dll.zip` 并解压，从压缩包内按需**任选其一**放入游戏目录（请勿同时放入多份），删除对应文件即恢复原版：

| 文件 | 适用场景 | 放置位置 |
| :--- | :--- | :--- |
| `version.dll` | 通用首选（免前置） | 游戏根目录（与 `deadspace3.exe` 同级） |
| `dsound.dll` | 游戏根目录已有其他模组的 `version.dll` 时使用 | 游戏根目录（与 `deadspace3.exe` 同级） |
| `DS3NoBotPersonality.asi` | 已安装 TauPatch 或 Ultimate ASI Loader | 游戏目录的 `plugins\` 子文件夹 |

---

<details>
<summary>实现原理（技术向，点击展开）</summary>

三份 32 位原生补丁共用同一套核心逻辑（仅在目标进程为 `deadspace3.exe` 时激活）：

1. **源头去授权**：等待 SolidShield 壳脱壳完成并核验代码特征后，将授权标签映射表（`0x010CBF74`）中 `"DS3:PDLC_BOTPERSONALITY"` 指针向后偏移 1 字节，使 EA 返回的该项授权不命中；同时兜底清理全局解锁管理器中 `BOT_PERSONALITY_PACK`（哈希 `0xF55179A2`）的授权位。
2. **禁止联机广播**：原版 `PlayBotVoiceLine`（`0x005EF2BA`）在未授权分支虽跳过本地播放，仍会跳转设置网络脏位 `0x100000` 向队友同步 4 位台词 ID。补丁将 `0x005EF2C7` 单字节由 `0x1E` 修正为 `0x40`，未授权时直接跳转函数尾声返回，保持栈平衡与联机协议完全兼容。
3. **存档安全**：游戏存档必填 DLC 校验仅遍历 `g_pDLCManager`（仅含《觉醒》`map_epilogue`），且存档序列化自动跳过 PDLC 解锁项，因此无坏档或报错风险。
4. **安全代理转发**：`version.dll` 透明转发系统 `SysWOW64\version.dll` 全部 17 个导出函数；`dsound.dll` 原地对齐系统 `SysWOW64\dsound.dll` 原始导出序数（`1`～`12`）并采用首次调用延迟加载，避免 `DllMain` 触发 Loader Lock。

</details>

---

## 目录结构

```text
.
├── src/                         # 32 位原生补丁源码（patch_core + version/dsound 代理 + asi 入口）
├── build.ps1                    # 使用 32 位 TCC 构建三份原生补丁（输出至 dll成品/，自动对齐 dsound.dll 导出序数）
├── 一键开关工具/
│   ├── src/                     # .NET Framework 4.x WinForms 极简高 DPI 开关工具源码
│   └── build.ps1                # 使用系统内置 csc.exe 编译单文件 EXE（内嵌三份原生补丁）
├── LICENSE                      # MITNC-1.0 开源协议
├── README.md                    # 中文说明
└── README_EN.md                 # English README
```

---

## 从源码编译

仓库仅包含源代码；克隆后按顺序执行以下两步即可生成全部成品：

1. **编译三份 32 位原生补丁**（需 32 位 TCC 0.9.27，支持从 `PATH` / `TCC_PATH` / `.tcc_path` 自动查找或通过 `-TccPath` 指定，产物输出至 `dll成品\`）：
   ```powershell
   .\build.ps1
   # 或指定 tcc.exe 路径：
   .\build.ps1 -TccPath "C:\tools\tcc32\tcc.exe"
   ```
2. **编译一键开关单文件 EXE**（无需 Visual Studio，直接调用 Windows 自带 `.NET Framework 4.x` `csc.exe`，自动内嵌上一步生成的三份补丁并输出 `一键开关工具\DS3BotVoiceToggle.exe`）：
   ```powershell
   .\一键开关工具\build.ps1
   ```

---

## 第三方说明与开源协议

- **第三方组件说明**：本工具在「`asi插件模式`」中支持按需从 [MikuArt/TauPatch](https://github.com/MikuArt/TauPatch) 官方 Releases 在线下载 **TauPatch**（基于 `GPL-2.0` 协议）。**本仓库及发布包不包含任何 TauPatch 二进制文件**。
- **开源协议**：本项目采用 **MIT + NO CLAUDE License (MITNC-1.0)**（`LicenseRef-MITNC-1.0`），详见 [LICENSE](./LICENSE)。
