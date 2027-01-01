/*
 * patch_core.h - Dead Space 3 机器人个性包静音/去授权核心补丁公共接口
 */

#ifndef DS3_BOT_PATCH_CORE_H
#define DS3_BOT_PATCH_CORE_H

/* 在 DllMain(DLL_PROCESS_ATTACH) 调用：校验宿主进程为 deadspace3.exe 后启动一次性后台补丁线程 */
void PatchCore_Start(void);

/* 在 DllMain(DLL_PROCESS_DETACH) 调用：通知后台线程停止 */
void PatchCore_Stop(void);

#endif /* DS3_BOT_PATCH_CORE_H */
