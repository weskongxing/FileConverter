// File Converter Explorer integration, GPL-3.0
#define NOMINMAX
#include <windows.h>
#include <shlobj.h>
#include <shlwapi.h>
#include <wrl.h>
#include <filesystem>
#include <fstream>
#include <string>
#include <vector>
#include <set>
#include <map>
#include <algorithm>
#include <shellapi.h>
using namespace Microsoft::WRL;
using namespace std;
namespace fs=std::filesystem;
using Classic=RuntimeClassFlags<ClassicCom>;
static HMODULE module;
static const CLSID modern={0x49c80154,0x91cb,0x4235,{0x89,0xb3,0x39,0x61,0x76,0x5a,0x77,0xab}};
static const CLSID legacy={0xb2334a3f,0x0758,0x4ada,{0xba,0x84,0x6c,0x02,0x11,0xeb,0x27,0xc4}};
static fs::path folder(){
    wchar_t name[32768]{};
    GetModuleFileNameW(module,name,32768);
    return fs::path(name).parent_path();
}
static fs::path home(){
    PWSTR dir=nullptr;
    if(FAILED(SHGetKnownFolderPath(FOLDERID_LocalAppData,KF_FLAG_DEFAULT,nullptr,&dir)))return {};
    fs::path path(dir);CoTaskMemFree(dir);
    return path/L"weskongxing"/L"FileConverter";
}
constexpr UINT menuRows=10;
struct Entry{wstring name;bool enabled;bool more=false;};
static vector<wstring> paths(IShellItemArray* items){
    vector<wstring> files;
    DWORD n=0;
    if(items)items->GetCount(&n);
    for(DWORD i=0;i<n;i++){
        ComPtr<IShellItem> item;PWSTR path=nullptr;
        if(SUCCEEDED(items->GetItemAt(i,&item))&&SUCCEEDED(item->GetDisplayName(SIGDN_FILESYSPATH,&path))){
            files.emplace_back(path);CoTaskMemFree(path);
        }
    }
    return files;
}
static vector<Entry> options(const vector<wstring>& files){
    set<wstring> types;
    for(auto& path:files){
        auto ext=fs::path(path).extension().wstring();
        if(ext.size()>1){CharLowerBuffW(ext.data(),(DWORD)ext.size());types.insert(ext.substr(1));}
    }
    if(types.empty())return {};
    auto root=home();
    if(root.empty())return {};
    ifstream f(root/L"menu.tsv",ios::binary|ios::ate);
    if(!f)f=ifstream(folder()/L"default.tsv",ios::binary|ios::ate);
    if(!f)return {};
    auto size=(streamoff)f.tellg();
    if(size<2||size>4194304||size%2)return {};
    wstring data(size/2,L' ');f.seekg(0);
    if(!f.read((char*)data.data(),size))return {};
    vector<Entry> result;
    wistringstream input(data.substr(data[0]==0xfeff?1:0));wstring line;
    while(getline(input,line)){
        if(!line.empty()&&line.back()==L'\r')line.pop_back();
        auto sep=line.find(L'\t');
        if(sep==wstring::npos)continue;
        auto name=line.substr(0,sep);
        if(name.empty()||name.find_first_of(L"\"\\")!=wstring::npos)continue;
        auto list=L","+line.substr(sep+1)+L",";
        int hits=0;
        for(auto& ext:types)if(list.find(L","+ext+L",")!=wstring::npos)hits++;
        if(hits)result.push_back({name,hits==(int)types.size()});
    }
    if(!result.empty())result.push_back({L"",true});
    return result;
}
static HRESULT launch(const wstring& name,const vector<wstring>& files){
    auto exe=folder()/L"FileConverter.exe";
    wstring cmd=L"\""+exe.wstring()+L"\" ";
    if(name.empty())cmd+=L"--settings";
    else {
        if(files.empty())return E_INVALIDARG;
        cmd+=L"--conversion-preset \""+name+L"\"";
        auto prefix=cmd;
        for(auto& path:files)cmd+=L" \""+path+L"\"";
        if(cmd.size()>=8000){
            auto base=home();if(base.empty())return E_FAIL;
            auto tmp=base/L"Requests";error_code ec;fs::create_directories(tmp,ec);if(ec)return E_FAIL;
            GUID g{};wchar_t id[40];if(FAILED(CoCreateGuid(&g)))return E_FAIL;
            StringFromGUID2(g,id,40);
            auto file=tmp/(wstring(id)+L".txt");
            ofstream out(file,ios::binary);
            wchar_t bom=0xfeff;out.write((char*)&bom,2);
            for(auto& path:files){out.write((char*)path.data(),path.size()*2);out.write((char*)L"\n",2);}
            out.close();if(!out)return E_FAIL;
            cmd=prefix+L" --input-files \""+file.wstring()+L"\"";
        }
    }
    STARTUPINFOW si{sizeof(si)};PROCESS_INFORMATION pi{};
    if(!CreateProcessW(exe.c_str(),cmd.data(),nullptr,nullptr,FALSE,0,nullptr,folder().c_str(),&si,&pi))return HRESULT_FROM_WIN32(GetLastError());
    CloseHandle(pi.hThread);CloseHandle(pi.hProcess);return S_OK;
}
struct Enumerator final:RuntimeClass<Classic,IEnumExplorerCommand>{
    vector<ComPtr<IExplorerCommand>> commands;size_t pos=0;
    HRESULT STDMETHODCALLTYPE Next(ULONG n,IExplorerCommand** out,ULONG* count)override{
        if(!out||(!count&&n!=1))return E_POINTER;
        ULONG i=0;while(i<n&&pos<commands.size())commands[pos++].CopyTo(&out[i++]);
        if(count)*count=i;return i==n?S_OK:S_FALSE;
    }
    HRESULT STDMETHODCALLTYPE Skip(ULONG n)override{auto old=pos;pos=min(pos+n,commands.size());return pos-old==n?S_OK:S_FALSE;}
    HRESULT STDMETHODCALLTYPE Reset()override{pos=0;return S_OK;}
    HRESULT STDMETHODCALLTYPE Clone(IEnumExplorerCommand** out)override{
        auto copy=Make<Enumerator>();copy->commands=commands;copy->pos=pos;return copy.CopyTo(out);
    }
};
struct MenuRow{
    wstring label;
    UINT id;
    bool enabled;
    vector<MenuRow> children;
};
static HMENU buildMenu(const vector<MenuRow>& rows){
    auto top=CreatePopupMenu(),page=top;
    for(size_t i=0;i<rows.size();i++){
        if(GetMenuItemCount(page)==menuRows-1 && i+1<rows.size()){
            auto next=CreatePopupMenu();
            AppendMenuW(page,MF_POPUP,(UINT_PTR)next,L"更多预设");
            page=next;
        }
        auto& row=rows[i];
        if(row.children.empty())
            AppendMenuW(page,MF_STRING|(row.enabled?0:MF_GRAYED),row.id,row.label.c_str());
        else AppendMenuW(page,MF_POPUP,(UINT_PTR)buildMenu(row.children),row.label.c_str());
    }
    return top;
}
// Hosts that invoke the overflow command instead of expanding it get a native popup.
static HRESULT showRemaining(const vector<Entry>& entries,const vector<wstring>& files){
    POINT pt{};
    if(entries.empty()||!GetCursorPos(&pt))return E_FAIL;
    vector<MenuRow> rows;
    for(auto& e:entries)rows.push_back({e.name.empty()?L"配置转换预设…":e.name,UINT(rows.size()+1),e.enabled,{}});
    HWND owner=CreateWindowExW(WS_EX_TOOLWINDOW,L"STATIC",L"",WS_POPUP,0,0,0,0,nullptr,nullptr,module,nullptr);
    if(!owner)return E_FAIL;
    auto menu=buildMenu(rows);
    SetForegroundWindow(owner);
    UINT id=TrackPopupMenuEx(menu,TPM_RETURNCMD|TPM_NONOTIFY|TPM_RIGHTBUTTON,pt.x,pt.y,owner,nullptr);
    DestroyMenu(menu);
    DestroyWindow(owner);
    return id && id<=entries.size() && entries[id-1].enabled?launch(entries[id-1].name,files):S_OK;
}
struct Command final:RuntimeClass<Classic,IExplorerCommand>{
    bool root=true;Entry entry{L"",true};vector<Entry> menu;
    HRESULT STDMETHODCALLTYPE GetTitle(IShellItemArray*,PWSTR* out)override{
        wstring label=root?L"File Converter":entry.more?L"更多预设":entry.name.empty()?L"配置转换预设…":entry.name;
        for(size_t p=0;(p=label.find(L'/',p))!=wstring::npos;p+=3)label.replace(p,1,L" › ");
        return SHStrDupW(label.c_str(),out);
    }
    HRESULT STDMETHODCALLTYPE GetIcon(IShellItemArray*,PWSTR* out)override{
        if(!root&&GetFileAttributesW((home()/L"hide-icons").c_str())!=INVALID_FILE_ATTRIBUTES){*out=nullptr;return E_NOTIMPL;}
        return SHStrDupW(((folder()/L"FileConverter.exe").wstring()+L",0").c_str(),out);
    }
    HRESULT STDMETHODCALLTYPE GetToolTip(IShellItemArray*,PWSTR* out)override{*out=nullptr;return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetCanonicalName(GUID* g)override{*g=root?modern:GUID_NULL;return S_OK;}
    HRESULT STDMETHODCALLTYPE GetState(IShellItemArray* items,BOOL,EXPCMDSTATE* state)override{
        if(root){menu=options(paths(items));
            *state=menu.empty()?ECS_HIDDEN:ECS_ENABLED;}
        else *state=entry.enabled?ECS_ENABLED:ECS_DISABLED;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE Invoke(IShellItemArray* items,IBindCtx*)override{
        if(root||!entry.enabled)return E_FAIL;return entry.more?showRemaining(menu,paths(items)):launch(entry.name,paths(items));
    }
    HRESULT STDMETHODCALLTYPE GetFlags(EXPCMDFLAGS* flags)override{*flags=(root||entry.more)?ECF_HASSUBCOMMANDS:ECF_DEFAULT;return S_OK;}
    HRESULT STDMETHODCALLTYPE EnumSubCommands(IEnumExplorerCommand** out)override{
        *out=nullptr;if(!root&&!entry.more)return E_NOTIMPL;
        auto list=Make<Enumerator>();
        for(size_t i=0;i<menu.size();i++){
            auto c=Make<Command>();c->root=false;
            if(i==menuRows-1 && menu.size()>menuRows){
                c->entry={L"",true,true};
                c->menu.assign(menu.begin()+i,menu.end());
                list->commands.push_back(c);
                break;
            }
            c->entry=menu[i];
            list->commands.push_back(c);
        }
        return list.CopyTo(out);
    }
};
struct Legacy final:RuntimeClass<Classic,IShellExtInit,IContextMenu>{
    vector<wstring> files;vector<Entry> entries;
    HRESULT STDMETHODCALLTYPE Initialize(PCIDLIST_ABSOLUTE,IDataObject* data,HKEY)override{
        ComPtr<IShellItemArray> items;
        if(!data||FAILED(SHCreateShellItemArrayFromDataObject(data,IID_PPV_ARGS(&items))))return E_INVALIDARG;
        files=paths(items.Get());entries=options(files);return S_OK;
    }
    HRESULT STDMETHODCALLTYPE QueryContextMenu(HMENU parent,UINT index,UINT first,UINT last,UINT flags)override{
        if((flags&CMF_DEFAULTONLY)||entries.empty())return S_OK;
        vector<MenuRow> rows;
        UINT count=0;
        for(auto& e:entries){
            if(first+count>last)break;
            auto target=&rows;
            size_t start=0,slash;
            while((slash=e.name.find(L'/',start))!=wstring::npos){
                auto folder=e.name.substr(start,slash-start);
                auto it=find_if(target->begin(),target->end(),[&](auto& r){return !r.children.empty()&&r.label==folder;});
                if(it==target->end()){
                    target->push_back({folder,0,true,{}});
                    it=target->end()-1;
                }
                target=&it->children;
                start=slash+1;
            }
            target->push_back({e.name.empty()?L"配置转换预设…":e.name.substr(start),first+count++,e.enabled,{}});
        }
        auto top=buildMenu(rows);
        bool original=RegGetValueW(HKEY_CURRENT_USER,L"Software\\FileConverter",L"Path",RRF_RT_REG_SZ,nullptr,nullptr,nullptr)==ERROR_SUCCESS;
        InsertMenuW(parent,index,MF_BYPOSITION|MF_POPUP,(UINT_PTR)top,original?L"File Converter (WinUI 3)":L"File Converter");
        return MAKE_HRESULT(SEVERITY_SUCCESS,0,count);
    }
    HRESULT STDMETHODCALLTYPE InvokeCommand(CMINVOKECOMMANDINFO* info)override{
        auto i=LOWORD(info->lpVerb);
        if(HIWORD(info->lpVerb)||i>=entries.size()||!entries[i].enabled)return E_INVALIDARG;
        return launch(entries[i].name,files);
    }
    HRESULT STDMETHODCALLTYPE GetCommandString(UINT_PTR,UINT,UINT*,LPSTR,UINT)override{return E_NOTIMPL;}
};
struct Factory final:RuntimeClass<Classic,IClassFactory>{
    bool old=false;
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer,REFIID iid,void** out)override{
        if(outer)return CLASS_E_NOAGGREGATION;
        if(old)return Make<Legacy>().CopyTo(iid,out);
        return Make<Command>().CopyTo(iid,out);
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL yes)override{
        auto& m=Module<InProc>::GetModule();if(yes)m.IncrementObjectCount();else m.DecrementObjectCount();return S_OK;
    }
};
BOOL WINAPI DllMain(HINSTANCE h,DWORD reason,LPVOID){
    if(reason==DLL_PROCESS_ATTACH){module=h;Module<InProc>::Create();}
    return TRUE;
}
STDAPI DllGetClassObject(REFCLSID c,REFIID iid,void** out){
    if(c!=modern&&c!=legacy)return CLASS_E_CLASSNOTAVAILABLE;
    auto f=Make<Factory>();f->old=c==legacy;return f.CopyTo(iid,out);
}
STDAPI DllCanUnloadNow(){return Module<InProc>::GetModule().GetObjectCount()?S_FALSE:S_OK;}
