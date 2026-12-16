#include <windows.h>
#include <shlobj.h>
#include <wrl.h>
#include <cstdio>
#include <cassert>
#include <set>
using Microsoft::WRL::ComPtr;
#define OK(expr) do{auto hr=(expr);if(FAILED(hr)){printf("line %d: %lx\n",__LINE__,hr);return 1;}}while(0)
int wmain(int argc,wchar_t**argv)
{
    if(argc!=3)return 2;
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
    int count=0,levels=0;
    while(cmd){
        ComPtr<IEnumExplorerCommand> enumerator;
        OK(cmd->EnumSubCommands(&enumerator));
        ComPtr<IExplorerCommand> next;
        int rows=0;
        for(;;){
            ComPtr<IExplorerCommand> sub;
            if(enumerator->Next(1,&sub,nullptr)!=S_OK)break;
            rows++;
            assert(rows<=10 && !next);
            LPWSTR text=nullptr;OK(sub->GetTitle(files.Get(),&text));
            EXPCMDFLAGS flags;OK(sub->GetFlags(&flags));
            if(flags&ECF_HASSUBCOMMANDS){
                assert(rows==10 && !wcscmp(text,L"\u66f4\u591a\u9884\u8bbe"));
                next=sub;
            }else count++;
            CoTaskMemFree(text);
        }
        assert(rows && levels<100);
        printf("PASS modern level %d: %d rows\n",++levels,rows);
        cmd=next;
    }
    assert(levels>=2);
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
    std::set<UINT> ids;
    auto verify=[&](auto&& self,HMENU page)->void{
        int rows=GetMenuItemCount(page);
        assert(rows>0 && rows<=10);
        for(int i=0;i<rows;i++){
            if(auto child=GetSubMenu(page,i))self(self,child);
            else assert(ids.insert(GetMenuItemID(page,i)).second);
        }
    };
    verify(verify,GetSubMenu(menu,0));
    assert(ids.size()==count && *ids.begin()==1 && *ids.rbegin()==count);
    DestroyMenu(menu);
    printf("PASS classic and modern: %d commands each, max 10 rows per menu\n",count);
}
