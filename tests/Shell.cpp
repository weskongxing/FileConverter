#include <windows.h>
#include <shlobj.h>
#include <wrl.h>
#include <cstdio>
#include <cassert>
using Microsoft::WRL::ComPtr;
#define OK(expr) do{auto hr=(expr);if(FAILED(hr)){printf("line %d: %lx\n",__LINE__,hr);return 1;}}while(0)
int wmain(int argc,wchar_t**argv)
{
    if(argc<3||argc>4)return 2;
    bool convert=argc==4 && !wcscmp(argv[3],L"convert");
    bool compact=argc==4 && !convert,more=false;
    OK(CoInitializeEx(nullptr,COINIT_APARTMENTTHREADED));
    HMODULE shell=LoadLibraryW(argv[1]);
    assert(shell);
    auto factory=(decltype(&DllGetClassObject))GetProcAddress(shell,"DllGetClassObject");
    assert(factory);
    CLSID id;
    OK(CLSIDFromString(L"{49C80154-91CB-4235-89B3-3961765A77AB}",&id));
    ComPtr<IClassFactory> fc;
    OK(factory(id,IID_PPV_ARGS(&fc)));
    ComPtr<IExplorerCommand> cmd;
    OK(fc->CreateInstance(nullptr,IID_PPV_ARGS(&cmd)));
    ComPtr<IShellItem> file;
    OK(SHCreateItemFromParsingName(argv[2],nullptr,IID_PPV_ARGS(&file)));
    ComPtr<IShellItemArray> files;
    OK(SHCreateShellItemArrayFromShellItem(file.Get(),IID_PPV_ARGS(&files)));
    EXPCMDSTATE state;
    OK(cmd->GetState(files.Get(),TRUE,&state));
    assert(state==ECS_ENABLED);
    ComPtr<IEnumExplorerCommand> enumerator;
    OK(cmd->EnumSubCommands(&enumerator));
    int count=0;bool png=false;
    for(;;){
        ComPtr<IExplorerCommand> sub;
        if(enumerator->Next(1,&sub,nullptr)!=S_OK)break;
        EXPCMDFLAGS flags;
        OK(sub->GetFlags(&flags));
        assert(!(flags & ECF_HASSUBCOMMANDS));
        LPWSTR text=nullptr;OK(sub->GetTitle(files.Get(),&text));
        if(compact && count==12)assert(!wcscmp(text,L"配置转换预设…"));
        if(!wcscmp(text,L"To Jpg")){
            if(convert && !png)OK(sub->Invoke(files.Get(),nullptr));
            png=true;
        }
        if(!wcscmp(text,L"\u66f4\u591a") || !wcscmp(text,L"More")){
            assert(count==13 && compact);
            more=true;
            if(!wcscmp(argv[3],L"invoke"))OK(sub->Invoke(files.Get(),nullptr));
        }
        assert(!wcschr(text,L'/'));
        CoTaskMemFree(text);count++;
    }
    assert(compact?(more && count==14):(count>10 && png));printf("PASS modern menu: %d entries\n",count);
    OK(CLSIDFromString(L"{B2334A3F-0758-4ADA-BA84-6C0211EB27C4}",&id));
    fc.Reset();OK(factory(id,IID_PPV_ARGS(&fc)));
    ComPtr<IShellExtInit> init;
    OK(fc->CreateInstance(nullptr,IID_PPV_ARGS(&init)));
    ComPtr<IDataObject> data;
    OK(files->BindToHandler(nullptr,BHID_DataObject,IID_PPV_ARGS(&data)));
    OK(init->Initialize(nullptr,data.Get(),nullptr));
    ComPtr<IContextMenu> classic;
    OK(init.As(&classic));
    auto menu=CreatePopupMenu();
    auto used=classic->QueryContextMenu(menu,0,1,10000,CMF_NORMAL);
    assert(GetMenuItemCount(menu)==1 && HRESULT_CODE(used)==count);
    if(compact){
        WCHAR title[32]{};
        assert(GetMenuStringW(GetSubMenu(menu,0),14,title,32,MF_BYCOMMAND));
        assert(!wcscmp(title,L"\u66f4\u591a") || !wcscmp(title,L"More"));
    }
    DestroyMenu(menu);printf("PASS classic menu: %d entries\n",count);
}
