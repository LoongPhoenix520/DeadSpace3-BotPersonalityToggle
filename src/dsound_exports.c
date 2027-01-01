/*
 * dsound_exports.c - 系统 dsound.dll 全部 12 个导出函数的延迟初始化纯跳转跳板
 *
 * 独立于 <windows.h> 编译，避免与 dsound.h 原型声明冲突。
 * 热路径：仅 1 条 cmp + jne + jmp，不破坏任何通用寄存器与栈帧；
 * 冷路径（首次调用）：保存 eax/ecx/edx，调用 EnsureRealDsoundDll() 延迟加载 SysWOW64\dsound.dll，再尾跳。
 */

typedef void (*PROXY_FN)(void);

extern void EnsureRealDsoundDll(void);

extern PROXY_FN g_pfn_DirectSoundCreate;
extern PROXY_FN g_pfn_DirectSoundEnumerateA;
extern PROXY_FN g_pfn_DirectSoundEnumerateW;
extern PROXY_FN g_pfn_DllCanUnloadNow;
extern PROXY_FN g_pfn_DllGetClassObject;
extern PROXY_FN g_pfn_DirectSoundCaptureCreate;
extern PROXY_FN g_pfn_DirectSoundCaptureEnumerateA;
extern PROXY_FN g_pfn_DirectSoundCaptureEnumerateW;
extern PROXY_FN g_pfn_GetDeviceID;
extern PROXY_FN g_pfn_DirectSoundFullDuplexCreate;
extern PROXY_FN g_pfn_DirectSoundCreate8;
extern PROXY_FN g_pfn_DirectSoundCaptureCreate8;

__attribute__((dllexport)) void DirectSoundCreate(void);
__attribute__((dllexport)) void DirectSoundEnumerateA(void);
__attribute__((dllexport)) void DirectSoundEnumerateW(void);
__attribute__((dllexport)) void DllCanUnloadNow(void);
__attribute__((dllexport)) void DllGetClassObject(void);
__attribute__((dllexport)) void DirectSoundCaptureCreate(void);
__attribute__((dllexport)) void DirectSoundCaptureEnumerateA(void);
__attribute__((dllexport)) void DirectSoundCaptureEnumerateW(void);
__attribute__((dllexport)) void GetDeviceID(void);
__attribute__((dllexport)) void DirectSoundFullDuplexCreate(void);
__attribute__((dllexport)) void DirectSoundCreate8(void);
__attribute__((dllexport)) void DirectSoundCaptureCreate8(void);

#define DS_LAZY_TRAMPOLINE(name) \
    ".globl " #name "\n" \
    #name ":\n" \
    "  cmpl $0, g_pfn_" #name "\n" \
    "  jne .L_go_" #name "\n" \
    "  pushl %eax\n" \
    "  pushl %ecx\n" \
    "  pushl %edx\n" \
    "  call EnsureRealDsoundDll\n" \
    "  popl %edx\n" \
    "  popl %ecx\n" \
    "  popl %eax\n" \
    ".L_go_" #name ":\n" \
    "  jmp *g_pfn_" #name "\n"

__asm__(
    ".text\n"
    DS_LAZY_TRAMPOLINE(DirectSoundCreate)
    DS_LAZY_TRAMPOLINE(DirectSoundEnumerateA)
    DS_LAZY_TRAMPOLINE(DirectSoundEnumerateW)
    DS_LAZY_TRAMPOLINE(DllCanUnloadNow)
    DS_LAZY_TRAMPOLINE(DllGetClassObject)
    DS_LAZY_TRAMPOLINE(DirectSoundCaptureCreate)
    DS_LAZY_TRAMPOLINE(DirectSoundCaptureEnumerateA)
    DS_LAZY_TRAMPOLINE(DirectSoundCaptureEnumerateW)
    DS_LAZY_TRAMPOLINE(GetDeviceID)
    DS_LAZY_TRAMPOLINE(DirectSoundFullDuplexCreate)
    DS_LAZY_TRAMPOLINE(DirectSoundCreate8)
    DS_LAZY_TRAMPOLINE(DirectSoundCaptureCreate8)
);
