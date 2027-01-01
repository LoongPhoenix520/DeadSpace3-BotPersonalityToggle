/*
 * version_proxy.c - 独立代理 DLL 主槽位（version.dll）
 *
 * 透明代理系统 SysWOW64\version.dll 全部 17 个导出函数，并启动 Dead Space 3 核心补丁。
 */

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include "patch_core.h"

static HMODULE g_real_version = NULL;

FARPROC g_pfn_GetFileVersionInfoA        = NULL;
FARPROC g_pfn_GetFileVersionInfoByHandle = NULL;
FARPROC g_pfn_GetFileVersionInfoExA      = NULL;
FARPROC g_pfn_GetFileVersionInfoExW      = NULL;
FARPROC g_pfn_GetFileVersionInfoSizeA    = NULL;
FARPROC g_pfn_GetFileVersionInfoSizeExA  = NULL;
FARPROC g_pfn_GetFileVersionInfoSizeExW  = NULL;
FARPROC g_pfn_GetFileVersionInfoSizeW    = NULL;
FARPROC g_pfn_GetFileVersionInfoW        = NULL;
FARPROC g_pfn_VerFindFileA               = NULL;
FARPROC g_pfn_VerFindFileW               = NULL;
FARPROC g_pfn_VerInstallFileA            = NULL;
FARPROC g_pfn_VerInstallFileW            = NULL;
FARPROC g_pfn_VerLanguageNameA           = NULL;
FARPROC g_pfn_VerLanguageNameW           = NULL;
FARPROC g_pfn_VerQueryValueA             = NULL;
FARPROC g_pfn_VerQueryValueW             = NULL;

static DWORD WINAPI FallbackStub(void) {
    SetLastError(ERROR_PROC_NOT_FOUND);
    return 0;
}

static FARPROC ResolveExport(HMODULE hMod, const char *name) {
    FARPROC p = GetProcAddress(hMod, name);
    return p ? p : (FARPROC)FallbackStub;
}

static int InitRealVersionDll(void) {
    wchar_t sys_dir[MAX_PATH];
    wchar_t dll_path[MAX_PATH + 32];
    UINT len;
    const wchar_t suffix[] = L"\\version.dll";
    size_t i;

    if (g_real_version != NULL) {
        return 1;
    }

    len = GetSystemDirectoryW(sys_dir, MAX_PATH);
    if (len == 0 || len >= MAX_PATH - 16) {
        return 0;
    }

    for (i = 0; i < len; ++i) {
        dll_path[i] = sys_dir[i];
    }
    for (i = 0; suffix[i] != L'\0'; ++i) {
        dll_path[len + i] = suffix[i];
    }
    dll_path[len + i] = L'\0';

    g_real_version = LoadLibraryW(dll_path);
    if (g_real_version == NULL) {
        return 0;
    }

    g_pfn_GetFileVersionInfoA        = ResolveExport(g_real_version, "GetFileVersionInfoA");
    g_pfn_GetFileVersionInfoByHandle = ResolveExport(g_real_version, "GetFileVersionInfoByHandle");
    g_pfn_GetFileVersionInfoExA      = ResolveExport(g_real_version, "GetFileVersionInfoExA");
    g_pfn_GetFileVersionInfoExW      = ResolveExport(g_real_version, "GetFileVersionInfoExW");
    g_pfn_GetFileVersionInfoSizeA    = ResolveExport(g_real_version, "GetFileVersionInfoSizeA");
    g_pfn_GetFileVersionInfoSizeExA  = ResolveExport(g_real_version, "GetFileVersionInfoSizeExA");
    g_pfn_GetFileVersionInfoSizeExW  = ResolveExport(g_real_version, "GetFileVersionInfoSizeExW");
    g_pfn_GetFileVersionInfoSizeW    = ResolveExport(g_real_version, "GetFileVersionInfoSizeW");
    g_pfn_GetFileVersionInfoW        = ResolveExport(g_real_version, "GetFileVersionInfoW");
    g_pfn_VerFindFileA               = ResolveExport(g_real_version, "VerFindFileA");
    g_pfn_VerFindFileW               = ResolveExport(g_real_version, "VerFindFileW");
    g_pfn_VerInstallFileA            = ResolveExport(g_real_version, "VerInstallFileA");
    g_pfn_VerInstallFileW            = ResolveExport(g_real_version, "VerInstallFileW");
    g_pfn_VerLanguageNameA           = ResolveExport(g_real_version, "VerLanguageNameA");
    g_pfn_VerLanguageNameW           = ResolveExport(g_real_version, "VerLanguageNameW");
    g_pfn_VerQueryValueA             = ResolveExport(g_real_version, "VerQueryValueA");
    g_pfn_VerQueryValueW             = ResolveExport(g_real_version, "VerQueryValueW");
    return 1;
}

BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved) {
    (void)lpvReserved;

    if (fdwReason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(hinstDLL);
        if (!InitRealVersionDll()) {
            return FALSE;
        }
        PatchCore_Start();
    } else if (fdwReason == DLL_PROCESS_DETACH) {
        PatchCore_Stop();
    }
    return TRUE;
}
