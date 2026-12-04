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
const void* workerReturn{};
const RED4ext::v1::Sdk* ownerSdk{};
RED4ext::v1::PluginHandle owner{};
// Written once before hook admission; read only on a worker's first use.
std::atomic<bool> initiallyEnabled{false};
thread_local gcet::controller::Gate gate{initiallyEnabled.load(std::memory_order_relaxed)};
void Log(const char* message) {
    if(ownerSdk && ownerSdk->logger && ownerSdk->logger->Info)
        ownerSdk->logger->Info(owner,message);
}
bool ExactImage(HMODULE game,const std::filesystem::path& path) {
    // Private ABI admission, not a mod-version or source hash lock.
    constexpr std::array<unsigned char,32> expected{
        0xd3,0x6e,0x74,0xc4,0x75,0x92,0xe9,0xc6,0x56,0xae,0x25,0x00,0x78,0xcb,0x40,0xb2,
        0xbe,0x63,0xc7,0x82,0xaf,0x5b,0xfb,0xef,0xf2,0x28,0x0d,0x43,0xe6,0x53,0xfa,0xb4};
    std::ifstream file(path,std::ios::binary|std::ios::ate);
    if(!file || file.tellg()!=std::streamoff(66704848)) return false;
    std::vector<unsigned char> bytes(66704848);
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
    constexpr unsigned char workerCall[]{0xe8,0x1b,0xf0,0xff,0xff};
    return std::memcmp(base+0x5D4C38,appendEntry,sizeof appendEntry)==0 &&
           std::memcmp(base+0x5D5C18,workerCall,sizeof workerCall)==0;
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
struct StartupSettings { bool bypass{}, startEnabled{}; };
StartupSettings ReadSettings() {
    HMODULE self{};
    if(!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|
        GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,reinterpret_cast<LPCWSTR>(&ReadSettings),&self)) return {true,true};
    wchar_t path[32768];
    const auto n=GetModuleFileNameW(self,path,static_cast<DWORD>(std::size(path)));
    if(!n || n>=std::size(path)) return {true,true};
    const auto ini=std::filesystem::path(path).parent_path()/L"G-Controller.ini";
    // Existing manually configured KeepEnabled=1 retains its old meaning.
    // The new installer setting chooses only the initial state, not bypass.
    return {
        GetPrivateProfileIntW(L"Controller",L"KeepEnabled",0,ini.c_str())!=0,
        GetPrivateProfileIntW(L"Controller",L"StartEnabled",0,ini.c_str())!=0
    };
}

// A single hook at the existing append helper. Only the exact controller
// worker callsite is eligible, under the engine's existing queue lock.
// Every other caller (including Raw Input and the consumer) is unchanged.
// Borrow contiguous runs rather than making an extra array or allocating.
__declspec(noinline) void AppendHook(RecordArray* dest,const RecordArray* src) {
    if(_ReturnAddress()!=workerReturn || !src || !dest || !src->data ||
       src->count>src->capacity || src->count==0) {
        original(dest,src);
        return;
    }
    const Record* begin=nullptr;
    std::uint32_t count=0;
    auto flush=[&] {
        if(count) {
            RecordArray view{const_cast<Record*>(begin),count,count};
            original(dest,&view);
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
    gate.ProcessBatch(src->data,src->count,[]{return GetTickCount64();},forward,copy,
        [](bool enabled){Log(enabled?"G-Controller: ON":"G-Controller: OFF");},
        [](bool awake,std::uint64_t slot,const std::array<float,4>& axes,std::uint64_t dropped) {
            // Diagnostics only on transitions, not every input sample.
            char message[256]{};
            std::snprintf(message,sizeof message,
                "G-Controller: sticks %s slot=%llu LX=%.6f LY=%.6f RX=%.6f RY=%.6f discarded=%llu",
                awake?"AWAKE":"DORMANT",static_cast<unsigned long long>(slot),
                axes[0],axes[1],axes[2],axes[3],static_cast<unsigned long long>(dropped));
            Log(message);
        });
    flush();
}
}
RED4EXT_C_EXPORT bool RED4EXT_CALL Main(RED4ext::v1::PluginHandle handle,
    RED4ext::v1::EMainReason reason,const RED4ext::v1::Sdk* sdk) {
    if(reason==RED4ext::v1::EMainReason::Load) {
        ownerSdk=sdk;owner=handle;
        try {
            const auto settings=ReadSettings();
            if(settings.bypass) {Log("G-Controller: global KeepEnabled, vanilla input");return true;}
            initiallyEnabled.store(settings.startEnabled,std::memory_order_relaxed);
            if(HasIgnoreFlag()) {Log("G-Controller: launch flag present; hook not installed");return true;}
            const auto game=GetModuleHandleW(nullptr);
            wchar_t path[32768];
            const auto n=game?GetModuleFileNameW(game,path,static_cast<DWORD>(std::size(path))):0;
            if(!n || n>=std::size(path) || !ExactImage(game,path) ||
                !sdk || !sdk->hooking || !sdk->hooking->Attach) {
                Log("G-Controller: exact CP2.5 admission refused; vanilla input");return true;
            }
            const auto base=reinterpret_cast<std::uintptr_t>(game);
            workerReturn=reinterpret_cast<const void*>(base+0x5D5C1D);
            auto* candidate=reinterpret_cast<void*>(base+0x5D4C38);
            if(!sdk->hooking->Attach(handle,candidate,reinterpret_cast<void*>(&AppendHook),
                                     reinterpret_cast<void**>(&original))) {
                Log("G-Controller: hook refused; vanilla input");return true;
            }
            target=candidate;
            Log(settings.startEnabled
                ?"G-Controller: ON; hold START 2.5 seconds and release to toggle"
                :"G-Controller: OFF; hold START 2.5 seconds and release to toggle");
        } catch(...) {
            Log("G-Controller: startup failed; vanilla input");
        }
    } else if(reason==RED4ext::v1::EMainReason::Unload) {
        if(target && sdk && sdk->hooking && sdk->hooking->Detach) {
            if(!sdk->hooking->Detach(handle,target)) return false;
            target=nullptr;
        }
        ownerSdk=nullptr;
    }
    return true;
}
RED4EXT_C_EXPORT void RED4EXT_CALL Query(RED4ext::v1::PluginInfo* info) {
    info->name=L"G-Controller";info->author=L"GCO";
    info->version=RED4EXT_V1_SEMVER(0,1,0);
    info->runtime=RED4EXT_V1_RUNTIME_VERSION_2_50;
    info->sdk=RED4EXT_V1_SDK_VERSION_CURRENT;
}
RED4EXT_C_EXPORT std::uint32_t RED4EXT_CALL Supports() {return RED4EXT_API_VERSION_1;}
