/*
 * version_exports.c - 系统 version.dll 全部 17 个导出函数的纯跳转跳板（无栈帧、零参数假设）
 *
 * 独立于 <windows.h> 编译，避免与 winver.h 原型声明冲突。
 */

typedef void (*PROXY_FN)(void);

extern PROXY_FN g_pfn_GetFileVersionInfoA;
extern PROXY_FN g_pfn_GetFileVersionInfoByHandle;
extern PROXY_FN g_pfn_GetFileVersionInfoExA;
extern PROXY_FN g_pfn_GetFileVersionInfoExW;
extern PROXY_FN g_pfn_GetFileVersionInfoSizeA;
extern PROXY_FN g_pfn_GetFileVersionInfoSizeExA;
extern PROXY_FN g_pfn_GetFileVersionInfoSizeExW;
extern PROXY_FN g_pfn_GetFileVersionInfoSizeW;
extern PROXY_FN g_pfn_GetFileVersionInfoW;
extern PROXY_FN g_pfn_VerFindFileA;
extern PROXY_FN g_pfn_VerFindFileW;
extern PROXY_FN g_pfn_VerInstallFileA;
extern PROXY_FN g_pfn_VerInstallFileW;
extern PROXY_FN g_pfn_VerLanguageNameA;
extern PROXY_FN g_pfn_VerLanguageNameW;
extern PROXY_FN g_pfn_VerQueryValueA;
extern PROXY_FN g_pfn_VerQueryValueW;

__attribute__((dllexport)) void GetFileVersionInfoA(void);
__attribute__((dllexport)) void GetFileVersionInfoByHandle(void);
__attribute__((dllexport)) void GetFileVersionInfoExA(void);
__attribute__((dllexport)) void GetFileVersionInfoExW(void);
__attribute__((dllexport)) void GetFileVersionInfoSizeA(void);
__attribute__((dllexport)) void GetFileVersionInfoSizeExA(void);
__attribute__((dllexport)) void GetFileVersionInfoSizeExW(void);
__attribute__((dllexport)) void GetFileVersionInfoSizeW(void);
__attribute__((dllexport)) void GetFileVersionInfoW(void);
__attribute__((dllexport)) void VerFindFileA(void);
__attribute__((dllexport)) void VerFindFileW(void);
__attribute__((dllexport)) void VerInstallFileA(void);
__attribute__((dllexport)) void VerInstallFileW(void);
__attribute__((dllexport)) void VerLanguageNameA(void);
__attribute__((dllexport)) void VerLanguageNameW(void);
__attribute__((dllexport)) void VerQueryValueA(void);
__attribute__((dllexport)) void VerQueryValueW(void);

__asm__(
    ".text\n"
    ".globl GetFileVersionInfoA\n"        "GetFileVersionInfoA:\n"        "  jmp *g_pfn_GetFileVersionInfoA\n"
    ".globl GetFileVersionInfoByHandle\n" "GetFileVersionInfoByHandle:\n" "  jmp *g_pfn_GetFileVersionInfoByHandle\n"
    ".globl GetFileVersionInfoExA\n"      "GetFileVersionInfoExA:\n"      "  jmp *g_pfn_GetFileVersionInfoExA\n"
    ".globl GetFileVersionInfoExW\n"      "GetFileVersionInfoExW:\n"      "  jmp *g_pfn_GetFileVersionInfoExW\n"
    ".globl GetFileVersionInfoSizeA\n"    "GetFileVersionInfoSizeA:\n"    "  jmp *g_pfn_GetFileVersionInfoSizeA\n"
    ".globl GetFileVersionInfoSizeExA\n"  "GetFileVersionInfoSizeExA:\n"  "  jmp *g_pfn_GetFileVersionInfoSizeExA\n"
    ".globl GetFileVersionInfoSizeExW\n"  "GetFileVersionInfoSizeExW:\n"  "  jmp *g_pfn_GetFileVersionInfoSizeExW\n"
    ".globl GetFileVersionInfoSizeW\n"    "GetFileVersionInfoSizeW:\n"    "  jmp *g_pfn_GetFileVersionInfoSizeW\n"
    ".globl GetFileVersionInfoW\n"        "GetFileVersionInfoW:\n"        "  jmp *g_pfn_GetFileVersionInfoW\n"
    ".globl VerFindFileA\n"               "VerFindFileA:\n"               "  jmp *g_pfn_VerFindFileA\n"
    ".globl VerFindFileW\n"               "VerFindFileW:\n"               "  jmp *g_pfn_VerFindFileW\n"
    ".globl VerInstallFileA\n"            "VerInstallFileA:\n"            "  jmp *g_pfn_VerInstallFileA\n"
    ".globl VerInstallFileW\n"            "VerInstallFileW:\n"            "  jmp *g_pfn_VerInstallFileW\n"
    ".globl VerLanguageNameA\n"           "VerLanguageNameA:\n"           "  jmp *g_pfn_VerLanguageNameA\n"
    ".globl VerLanguageNameW\n"           "VerLanguageNameW:\n"           "  jmp *g_pfn_VerLanguageNameW\n"
    ".globl VerQueryValueA\n"             "VerQueryValueA:\n"             "  jmp *g_pfn_VerQueryValueA\n"
    ".globl VerQueryValueW\n"             "VerQueryValueW:\n"             "  jmp *g_pfn_VerQueryValueW\n"
);
