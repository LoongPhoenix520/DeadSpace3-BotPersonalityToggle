/*
 * dsound_proxy.c - 独立代理 DLL 备用槽位（dsound.dll）
 *
 * 当游戏目录已被第三方 version.dll 占用时作为无冲突备用槽位使用：
 *   1. 采用首次调用导出函数时延迟加载系统 SysWOW64\dsound.dll（不在 DllMain 中 LoadLibrary），
 *      彻底规避 COM / WinMM 依赖引发的 Loader Lock 风险。
 *   2. 导出表序数（1..12）在 build.ps1 中原地对齐 SysWOW64\dsound.dll 原始序数，
 *      确保按名称或按序数导入（如 @1 DirectSoundCreate、@11 DirectSoundCreate8）均 100% 透明转发。
 *   3. 共享 patch_core.c 核心补丁逻辑，全程静默无日志。
 */

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include "patch_core.h"

#define DS_E_FAIL ((HRESULT)0x80004005L)

static CRITICAL_SECTION g_dsound_cs;
static volatile LONG    g_dsound_cs_ready = 0;
static volatile LONG    g_dsound_loaded   = 0;
static HMODULE          g_real_dsound     = NULL;

FARPROC g_pfn_DirectSoundCreate            = NULL;
FARPROC g_pfn_DirectSoundEnumerateA        = NULL;
FARPROC g_pfn_DirectSoundEnumerateW        = NULL;
FARPROC g_pfn_DllCanUnloadNow              = NULL;
FARPROC g_pfn_DllGetClassObject            = NULL;
FARPROC g_pfn_DirectSoundCaptureCreate     = NULL;
FARPROC g_pfn_DirectSoundCaptureEnumerateA = NULL;
FARPROC g_pfn_DirectSoundCaptureEnumerateW = NULL;
FARPROC g_pfn_GetDeviceID                  = NULL;
FARPROC g_pfn_DirectSoundFullDuplexCreate  = NULL;
FARPROC g_pfn_DirectSoundCreate8           = NULL;
FARPROC g_pfn_DirectSoundCaptureCreate8    = NULL;

/* 按 stdcall 真实参数个数兜底，防止极端加载失败时栈不平衡 */
static HRESULT WINAPI DsFallback0(void) { return DS_E_FAIL; }
static HRESULT WINAPI DsFallback2(void *a, void *b) { (void)a; (void)b; return DS_E_FAIL; }
static HRESULT WINAPI DsFallback3(void *a, void *b, void *c) { (void)a; (void)b; (void)c; return DS_E_FAIL; }
static HRESULT WINAPI DsFallback10(void *a, void *b, void *c, void *d, void *e,
                                   void *f, void *g, void *h, void *i, void *j) {
    (void)a; (void)b; (void)c; (void)d; (void)e;
    (void)f; (void)g; (void)h; (void)i; (void)j;
    return DS_E_FAIL;
}

static FARPROC ResolveDsExport(HMODULE hMod, const char *name, FARPROC fallback) {
    FARPROC p = hMod ? GetProcAddress(hMod, name) : NULL;
    return p ? p : fallback;
}

static void InitRealDsoundDllLocked(void) {
    wchar_t sys_dir[MAX_PATH];
    wchar_t dll_path[MAX_PATH + 32];
    UINT len;
    const wchar_t suffix[] = L"\\dsound.dll";
    size_t i;

    if (g_dsound_loaded) {
        return;
    }

    len = GetSystemDirectoryW(sys_dir, MAX_PATH);
    if (len > 0 && len < MAX_PATH - 16) {
        for (i = 0; i < len; ++i) {
            dll_path[i] = sys_dir[i];
        }
        for (i = 0; suffix[i] != L'\0'; ++i) {
            dll_path[len + i] = suffix[i];
        }
        dll_path[len + i] = L'\0';
        g_real_dsound = LoadLibraryW(dll_path);
    }

    g_pfn_DirectSoundCreate            = ResolveDsExport(g_real_dsound, "DirectSoundCreate",            (FARPROC)DsFallback3);
    g_pfn_DirectSoundEnumerateA        = ResolveDsExport(g_real_dsound, "DirectSoundEnumerateA",        (FARPROC)DsFallback2);
    g_pfn_DirectSoundEnumerateW        = ResolveDsExport(g_real_dsound, "DirectSoundEnumerateW",        (FARPROC)DsFallback2);
    g_pfn_DllCanUnloadNow              = ResolveDsExport(g_real_dsound, "DllCanUnloadNow",              (FARPROC)DsFallback0);
    g_pfn_DllGetClassObject            = ResolveDsExport(g_real_dsound, "DllGetClassObject",            (FARPROC)DsFallback3);
    g_pfn_DirectSoundCaptureCreate     = ResolveDsExport(g_real_dsound, "DirectSoundCaptureCreate",     (FARPROC)DsFallback3);
    g_pfn_DirectSoundCaptureEnumerateA = ResolveDsExport(g_real_dsound, "DirectSoundCaptureEnumerateA", (FARPROC)DsFallback2);
    g_pfn_DirectSoundCaptureEnumerateW = ResolveDsExport(g_real_dsound, "DirectSoundCaptureEnumerateW", (FARPROC)DsFallback2);
    g_pfn_GetDeviceID                  = ResolveDsExport(g_real_dsound, "GetDeviceID",                  (FARPROC)DsFallback2);
    g_pfn_DirectSoundFullDuplexCreate  = ResolveDsExport(g_real_dsound, "DirectSoundFullDuplexCreate",  (FARPROC)DsFallback10);
    g_pfn_DirectSoundCreate8           = ResolveDsExport(g_real_dsound, "DirectSoundCreate8",           (FARPROC)DsFallback3);
    g_pfn_DirectSoundCaptureCreate8    = ResolveDsExport(g_real_dsound, "DirectSoundCaptureCreate8",    (FARPROC)DsFallback3);

    InterlockedExchange(&g_dsound_loaded, 1);
}

/* 由 src/dsound_exports.c 的延迟跳板在首次调用时触发 */
void EnsureRealDsoundDll(void) {
    if (InterlockedCompareExchange(&g_dsound_loaded, 0, 0) != 0) {
        return;
    }
    if (g_dsound_cs_ready) {
        EnterCriticalSection(&g_dsound_cs);
        InitRealDsoundDllLocked();
        LeaveCriticalSection(&g_dsound_cs);
    } else {
        InitRealDsoundDllLocked();
    }
}

BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved) {
    if (fdwReason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(hinstDLL);
        InitializeCriticalSection(&g_dsound_cs);
        InterlockedExchange(&g_dsound_cs_ready, 1);
        PatchCore_Start();
    } else if (fdwReason == DLL_PROCESS_DETACH) {
        PatchCore_Stop();
        if (lpvReserved == NULL && InterlockedExchange(&g_dsound_cs_ready, 0) != 0) {
            DeleteCriticalSection(&g_dsound_cs);
        }
    }
    return TRUE;
}
