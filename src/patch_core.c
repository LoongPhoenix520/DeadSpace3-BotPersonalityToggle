/*
 * patch_core.c - Dead Space 3 机器人个性包（Bot Personality Pack）去授权 & 禁联机语音广播核心实现
 *
 * 供 version.dll、dsound.dll 与 DS3NoBotPersonality.asi 三份产物共享。
 * 全程静默运行，不生成任何日志文件。
 *
 * 实现机制：
 *   仅当宿主进程为 deadspace3.exe 时启动一次性后台线程，等待 SolidShield 壳解密完成并校验特征码：
 *   1. 补丁 A（源头去授权）：将 EA 授权标签映射表中指向 "DS3:PDLC_BOTPERSONALITY" 的指针偏移 +1
 *      指向 "S3:PDLC_BOTPERSONALITY"，使游戏判定该 DLC 未授权（并兜底清理全局解锁表 0xF55179A2 的 0x100 位）。
 *   2. 补丁 B（阻止联机语音广播）：将 PlayBotVoiceLine (0x005EF2C6) 处未授权分支的跳转目标
 *      由 0x005EF2E6 (74 1E) 改为 0x005EF308 (74 40)，直接返回，不再向联机队友广播脏位 0x100000
 *      （4 位台词编号），避免已购 DLC 的联机队友屏幕继续弹出你的机器人语音与字幕。
 */

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <string.h>
#include "patch_core.h"

#define RVA_VOICE_SIG          0x001EF2BAUL /* 0x005EF2BA: mov eax, [esi+0x6a4]; shr eax,4; push edi; test al,1; je +0x1E */
#define VOICE_JE_DISP_OFFSET   13UL         /* 0x005EF2C7: 0x1E -> 0x40 (skip 0x100000 co-op voice broadcast) */
#define VOICE_EPILOGUE_OFFSET  0x4EUL       /* 0x005EF308: pop edi; pop esi; pop ebx; pop ebp; ret 4 */

#define RVA_ENTITLEMENT_SLOT7  0x00CCBF74UL /* 0x010CBF74: "DS3:PDLC_BOTPERSONALITY" */
#define RVA_UNLOCK_MGR_PTR     0x00DD19DCUL /* 0x011D19DC: g_pUnlockManager */

#define HASH_BOT_PERSONALITY   0xF55179A2UL
#define MAGIC_DOT_KEY          0x79656B2EUL /* ".key" */

static volatile LONG g_started  = 0;
static volatile LONG g_stopping = 0;

static const BYTE kVoiceSig[14] = {
    0x8B, 0x86, 0xA4, 0x06, 0x00, 0x00, /* mov eax, dword ptr [esi + 0x6a4] */
    0xC1, 0xE8, 0x04,                   /* shr eax, 4 */
    0x57,                               /* push edi */
    0xA8, 0x01,                         /* test al, 1 */
    0x74, 0x1E                          /* je +0x1E (0x005EF2E6) */
};

static const BYTE kVoiceSigPatched[14] = {
    0x8B, 0x86, 0xA4, 0x06, 0x00, 0x00,
    0xC1, 0xE8, 0x04,
    0x57,
    0xA8, 0x01,
    0x74, 0x40                          /* je +0x40 (0x005EF308) */
};

static const BYTE kVoiceEpilogue[7] = {
    0x5F, 0x5E, 0x5B, 0x5D, 0xC2, 0x04, 0x00 /* pop edi; pop esi; pop ebx; pop ebp; ret 4 */
};

static int IsPageReadable(uintptr_t addr, size_t len) {
    MEMORY_BASIC_INFORMATION mbi;
    uintptr_t cur = addr;
    uintptr_t end = addr + len;

    if (addr < 0x10000UL || end < addr) {
        return 0;
    }

    while (cur < end) {
        DWORD p;
        if (VirtualQuery((LPCVOID)cur, &mbi, sizeof(mbi)) != sizeof(mbi)) {
            return 0;
        }
        if (mbi.State != MEM_COMMIT) {
            return 0;
        }
        p = mbi.Protect & 0xFF;
        if ((mbi.Protect & PAGE_GUARD) ||
            (p != PAGE_READONLY &&
             p != PAGE_READWRITE &&
             p != PAGE_WRITECOPY &&
             p != PAGE_EXECUTE_READ &&
             p != PAGE_EXECUTE_READWRITE &&
             p != PAGE_EXECUTE_WRITECOPY)) {
            return 0;
        }
        cur = (uintptr_t)mbi.BaseAddress + mbi.RegionSize;
    }
    return 1;
}

static int SafeStrEq(uintptr_t ptr, const char *expected) {
    size_t n = strlen(expected) + 1;
    if (!IsPageReadable(ptr, n)) {
        return 0;
    }
    return memcmp((const void *)ptr, expected, n) == 0;
}

static int IsTargetProcessDeadSpace3(void) {
    wchar_t path[MAX_PATH];
    DWORD len = GetModuleFileNameW(NULL, path, MAX_PATH);
    const wchar_t *base = path;
    const wchar_t target[] = L"deadspace3.exe";
    size_t i;

    if (len == 0 || len >= MAX_PATH) {
        return 0;
    }
    for (i = 0; i < len; ++i) {
        if (path[i] == L'\\' || path[i] == L'/') {
            base = &path[i + 1];
        }
    }
    for (i = 0; target[i] != L'\0'; ++i) {
        wchar_t c = base[i];
        if (c >= L'A' && c <= L'Z') {
            c = (wchar_t)(c + (L'a' - L'A'));
        }
        if (c != target[i]) {
            return 0;
        }
    }
    return base[i] == L'\0';
}

static int GetPeSectionRange(uintptr_t base, const char *sec_name, uintptr_t *out_start, size_t *out_size) {
    IMAGE_DOS_HEADER *dos;
    IMAGE_NT_HEADERS32 *nt;
    IMAGE_SECTION_HEADER *secs;
    WORD i;

    if (!IsPageReadable(base, sizeof(IMAGE_DOS_HEADER))) {
        return 0;
    }
    dos = (IMAGE_DOS_HEADER *)base;
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) {
        return 0;
    }
    if (!IsPageReadable(base + (uintptr_t)dos->e_lfanew, sizeof(IMAGE_NT_HEADERS32))) {
        return 0;
    }
    nt = (IMAGE_NT_HEADERS32 *)(base + (uintptr_t)dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE) {
        return 0;
    }

    secs = IMAGE_FIRST_SECTION(nt);
    for (i = 0; i < nt->FileHeader.NumberOfSections; ++i) {
        char name_buf[9];
        memcpy(name_buf, secs[i].Name, 8);
        name_buf[8] = '\0';
        if (strcmp(name_buf, sec_name) == 0) {
            size_t sz = secs[i].Misc.VirtualSize;
            if (sz < secs[i].SizeOfRawData) {
                sz = secs[i].SizeOfRawData;
            }
            *out_start = base + secs[i].VirtualAddress;
            *out_size = sz;
            return 1;
        }
    }
    return 0;
}

static uintptr_t FindVoiceSigAddress(uintptr_t base, int allow_scan) {
    uintptr_t fast = base + RVA_VOICE_SIG;
    uintptr_t sec_start = 0;
    size_t sec_size = 0;
    uintptr_t cur;
    uintptr_t limit;

    if (IsPageReadable(fast, VOICE_EPILOGUE_OFFSET + sizeof(kVoiceEpilogue))) {
        if ((memcmp((const void *)fast, kVoiceSig, sizeof(kVoiceSig)) == 0 ||
             memcmp((const void *)fast, kVoiceSigPatched, sizeof(kVoiceSigPatched)) == 0) &&
            memcmp((const void *)(fast + VOICE_EPILOGUE_OFFSET), kVoiceEpilogue, sizeof(kVoiceEpilogue)) == 0) {
            return fast;
        }
    }

    if (!allow_scan) {
        return 0;
    }
    if (!GetPeSectionRange(base, ".text", &sec_start, &sec_size)) {
        return 0;
    }
    if (sec_size <= VOICE_EPILOGUE_OFFSET + sizeof(kVoiceEpilogue)) {
        return 0;
    }

    limit = sec_start + sec_size - (VOICE_EPILOGUE_OFFSET + sizeof(kVoiceEpilogue));
    for (cur = sec_start; cur < limit; cur += 0x1000) {
        size_t chunk = (limit - cur > 0x1000) ? 0x1000 : (limit - cur);
        size_t off;
        if (!IsPageReadable(cur, chunk + VOICE_EPILOGUE_OFFSET + sizeof(kVoiceEpilogue))) {
            continue;
        }
        for (off = 0; off < chunk; ++off) {
            uintptr_t p = cur + off;
            if (*(const BYTE *)p == 0x8B &&
                *(const BYTE *)(p + 1) == 0x86 &&
                memcmp((const void *)p, kVoiceSig, sizeof(kVoiceSig)) == 0 &&
                memcmp((const void *)(p + VOICE_EPILOGUE_OFFSET), kVoiceEpilogue, sizeof(kVoiceEpilogue)) == 0) {
                return p;
            }
        }
    }
    return 0;
}

static uintptr_t FindEntitlementSlotAddress(uintptr_t base) {
    uintptr_t fast = base + RVA_ENTITLEMENT_SLOT7;
    uintptr_t sec_start = 0;
    size_t sec_size = 0;
    uintptr_t cur;
    uintptr_t limit;

    if (IsPageReadable(fast, 8)) {
        uintptr_t p7 = *(const uintptr_t *)fast;
        uintptr_t p8 = *(const uintptr_t *)(fast + 4);
        if ((SafeStrEq(p7, "DS3:PDLC_BOTPERSONALITY") || SafeStrEq(p7, "S3:PDLC_BOTPERSONALITY")) &&
            SafeStrEq(p8, "DS3:PDLC_BOTACCELERATOR")) {
            return fast;
        }
    }

    if (!GetPeSectionRange(base, ".data", &sec_start, &sec_size) || sec_size < 16) {
        return 0;
    }

    limit = sec_start + sec_size - 8;
    for (cur = sec_start; cur < limit; cur += 4) {
        uintptr_t p7, p8;
        if ((cur & 0xFFF) == 0 && !IsPageReadable(cur, 0x1000)) {
            cur += 0xFFC;
            continue;
        }
        p7 = *(const uintptr_t *)cur;
        p8 = *(const uintptr_t *)(cur + 4);
        if (p7 >= base && p8 >= base &&
            SafeStrEq(p7, "DS3:PDLC_BOTPERSONALITY") &&
            SafeStrEq(p8, "DS3:PDLC_BOTACCELERATOR")) {
            return cur;
        }
    }
    return 0;
}

static int PatchVoiceBroadcast(uintptr_t voice_sig_addr) {
    BYTE *disp = (BYTE *)(voice_sig_addr + VOICE_JE_DISP_OFFSET);
    DWORD old_prot = 0;

    if (*disp == 0x40) {
        return 1;
    }
    if (*disp != 0x1E) {
        return 0;
    }
    if (!VirtualProtect(disp, 1, PAGE_EXECUTE_READWRITE, &old_prot)) {
        return 0;
    }
    *disp = 0x40;
    VirtualProtect(disp, 1, old_prot, &old_prot);
    FlushInstructionCache(GetCurrentProcess(), disp, 1);
    return 1;
}

static int PatchEntitlementTag(uintptr_t slot_addr) {
    uintptr_t *slot = (uintptr_t *)slot_addr;
    uintptr_t cur_ptr = *slot;
    DWORD old_prot = 0;

    if (SafeStrEq(cur_ptr, "S3:PDLC_BOTPERSONALITY")) {
        return 1;
    }
    if (!SafeStrEq(cur_ptr, "DS3:PDLC_BOTPERSONALITY")) {
        return 0;
    }
    if (!VirtualProtect(slot, sizeof(uintptr_t), PAGE_READWRITE, &old_prot)) {
        return 0;
    }
    /* 偏移 +1 指向游戏自身 .rdata 里的 "S3:PDLC_BOTPERSONALITY"，既永不匹配 EA 标签又绝无悬空指针风险 */
    *slot = cur_ptr + 1;
    VirtualProtect(slot, sizeof(uintptr_t), old_prot, &old_prot);
    return 1;
}

static void ClearUnlockBitIfAlreadySet(uintptr_t base) {
    uintptr_t mgr_ptr_addr = base + RVA_UNLOCK_MGR_PTR;
    uintptr_t mgr;
    uintptr_t vec_data;
    DWORD vec_cnt;
    DWORD i;

    if (!IsPageReadable(mgr_ptr_addr, 4)) {
        return;
    }
    mgr = *(const uintptr_t *)mgr_ptr_addr;
    if (mgr < 0x10000UL || !IsPageReadable(mgr, 0x130)) {
        return;
    }
    /* 校验对象标识 "+0x0C == '.key'" */
    if (*(const DWORD *)(mgr + 0x0C) != MAGIC_DOT_KEY) {
        return;
    }

    vec_data = *(const uintptr_t *)(mgr + 0x124);
    vec_cnt  = *(const DWORD *)(mgr + 0x128);
    if (vec_data < 0x10000UL || vec_cnt == 0 || vec_cnt > 128) {
        return;
    }
    if (!IsPageReadable(vec_data, (size_t)vec_cnt * 20)) {
        return;
    }

    for (i = 0; i < vec_cnt; ++i) {
        uintptr_t entry = vec_data + (uintptr_t)i * 20;
        DWORD h = *(const DWORD *)(entry + 0x0C);
        if (h == HASH_BOT_PERSONALITY) {
            DWORD *flags = (DWORD *)(entry + 0x10);
            if ((*flags & 0x100UL) != 0) {
                *flags &= ~0x100UL;
            }
            break;
        }
    }
}

static DWORD WINAPI PatchWorkerThread(LPVOID param) {
    uintptr_t base = (uintptr_t)GetModuleHandleW(NULL);
    uintptr_t voice_addr = 0;
    uintptr_t slot_addr = 0;
    DWORD start_tick = GetTickCount();
    int allow_scan = 0;

    (void)param;

    /* 轮询等待 SolidShield 壳将 .text 解密完毕（最长 30 秒，正常仅需数毫秒） */
    while (!g_stopping) {
        DWORD elapsed = GetTickCount() - start_tick;
        if (elapsed >= 500) {
            allow_scan = 1;
        }
        voice_addr = FindVoiceSigAddress(base, allow_scan);
        if (voice_addr != 0) {
            break;
        }
        if (elapsed >= 30000) {
            return 0;
        }
        Sleep(5);
    }

    if (g_stopping || voice_addr == 0) {
        return 0;
    }

    /* 应用补丁 B（阻止联机语音广播）与补丁 A（源头去授权） */
    PatchVoiceBroadcast(voice_addr);

    slot_addr = FindEntitlementSlotAddress(base);
    if (slot_addr != 0) {
        PatchEntitlementTag(slot_addr);
    }

    /* 二次复核与兜底清理（防止极端启动竞态） */
    Sleep(200);
    if (!g_stopping) {
        PatchVoiceBroadcast(voice_addr);
        if (slot_addr != 0) {
            PatchEntitlementTag(slot_addr);
        }
        ClearUnlockBitIfAlreadySet(base);
    }

    return 0;
}

void PatchCore_Start(void) {
    if (!IsTargetProcessDeadSpace3()) {
        return;
    }
    if (InterlockedCompareExchange(&g_started, 1, 0) != 0) {
        return;
    }
    HANDLE hThread = CreateThread(NULL, 0, PatchWorkerThread, NULL, 0, NULL);
    if (hThread != NULL) {
        CloseHandle(hThread);
    }
}

void PatchCore_Stop(void) {
    InterlockedExchange(&g_stopping, 1);
}
