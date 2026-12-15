#include <windows.h>
#include <UIAutomation.h>
#include <wrl.h>
#include <cstdio>
#include <initializer_list>
using namespace Microsoft::WRL;
int wmain(int argc,wchar_t** argv){
    if(argc!=2)return 2;
    auto hwnd=(HWND)_wcstoui64(argv[1],nullptr,10);
    SetProcessDPIAware();
    CoInitializeEx(nullptr,COINIT_MULTITHREADED);
    ComPtr<IUIAutomation> u;
    if(FAILED(CoCreateInstance(CLSID_CUIAutomation8,nullptr,CLSCTX_INPROC_SERVER,IID_PPV_ARGS(&u))))return 3;
    ComPtr<IUIAutomationElement> window;
    if(FAILED(u->ElementFromHandle(hwnd,&window)))return 4;
    ComPtr<IUIAutomationCondition> condition;
    VARIANT v{};v.vt=VT_I4;v.lVal=UIA_ListItemControlTypeId;
    u->CreateTrueCondition(&condition);
    ComPtr<IUIAutomationElementArray> items;
    window->FindAll(TreeScope_Descendants,condition.Get(),&items);
    if(!items)return 5;
    int length=0;items->get_Length(&length);printf("count %d\n",length);
    for(int i=0;i<length;i++){
        ComPtr<IUIAutomationElement> el;items->GetElement(i,&el);BSTR s=nullptr;el->get_CurrentName(&s);
        bool match=s&&wcsstr(s,L"FC-menu-probe-5271"); if(match){ CONTROLTYPEID type=0;el->get_CurrentControlType(&type);printf("found sample type %d\n",type);match=type==UIA_ListItemControlTypeId||type==UIA_DataItemControlTypeId;}SysFreeString(s);
        if(!match)continue;
        ComPtr<IUIAutomationElement3> item;
        if(FAILED(el.As(&item)))return 6;
        ComPtr<IUIAutomationSelectionItemPattern> sel;
        if(SUCCEEDED(el->GetCurrentPatternAs(UIA_SelectionItemPatternId,IID_PPV_ARGS(&sel)))&&sel)sel->Select();
        SetForegroundWindow(hwnd);Sleep(400);
        POINT point,old;BOOL valid=FALSE;el->GetClickablePoint(&point,&valid);
        if(!valid||GetAncestor(WindowFromPoint(point),GA_ROOT)!=hwnd){printf("test window occluded\n");return 9;}
        GetCursorPos(&old);SetCursorPos(point.x,point.y);
        INPUT events[2]={};events[0].type=events[1].type=INPUT_MOUSE;
        events[0].mi.dwFlags=MOUSEEVENTF_RIGHTDOWN;events[1].mi.dwFlags=MOUSEEVENTF_RIGHTUP;
        SendInput(2,events,sizeof(INPUT));Sleep(1350);
        ComPtr<IUIAutomationTreeWalker> walker; u->get_ControlViewWalker(&walker);
        bool found=false,more=false,inside=false;ComPtr<IUIAutomationElement> overflow;
        for(int dy:{160,290,395}){
            POINT here{point.x+96,point.y+dy};
            ComPtr<IUIAutomationElement> elem;u->ElementFromPoint(here,&elem);
            for(int n=0;elem&&n<5;n++){
                BSTR name=nullptr;
                elem->get_CurrentClassName(&name);
                if(name){wprintf(L"%s ",name);SysFreeString(name);}
                ComPtr<IUIAutomationElement> child;
                walker->GetFirstChildElement(elem.Get(),&child);
                for(int j=0;child&&j<60;j++){
                    BSTR label=nullptr;child->get_CurrentName(&label);
                    if(label){
                        if(wcsstr(label,L"应用扩展")||wcsstr(label,L"App extensions"))overflow=child;
                        BSTR type=nullptr;child->get_CurrentClassName(&type);
                        if(type&&wcscmp(type,L"AppBarButton")==0){
                            char data[512]{};
                            if(WideCharToMultiByte(CP_UTF8,0,label,-1,data,sizeof(data),nullptr,nullptr))printf("[%s]",data);
                        }
                        SysFreeString(type);
                        if(wcsstr(label,L"File Converter"))found=true;
                        if(wcsstr(label,L"更多选项")||wcsstr(label,L"more options"))more=true;
                        SysFreeString(label);
                    }
                    ComPtr<IUIAutomationElement> next;walker->GetNextSiblingElement(child.Get(),&next);child=next;
                }
                if((found||overflow)&&more)break;
                ComPtr<IUIAutomationElement> parent;walker->GetParentElement(elem.Get(),&parent);elem=parent;
            }
            if((found||overflow)&&more)break;
        }
        printf("File Converter=%d More options=%d\n",found,more);
        if (!found && overflow) {
            ComPtr<IUIAutomationExpandCollapsePattern> expand;
            if(SUCCEEDED(overflow->GetCurrentPatternAs(UIA_ExpandCollapsePatternId,IID_PPV_ARGS(&expand)))&&expand)expand->Expand();
            else {POINT c;BOOL ok=FALSE;overflow->GetClickablePoint(&c,&ok);if(ok)SetCursorPos(c.x,c.y);}
            Sleep(1250);
            ComPtr<IUIAutomationElement> pop;u->GetFocusedElement(&pop);
            for(int k=0;pop&&k<5;k++){
                ComPtr<IUIAutomationElement> child;
                walker->GetFirstChildElement(pop.Get(),&child);
                for(int j=0;child&&j<70;j++){
                    BSTR label=nullptr;child->get_CurrentName(&label);
                    if(label && wcsstr(label,L"File Converter"))inside=true;
                    SysFreeString(label);
                    ComPtr<IUIAutomationElement> next;walker->GetNextSiblingElement(child.Get(),&next);child=next;
                }
                ComPtr<IUIAutomationElement> parent;walker->GetParentElement(pop.Get(),&parent);pop=parent;
            }
            printf("in App extensions=%d\n",inside);
        }
        SetCursorPos(old.x,old.y);
        return (found && more) || inside ? 0 : 10;
    }
    return 7;
}
