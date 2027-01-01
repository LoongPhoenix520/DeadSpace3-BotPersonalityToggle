# Dead Space 3 — Bot Personality Pack Disabler & Toggle Tool

[简体中文](./README.md) | **English**

A lightweight, silent runtime patch and minimal one-click toggle utility for **Dead Space 3** on Windows (Steam & EA App). It disables the **Bot Personality Pack** DLC (silencing Scavenger Bot voice lines and subtitles) and stops voice-line broadcasts to co-op partners.

> **Why is this needed?**  
> The **Bot Personality Pack** is an EA cloud-entitlement DLC whose assets are already packed inside the base game. Even if you uncheck the DLC in Steam, `deadspace3.exe` ignores Steam's DLC flags and queries EA App directly for your account entitlements. As a result, Scavenger Bot voice subtitles still keep overwriting story dialogue subtitles for both you and your co-op partner. This tool safely marks the DLC unauthorized in memory without modifying any original game files.

---

## Features

- **Clean Local Mute, Zero Side Effects**: Marks **Bot Personality Pack** unauthorized at the source so Scavenger Bots return to their vanilla silent behavior (and show unequipped at the Bench). Other DLCs (such as **Bot Accelerator** and **Bot Capacity Upgrade**) continue to work normally, and **existing or new saves remain 100% safe**.
- **Blocks Co-op Voice Broadcasts**: Fixes the vanilla code path that still replicates Scavenger Bot voice events over the network when unauthorized. Fully protocol-compatible with unpatched clients — bots you deploy will no longer trigger voice/subtitles on a co-op partner who owns the DLC. (*Note: if your partner owns the DLC and deploys their own bots, they can simply enable this tool on their end as well.*)
- **Two Independent Modes & Automatic Conflict Avoidance**:
  - **DLL Injection Mode** *(standalone, recommended)*: Uses `version.dll` by default; if another mod already occupies `version.dll`, automatically falls back to `dsound.dll` without touching your existing file.
  - **ASI Plugin Mode** *(powered by [TauPatch](https://github.com/MikuArt/TauPatch))*: Installs `plugins\DS3NoBotPersonality.asi` without occupying root DLL slots. If TauPatch is not installed yet, the toggle tool can download and install it on demand from official GitHub Releases (inheriting your Windows system proxy automatically) and cleanly uninstall/restore on removal.
- **Portable, Silent & Safe**: Single-file EXE (~96.5 KB) with zero writes to `C:` appdata or the Windows registry; all native patches are completely silent (**no log files generated**); every install/removal is verified by SHA-256, and toggling is blocked while the game is running.

---

## Usage

### Option 1: One-Click Toggle Tool (Recommended)

Download `DS3BotVoiceToggle.exe` from [GitHub Releases](https://github.com/LoongPhoenix520/DeadSpace3-BotPersonalityToggle/releases) (portable, place anywhere; *note: the GUI interface is currently in Simplified Chinese*):

1. Exit **Dead Space 3** if it is running.
2. Run `DS3BotVoiceToggle.exe` — it auto-detects Steam and EA App installations (or click **浏览...** to browse manually).
3. Choose a tab at the top and flip the switch to enable or disable (the two modes are mutually exclusive; disable the active mode before switching):
   - **`dll注入模式` (DLL Injection Mode)**: Standalone with zero dependencies; deploys `version.dll` (or automatically falls back to `dsound.dll` if a third-party `version.dll` is present).
   - **`asi插件模式` (ASI Plugin Mode)**: Requires TauPatch. If TauPatch is missing, a prompt lets you install TauPatch + this plugin automatically or open TauPatch's Releases page for manual setup. If a third-party `dinput8.dll` exists, it is safely renamed to `dinput8_chain.dll` for TauPatch chain-loading and automatically restored if you later uninstall TauPatch via this tool (state is stored portably in `DS3BotVoiceToggle.state.ini` next to the EXE; `TauPatch.ini` is preserved by default unless checked for removal).

> **Permissions**: No admin rights are required for standard drives. If the game is installed in a protected folder such as `C:\Program Files (x86)`, UAC elevation is requested only when needed.

<details>
<summary>Command-Line Options (Click to expand)</summary>

```powershell
# Inspect detected game folder and status of both modes
DS3BotVoiceToggle.exe --status

# Enable DLL Injection Mode (version.dll, auto-fallback to dsound.dll)
DS3BotVoiceToggle.exe --enable --mode dll

# Enable ASI Plugin Mode (plugins\DS3NoBotPersonality.asi; requires TauPatch / ASI Loader)
DS3BotVoiceToggle.exe --enable --mode asi

# Disable the currently active mode (optionally specify --mode dll or --mode asi)
DS3BotVoiceToggle.exe --disable

# Specify the game directory manually
DS3BotVoiceToggle.exe --enable --mode dll --game-dir "C:\Program Files (x86)\Steam\steamapps\common\Dead Space 3"
```

</details>

### Option 2: Manual Patch Installation

If you prefer not to use the toggle utility, download `dll.zip` from [GitHub Releases](https://github.com/LoongPhoenix520/DeadSpace3-BotPersonalityToggle/releases), extract it, and copy **only ONE** of the files below according to your setup (delete the file to revert to vanilla):

| File inside `dll.zip` | When to Use | Destination |
| :--- | :--- | :--- |
| `version.dll` | Default choice (standalone, no prerequisites) | Game root folder (next to `deadspace3.exe`) |
| `dsound.dll` | When another mod already uses `version.dll` | Game root folder (next to `deadspace3.exe`) |
| `DS3NoBotPersonality.asi` | When TauPatch or Ultimate ASI Loader is installed | Game's `plugins\` subfolder |

---

<details>
<summary>How It Works (Technical Details)</summary>

All three 32-bit native binaries share the same core logic (active only inside `deadspace3.exe`):

1. **Entitlement Blocking**: After SolidShield finishes unpacking in memory and signature verification succeeds, the patch offsets the `"DS3:PDLC_BOTPERSONALITY"` pointer in the entitlement tag map (`0x010CBF74`) by `+1` byte so EA's entitlement response never matches, and performs a fallback clear on the `BOT_PERSONALITY_PACK` (`0xF55179A2`) authorization bit in the unlock manager.
2. **Co-op Broadcast Suppression**: In `PlayBotVoiceLine` (`0x005EF2BA`), the unauthorized branch skips local playback but still jumps to mark network dirty bit `0x100000` (replicating the 4-bit voice line ID to co-op peers). Patching the single byte at `0x005EF2C7` from `0x1E` to `0x40` jumps cleanly to the function epilogue (`0x005EF308`), preserving stack balance and full network compatibility.
3. **Save Safety**: Required-DLC checks on save/load iterate only `g_pDLCManager` (which contains only *Awakened* / `map_epilogue`), and save serialization explicitly skips PDLC unlock flags.
4. **Safe Proxy Forwarding**: `version.dll` transparently forwards all 17 exports to `SysWOW64\version.dll`; `dsound.dll` aligns all 12 non-alphabetical ordinals (`1..12`) to match `SysWOW64\dsound.dll` and lazy-loads the real DLL on first export call to avoid Loader Lock inside `DllMain`.

</details>

---

## Repository Structure

```text
.
├── src/                         # 32-bit native patch sources (patch_core + version/dsound proxies + asi entry)
├── build.ps1                    # Builds all 3 native binaries with 32-bit TCC (outputs to dll成品/)
├── 一键开关工具/
│   ├── src/                     # .NET Framework 4.x WinForms high-DPI toggle tool sources
│   └── build.ps1                # Builds single-file EXE with Windows built-in csc.exe (embeds all 3 patches)
├── LICENSE                      # MITNC-1.0 License
├── README.md                    # Simplified Chinese README (default)
└── README_EN.md                 # English README
```

---

## Building from Source

This repository contains source code only. Clone and run the two scripts below in order to produce all binaries:

1. **Build the 3 native 32-bit patches** (requires 32-bit TCC 0.9.27 via `PATH`, `TCC_PATH`, local `.tcc_path`, or `-TccPath`; outputs to `dll成品\`):
   ```powershell
   .\build.ps1
   # Or specify tcc.exe explicitly:
   .\build.ps1 -TccPath "C:\tools\tcc32\tcc.exe"
   ```
2. **Build the single-file toggle EXE** (no Visual Studio required; uses Windows built-in `.NET Framework 4.x` `csc.exe`, embeds the 3 patches built in step 1, and outputs `一键开关工具\DS3BotVoiceToggle.exe`):
   ```powershell
   .\一键开关工具\build.ps1
   ```

---

## Third-Party Notice & License

- **Third-Party Software**: The ASI Plugin Mode optionally downloads **[TauPatch](https://github.com/MikuArt/TauPatch)** (licensed under `GPL-2.0`) directly from its official GitHub Releases. **This repository and its release packages do not bundle or redistribute any TauPatch binaries.**
- **License**: Licensed under the **MIT + NO CLAUDE License (MITNC-1.0)** (`LicenseRef-MITNC-1.0`). See [LICENSE](./LICENSE) for full terms.
