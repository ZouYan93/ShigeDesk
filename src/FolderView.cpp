// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

#define UNICODE
#define _UNICODE
#include <windows.h>
#include <shlobj.h>
#include <shobjidl.h>
#include <shlguid.h>
#include <exdisp.h>
#include <servprov.h>
#include <stdio.h>
#include <vector>
#include <string>
#include <memory>
#include <algorithm>
template<class T> struct P {
 T *v=nullptr;
 ~P(){if(v)v->Release();}
 T* operator->(){return v;}
};
static HRESULT openDesktop(IFolderView2** view) {
    P<IShellWindows> windows;
    HRESULT hr=CoCreateInstance(CLSID_ShellWindows,nullptr,CLSCTX_LOCAL_SERVER,IID_PPV_ARGS(&windows.v));
    if(FAILED(hr))return hr;
    VARIANT empty={};long hwnd;
    P<IDispatch> dispatch;
    hr=windows->FindWindowSW(&empty,&empty,SWC_DESKTOP,&hwnd,SWFO_NEEDDISPATCH,&dispatch.v);
    if(hr!=S_OK||!dispatch.v)return E_NOINTERFACE;
    P<IServiceProvider> services;
    if(FAILED(hr=dispatch->QueryInterface(IID_PPV_ARGS(&services.v))))return hr;
    P<IShellBrowser> browser;
    if(FAILED(hr=services->QueryService(SID_STopLevelBrowser,IID_PPV_ARGS(&browser.v))))return hr;
    P<IShellView> shellView;
    if(FAILED(hr=browser->QueryActiveShellView(&shellView.v)))return hr;
    return shellView->QueryInterface(IID_PPV_ARGS(view));
}
struct Item {POINT pt; int kind; WCHAR name[1024];};
extern "C" __declspec(dllexport) int inventory(Item* output,int slots,POINT *spacing,DWORD *flags){
    P<IFolderView2> fv;
    if(FAILED(openDesktop(&fv.v)))return -1;
    int n=0;
    if(FAILED(fv->ItemCount(SVGIO_ALLVIEW,&n))||n>slots)return -2;
    if(FAILED(fv->GetSpacing(spacing))||FAILED(fv->GetCurrentFolderFlags(flags)))return -3;
    for(int i=0;i<n;i++){
        PITEMID_CHILD pidl=nullptr;
        if(FAILED(fv->Item(i,&pidl))||!pidl)continue;
        HRESULT hr=fv->GetItemPosition(pidl,&output[i].pt);
        CoTaskMemFree(pidl);
        if(FAILED(hr))continue;
        P<IShellItem> item;
        if(FAILED(fv->GetItem(i,IID_PPV_ARGS(&item.v))))continue;
        PWSTR text=nullptr;
        if(SUCCEEDED(item->GetDisplayName(SIGDN_FILESYSPATH,&text)))output[i].kind=1;
        else if(SUCCEEDED(item->GetDisplayName(SIGDN_DESKTOPABSOLUTEPARSING,&text)))output[i].kind=2;
        if(text){lstrcpynW(output[i].name,text,1024);CoTaskMemFree(text);}
    }
    return n;
}
typedef void(__stdcall *Emit)(const WCHAR*,int,int,int);
extern "C" __declspec(dllexport) int readView(Emit cb,POINT* step,DWORD* flags){
    std::unique_ptr<Item[]> arr(new Item[2048]());
    int count=inventory(arr.get(),2048,step,flags);
    if(count<0)return count;
    for(int i=0;i<count;i++)if(arr[i].name[0])cb(arr[i].name,arr[i].kind,arr[i].pt.x,arr[i].pt.y);
    return count;
}
extern "C" __declspec(dllexport) int positionItems(int count,const WCHAR** paths,POINT* positions){
    if(count<1||count>2048)return -1;
    P<IFolderView2> fv;
    DWORD flags=0;int n=0;
    if(FAILED(openDesktop(&fv.v))||FAILED(fv->GetCurrentFolderFlags(&flags))||
       (flags&FWF_AUTOARRANGE)||FAILED(fv->ItemCount(SVGIO_ALLVIEW,&n)))return -2;
    std::vector<PCUITEMID_CHILD> items;
    std::vector<POINT> pts;
    for(int i=0;i<n;i++){
        P<IShellItem> item;
        if(FAILED(fv->GetItem(i,IID_PPV_ARGS(&item.v))))continue;
        PWSTR text=nullptr;
        if(FAILED(item->GetDisplayName(SIGDN_FILESYSPATH,&text)))continue;
        for(int k=0;k<count;k++)if(lstrcmpiW(text,paths[k])==0){
            PITEMID_CHILD pidl=nullptr;
            if(SUCCEEDED(fv->Item(i,&pidl))&&pidl){
                items.push_back(pidl);pts.push_back(positions[k]);
            }
            break;
        }
        CoTaskMemFree(text);
    }
    HRESULT result=items.empty()?S_OK:fv->SelectAndPositionItems((UINT)items.size(),items.data(),pts.data(),SVSI_POSITIONITEM|SVSI_NOSTATECHANGE|SVSI_NOTAKEFOCUS);
    for(auto i:items)CoTaskMemFree((void*)i);
    return SUCCEEDED(result)?(int)items.size():-3;
}
static HRESULT getItems(int count,const WCHAR **paths,IShellItemArray **array){
    if(count<=0||count>4096)return E_INVALIDARG;
    std::vector<PCIDLIST_ABSOLUTE> ids;
    HRESULT hr=S_OK;
    for(int k=0;k<count;k++){
        PIDLIST_ABSOLUTE id=nullptr;
        hr=SHParseDisplayName(paths[k],nullptr,&id,0,nullptr);
        if(FAILED(hr))break;
        ids.push_back(id);
    }
    if(SUCCEEDED(hr))hr=SHCreateShellItemArrayFromIDLists((UINT)ids.size(),ids.data(),array);
    for(auto id:ids)CoTaskMemFree((void*)id);
    return hr;
}
extern "C" __declspec(dllexport) int transfer(HWND owner,int count,const WCHAR **paths,const WCHAR* directory,int move){
    P<IShellItemArray> items;P<IShellItem> destination;P<IFileOperation> op;
    HRESULT hr=getItems(count,paths,&items.v);
    if(SUCCEEDED(hr))hr=SHCreateItemFromParsingName(directory,nullptr,IID_PPV_ARGS(&destination.v));
    if(SUCCEEDED(hr))hr=CoCreateInstance(CLSID_FileOperation,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&op.v));
    if(SUCCEEDED(hr))hr=op->SetOperationFlags(FOF_ALLOWUNDO|FOF_NOCONFIRMMKDIR|FOF_RENAMEONCOLLISION);
    if(SUCCEEDED(hr)&&owner)op->SetOwnerWindow(owner);
    if(SUCCEEDED(hr))hr=move?op->MoveItems(items.v,destination.v):op->CopyItems(items.v,destination.v);
    if(SUCCEEDED(hr))hr=op->PerformOperations();
    BOOL aborted=FALSE;
    if(SUCCEEDED(hr))op->GetAnyOperationsAborted(&aborted);
    return FAILED(hr)?(int)hr:aborted?1:0;
}
extern "C" __declspec(dllexport) int startFileDrag(HWND owner,int count,const WCHAR** paths,int allowMove){
    P<IShellItemArray> items;P<IDataObject> data;
    HRESULT hr=getItems(count,paths,&items.v);
    if(SUCCEEDED(hr))hr=items->BindToHandler(nullptr,BHID_DataObject,IID_PPV_ARGS(&data.v));
    if(FAILED(hr))return -1;
    P<IDragSourceHelper> helper;
    if(SUCCEEDED(CoCreateInstance(CLSID_DragDropHelper,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&helper.v)))){
        SHFILEINFOW file={};
        if(SHGetFileInfoW(paths[0],0,&file,sizeof(file),SHGFI_ICON|SHGFI_LARGEICON)){
            HDC windowDC=GetDC(owner);
            int side=MulDiv(52,GetDeviceCaps(windowDC,LOGPIXELSX),96);ReleaseDC(owner,windowDC);
            HDC dc=CreateCompatibleDC(nullptr);BITMAPINFO info={};
            info.bmiHeader={sizeof(BITMAPINFOHEADER),side,-side,1,32,BI_RGB};
            void* bits=nullptr;
            HBITMAP bm=CreateDIBSection(dc,&info,DIB_RGB_COLORS,&bits,nullptr,0);
            if(bm){
                HGDIOBJ prev=SelectObject(dc,bm);
                DrawIconEx(dc,0,0,file.hIcon,side,side,0,nullptr,DI_NORMAL);
                GdiFlush();SelectObject(dc,prev);
                SHDRAGIMAGE image={{side,side},{side/2,side/2},bm,CLR_NONE};
                if(FAILED(helper->InitializeFromBitmap(&image,data.v)))DeleteObject(bm);
            }
            DeleteDC(dc);DestroyIcon(file.hIcon);
        }
    }
    // The diagnostic branch runs before the modal OLE drag loop and never sends input.
    if(allowMove==-1){
        FORMATETC format={CF_HDROP,nullptr,DVASPECT_CONTENT,-1,TYMED_HGLOBAL};
        int ok=SUCCEEDED(data->QueryGetData(&format))?1:0;
        format.cfFormat=(CLIPFORMAT)RegisterClipboardFormatW(L"DragImageBits");
        STGMEDIUM bytes={};
        if(SUCCEEDED(data->GetData(&format,&bytes))){
            if(GlobalSize(bytes.hGlobal)>sizeof(SHDRAGIMAGE))ok|=2;
            ReleaseStgMedium(&bytes);
        }
        return ok;
    }
    DWORD effect=0;
    hr=SHDoDragDrop(owner,data.v,nullptr,DROPEFFECT_COPY|DROPEFFECT_LINK|(allowMove?DROPEFFECT_MOVE:0),&effect);
    return FAILED(hr)?-1:(int)effect;
}
