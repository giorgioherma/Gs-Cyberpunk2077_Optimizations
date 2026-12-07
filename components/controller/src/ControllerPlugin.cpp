#include "ControllerGate.hpp"
#include <RED4ext/RED4ext.hpp>
#include <Windows.h>
#include <bcrypt.h>
#include <shellapi.h>
#include <intrin.h>
#include <array>
#include <atomic>
#include <cstring>
#include <cstdio>
#include <filesystem>
#include <fstream>
#include <vector>

namespace {
using gcet::controller::Record;
struct RecordArray { Record* data; std::uint32_t capacity,count; };
static_assert(sizeof(RecordArray)==16 && offsetof(RecordArray,count)==12);
using Append=void(*)(RecordArray*,const RecordArray*);
Append original{};
void* target{};
using XRead=DWORD(WINAPI*)(DWORD,void*);
using PSRead=std::int32_t(*)(std::int32_t,void*);
XRead xOriginal{};
PSRead psOriginal{};
void* xTarget{};void* psTarget{};
const void* xReturn{};const void* psReturn{};
std::atomic<bool> admitted{false};
const void* workerReturn{};
const RED4ext::v1::Sdk* ownerSdk{};
RED4ext::v1::PluginHandle owner{};
thread_local gcet::controller::Gate gate{};
void Log(const char* message) {
    if(ownerSdk && ownerSdk->logger && ownerSdk->logger->Info)
        ownerSdk->logger->Info(owner,message);
}
using namespace gcet::controller;
void LogNotice(const GateNotice& n) {
    const char* state=n.event==GateEvent::Sleep?"DORMANT":
        n.event==GateEvent::Wake?"AWAKE":"SUPPRESSING";
    char msg[192]{};
    std::snprintf(msg,sizeof msg,"G-Controller %s backend=%s slot=%u discarded=%llu reason=%s",
        state,n.backend==Backend::XInput?"XInput":"PS",n.slot,
        static_cast<unsigned long long>(n.discarded),n.reason);
    Log(msg);
}
void ObserveSample(const Sample& s) {
    gate.Observe(s,GetTickCount64(),LogNotice);
}
__declspec(noinline) DWORD WINAPI XReadHook(DWORD index,void* packet) {
    const bool ours=_ReturnAddress()==xReturn;
    const auto result=xOriginal(index,packet);
    if(ours && admitted.load(std::memory_order_acquire))
        ObserveSample(DecodeXInput(index,static_cast<const unsigned char*>(packet),result));
    return result;
}
__declspec(noinline) std::int32_t PSReadHook(std::int32_t index,void* packet) {
    const bool ours=_ReturnAddress()==psReturn;
    const auto result=psOriginal(index,packet);
    if(ours && admitted.load(std::memory_order_acquire))
        ObserveSample(DecodePlayStation(static_cast<std::uint32_t>(index),
            static_cast<const unsigned char*>(packet),result));
    return result;
}
bool RelativeCall(const unsigned char* base,std::uintptr_t site,std::uintptr_t targetRva) {
    if(base[site]!=0xe8) return false;
    std::int32_t delta{};std::memcpy(&delta,base+site+1,sizeof delta);
    return static_cast<std::int64_t>(site)+5+delta==static_cast<std::int64_t>(targetRva);
}
bool ExactImage(HMODULE game,const std::filesystem::path& path) {
    // Private ABI admission, not a mod-version or source hash lock.
    constexpr std::array<unsigned char,32> expected{
        0xa7,0xde,0x82,0x94,0x5c,0x03,0xe0,0x41,0xfc,0x73,0x39,0xfc,0xf9,0x06,0x62,0x24,0xd9,0x8d,0xb2,0xf5,0xd8,0x0f,0xea,0x50,0xf7,0x94,0x7b,0xb3,0x50,0xa6,0x09,0x91};
    std::ifstream file(path,std::ios::binary|std::ios::ate);
    if(!file || file.tellg()!=std::streamoff(59945608)) return false;
    std::vector<unsigned char> bytes(59945608);
    file.seekg(0);
    if(!file.read(reinterpret_cast<char*>(bytes.data()),static_cast<std::streamsize>(bytes.size()))) return false;
    BCRYPT_ALG_HANDLE alg{};
    if(BCryptOpenAlgorithmProvider(&alg,BCRYPT_SHA256_ALGORITHM,nullptr,0)!=0) return false;
    std::array<unsigned char,32> digest{};
    const auto status=BCryptHash(alg,nullptr,0,bytes.data(),static_cast<ULONG>(bytes.size()),
        digest.data(),static_cast<ULONG>(digest.size()));
    BCryptCloseAlgorithmProvider(alg,0);
    if(status!=0 || digest!=expected) return false;
    const auto* base=reinterpret_cast<const unsigned char*>(game);
    constexpr unsigned char appendEntry[]{0x48,0x89,0x5c,0x24,0x08,0x48,0x89,0x74,0x24,0x10,0x48,0x89,0x7c,0x24,0x18};
    constexpr unsigned char workerCall[]{0xe8,0x71,0x06,0x00,0x00};
    constexpr unsigned char xReadCall[]{0xff,0x15,0xbf,0xb9,0x7f,0x02};
    constexpr unsigned char stride[]{0x49,0xc1,0xe1,0x06};
    constexpr unsigned char constructorFields[]{0xc7,0x43,0xd8,0x01,0x00,0x00,0x00,0x48,0x89,0x53,0xe0,0x4c,0x89,0x4b,0xe8};
    return std::memcmp(base+0x2929a7,stride,sizeof stride)==0 &&
           std::memcmp(base+0xd0efd8,constructorFields,sizeof constructorFields)==0 &&
           std::memcmp(base+0x292970,appendEntry,sizeof appendEntry)==0 &&
           std::memcmp(base+0x2922fa,workerCall,sizeof workerCall)==0 &&
           RelativeCall(base,0x21aef80,0x1a289b0) &&
           std::memcmp(base+0x29240b,xReadCall,sizeof xReadCall)==0;
}
bool HasIgnoreFlag() {
    int argc=0;
    auto argv=CommandLineToArgvW(GetCommandLineW(),&argc);
    if(!argv) return true; // do not activate with uncertain launch state
    bool found=false;
    for(int i=1;i<argc;++i) if(_wcsicmp(argv[i],L"-ignoreGamepads")==0) found=true;
    LocalFree(argv);
    return found;
}
bool ReadBypass() {
    HMODULE self{};
    if(!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|
        GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,reinterpret_cast<LPCWSTR>(&ReadBypass),&self)) return true;
    wchar_t path[32768];
    const auto n=GetModuleFileNameW(self,path,static_cast<DWORD>(std::size(path)));
    if(!n || n>=std::size(path)) return true;
    const auto ini=std::filesystem::path(path).parent_path()/L"G-Controller.ini";
    return GetPrivateProfileIntW(L"Controller",L"KeepEnabled",0,ini.c_str())!=0;
}

// A single hook at the existing append helper. Only the exact controller
// worker callsite is eligible, under the engine's existing queue lock.
// Every other caller (including Raw Input and the consumer) is unchanged.
// Borrow contiguous runs rather than making an extra array or allocating.
__declspec(noinline) void AppendHook(RecordArray* dest,const RecordArray* src) {
    if(!admitted.load(std::memory_order_acquire) || _ReturnAddress()!=workerReturn || !src || !dest || !src->data ||
       src->count>src->capacity || src->count==0) {
        original(dest,src);
        return;
    }
    const Record* begin=nullptr;
    std::uint32_t count=0;
    auto flush=[&] {
        if(count) {
            RecordArray view{const_cast<Record*>(begin),count,count};
            original(dest,begin==src->data && count==src->count?src:&view);
            begin=nullptr;count=0;
        }
    };
    auto forward=[&](const Record& r) {
        if(count && &r!=begin+count) flush();
        if(!count) begin=&r;
        ++count;
    };
    auto copy=[&](const Record& r) {
        flush();
        Record value=r;
        RecordArray view{&value,1,1};
        original(dest,&view);
    };
    gate.ProcessBatch(src->data,src->count,GetTickCount64(),forward,copy,LogNotice);
    flush();
}
}
RED4EXT_C_EXPORT bool RED4EXT_CALL Main(RED4ext::v1::PluginHandle handle,
    RED4ext::v1::EMainReason reason,const RED4ext::v1::Sdk* sdk) {
    if(reason==RED4ext::v1::EMainReason::Load) {
        ownerSdk=sdk;owner=handle;
        try {
            if(ReadBypass()) {Log("G-Controller: global KeepEnabled, vanilla input");return true;}
            if(HasIgnoreFlag()) {Log("G-Controller: launch flag present; hook not installed");return true;}
            const auto game=GetModuleHandleW(nullptr);
            wchar_t path[32768];
            const auto n=game?GetModuleFileNameW(game,path,static_cast<DWORD>(std::size(path))):0;
            if(!n || n>=std::size(path) || !ExactImage(game,path) ||
                !sdk || !sdk->hooking || !sdk->hooking->Attach) {
                Log("G-Controller: exact CP2.31 admission refused; vanilla input");return true;
            }
            const auto base=reinterpret_cast<std::uintptr_t>(game);
            workerReturn=reinterpret_cast<const void*>(base+0x2922ff);
            xReturn=reinterpret_cast<const void*>(base+0x292411);
            psReturn=reinterpret_cast<const void*>(base+0x21aef85);
            auto* candidate=reinterpret_cast<void*>(base+0x292970);
            auto* psCandidate=reinterpret_cast<void*>(base+0x1a289b0);
            void* xCandidate{};std::memcpy(&xCandidate,reinterpret_cast<const void*>(base+0x2a8ddd0),sizeof xCandidate);
            const auto xModule=GetModuleHandleW(L"xinput9_1_0.dll");
            if(!xModule || xCandidate!=reinterpret_cast<void*>(GetProcAddress(xModule,"XInputGetState")) ||
                !sdk->hooking->Detach) {
                Log("G-Controller: sample import admission refused; vanilla input");return true;
            }
            auto attach=[&](void* site,void* hook,void** trampoline,void*& saved) {
                if(!sdk->hooking->Attach(handle,site,hook,trampoline)) return false;
                saved=site;return true;
            };
            auto rollback=[&]() {
                for(auto** saved:{&target,&psTarget,&xTarget})
                    if(*saved && sdk->hooking->Detach(handle,*saved)) *saved=nullptr;
            };
            if(!attach(xCandidate,reinterpret_cast<void*>(&XReadHook),reinterpret_cast<void**>(&xOriginal),xTarget) ||
               !attach(psCandidate,reinterpret_cast<void*>(&PSReadHook),reinterpret_cast<void**>(&psOriginal),psTarget) ||
               !attach(candidate,reinterpret_cast<void*>(&AppendHook),reinterpret_cast<void**>(&original),target)) {
                rollback();Log("G-Controller: hook admission refused; vanilla input");return true;
            }
            admitted.store(true,std::memory_order_release);
            Log("G-Controller: automatic input gate admitted; 8000ms idle; awake on input; KeepEnabled=1 bypass");
        } catch(...) {
            Log("G-Controller: startup failed; vanilla input");
        }
    } else if(reason==RED4ext::v1::EMainReason::Unload) {
        admitted.store(false,std::memory_order_release);
        if(sdk && sdk->hooking && sdk->hooking->Detach) {
            for(auto** saved:{&target,&psTarget,&xTarget}) {
                if(*saved && !sdk->hooking->Detach(handle,*saved)) return false;
                *saved=nullptr;
            }
        }
        ownerSdk=nullptr;
    }
    return true;
}
RED4EXT_C_EXPORT void RED4EXT_CALL Query(RED4ext::v1::PluginInfo* info) {
    info->name=L"G-Controller";info->author=L"GCO";
    info->version=RED4EXT_V1_SEMVER(0,1,0);
    info->runtime=RED4EXT_V1_RUNTIME_VERSION_2_31;
    info->sdk=RED4EXT_V1_SDK_VERSION_CURRENT;
}
RED4EXT_C_EXPORT std::uint32_t RED4EXT_CALL Supports() {return RED4EXT_API_VERSION_1;}
