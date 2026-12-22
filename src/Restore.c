// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

#define UNICODE
#define _UNICODE
#include <windows.h>
#include <shellapi.h>
#include <wchar.h>
static BOOL matches(HWND h,const WCHAR *s) {
    WCHAR n[96];return h&&GetClassNameW(h,n,96)&&!lstrcmpW(n,s);
}
static BOOL list(HWND h){
    HWND p=GetParent(h),root=GetParent(p);
    return matches(h,L"SysListView32")&&matches(p,L"SHELLDLL_DefView")&&(matches(root,L"Progman")||matches(root,L"WorkerW"));
}
int WINAPI WinMain(HINSTANCE a,HINSTANCE b,LPSTR cmd,int state){
    int n=0;WCHAR **v=CommandLineToArgvW(GetCommandLineW(),&n);
    if(!v||n!=6)return 1;
    DWORD pid=wcstoul(v[1],0,10),owner=0;
    HWND bridge=(HWND)(UINT_PTR)wcstoull(v[2],0,10),icons=(HWND)(UINT_PTR)wcstoull(v[3],0,10);
    GetWindowThreadProcessId(bridge,&owner);
    if(!pid||owner!=pid||!list(icons))return 2;
    HANDLE wait[2]={OpenProcess(SYNCHRONIZE,FALSE,pid),OpenEventW(SYNCHRONIZE,FALSE,v[4])};
    HANDLE ready=OpenEventW(EVENT_MODIFY_STATE,FALSE,v[5]);
    if(!wait[0]||!wait[1]||!ready)return 3;
    LocalFree(v);SetEvent(ready);CloseHandle(ready);
    DWORD why=WaitForMultipleObjects(2,wait,FALSE,INFINITE);
    if(why==WAIT_OBJECT_0&&list(icons)){
        if((DWORD)(UINT_PTR)GetPropW(icons,L"Shige.ClipOwner")==pid){
            SetWindowRgn(icons,NULL,TRUE);RemovePropW(icons,L"Shige.ClipOwner");
        }
        if(!IsWindowVisible(icons))ShowWindowAsync(icons,SW_SHOWNA);
    }
    CloseHandle(wait[0]);CloseHandle(wait[1]);return 0;
}
