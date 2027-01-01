/*
 * asi_plugin.c - 纯 .asi 插件版（DS3NoBotPersonality.asi）
 *
 * 适用于已安装 TauPatch（plugins\*.asi）或通用 Ultimate ASI Loader 的玩家，
 * 不代理任何系统 DLL，共享 patch_core.c 核心逻辑，全程静默无日志。
 */

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include "patch_core.h"

BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved) {
    (void)lpvReserved;

    if (fdwReason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(hinstDLL);
        PatchCore_Start();
    } else if (fdwReason == DLL_PROCESS_DETACH) {
        PatchCore_Stop();
    }
    return TRUE;
}
