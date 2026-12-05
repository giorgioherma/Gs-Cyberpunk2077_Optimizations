#include "ControllerGate.hpp"
#include "ControllerSamples.hpp"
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
using MenuWrite=bool(*)(void*,const std::uint64_t*,const bool*,bool);
XRead xOriginal{};
PSRead psOriginal{};
MenuWrite menuOriginal{};
void* xTarget{};void* psTarget{};void* menuTarget{};
const void* xReturn{};const void* psReturn{};
std::atomic<bool> admitted{false};
// Candidate menu signal is used only in this live-test candidate; unknown stays awake.
std::atomic<int> menuCandidate{-1};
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
using namespace gcet::controller;
struct SampleSlot {
    bool used{}, logged{};
    Backend backend{};
    std::uint32_t slot{};
    SampleTracker tracker{};
    std::uint64_t lastLog{}, samples{}, neutral{}, invalid{};
    unsigned previousCode{~0u};
};
thread_local std::array<SampleSlot,16> sampleSlots{};
unsigned ActivityCode(const ControllerActivity& a) {
    return unsigned(a.leftStick)|(unsigned(a.rightStick)<<2)|
        (unsigned(a.buttons)<<4)|(unsigned(a.triggers)<<6);
}
void ObserveSample(const Sample& s) {
    SampleSlot* found=nullptr;
    for(auto& slot:sampleSlots) {
        if(slot.used && slot.backend==s.backend && slot.slot==s.slot) {found=&slot;break;}
        if(!slot.used && !found) found=&slot;
    }
    if(!found) return;
    if(!found->used) {found->used=true;found->backend=s.backend;found->slot=s.slot;}
    auto& t=*found;
    const auto now=GetTickCount64();
    const auto activity=t.tracker.Classify(s,now);
    const int menu=menuCandidate.load(std::memory_order_relaxed);
    const auto context=menu==0?MenuState::Gameplay:menu==1?MenuState::Menu:MenuState::Unknown;
    const auto transition=gate.Enabled() && gate.TrackingComplete()
        ? t.tracker.trigger.Observe(activity,now,context) : t.tracker.trigger.Invalidate();
    if(transition!=DormancyTransition::None) {
        char msg[160]{};std::snprintf(msg,sizeof msg,"G-Controller %s backend=%s slot=%u menu=%d",
            transition==DormancyTransition::Sleep?"DORMANT":"AWAKE",s.backend==Backend::XInput?"XInput":"PS",s.slot,menu);
        Log(msg);
    }
    ++t.samples;if(activity.AllNeutral()) ++t.neutral;if(!s.valid) ++t.invalid;
    const auto code=ActivityCode(activity);
    const auto elapsed=now-t.lastLog;
    if(!t.logged || (code!=t.previousCode && elapsed>=250) || elapsed>=5000) {
        char msg[320]{};
        std::snprintf(msg,sizeof msg,
            "G-Controller SAMPLE backend=%s slot=%u valid=%u axes=%d,%d,%d,%d buttons=0x%08x triggers=%u,%u activity=%02x menuCandidate=%d samples=%llu neutral=%llu invalid=%llu",
            s.backend==Backend::XInput?"XInput":"PS",s.slot,unsigned(s.valid),
            s.axes[0],s.axes[1],s.axes[2],s.axes[3],s.buttons,s.lt,s.rt,code,
            menuCandidate.load(std::memory_order_relaxed),
            static_cast<unsigned long long>(t.samples),static_cast<unsigned long long>(t.neutral),
            static_cast<unsigned long long>(t.invalid));
        Log(msg);t.logged=true;t.lastLog=now;t.previousCode=code;t.samples=t.neutral=t.invalid=0;
    }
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
bool MenuWriteHook(void* board,const std::uint64_t* key,const bool* value,bool notify) {
    const bool ours=admitted.load(std::memory_order_acquire) && key && value &&
        *key==0xf166a8d28197e541ULL;
    const bool requested=ours && *value;
    const auto result=menuOriginal(board,key,value,notify);
    if(ours) {
        // Log every candidate write, including duplicate writes and failures.
        menuCandidate.store(requested?1:0,std::memory_order_relaxed);
        char msg[192]{};
        std::snprintf(msg,sizeof msg,
            "G-Controller MENU_CANDIDATE requested=%u result=%u notify=%u board=%p",
            unsigned(requested),unsigned(result),unsigned(notify),board);
        Log(msg);
    }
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
           std::memcmp(base+0x5D5C18,workerCall,sizeof workerCall)==0 &&
           RelativeCall(base,0x2765f78,0x19aa910) &&
           RelativeCall(base,0x10bb17d,0x1b6ea4) && RelativeCall(base,0x82edb9,0x1b6ea4) &&
           base[0x5d5ca3]==0xff && base[0x5d5ca4]==0x15;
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

// Match a record to exactly one fresh complete sample. Unmapped or ambiguous
// identity, invalid acquisition, and stale samples always forward stock input.
SampleSlot* FreshSample(const Record& r,std::uint64_t now) {
    SampleSlot* found=nullptr;
    for(auto& s:sampleSlots) {
        if(!s.used || s.slot!=r.slot || !s.tracker.priorValid || now<s.tracker.priorTime || now-s.tracker.priorTime>250) continue;
        if(found) return nullptr;
        found=&s;
    }
    return found;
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
    const auto now=GetTickCount64();
    // Contradictory emitted activity must wake before any record in this
    // batch is filtered. This also covers button edges between samples.
    for(std::uint32_t i=0;i<src->count;++i) {
        const auto& r=src->data[i];
        auto* s=FreshSample(r,now);
        if(!s || !s->tracker.trigger.IsDormant()) continue;
        const bool active=r.kind!=KeyEvent || r.action==Press || r.action==Release ||
            (r.action==Axis && (!std::isfinite(r.value) ||
                (IsStickAxis(r)?std::abs(r.value)>StickWakeRadius:r.value!=0.f)));
        if(active && s->tracker.trigger.Invalidate()==DormancyTransition::Wake)
            Log("G-Controller AWAKE: emitted activity");
    }
    gate.ProcessDormantBatch(src->data,src->count,[&]{return now;},forward,copy,
        [](bool enabled){
            for(auto& s:sampleSlots) (void)s.tracker.trigger.Invalidate();
            Log(enabled?"G-Controller: ON":"G-Controller: OFF");
        },[&](const Record& r){
            const auto* s=FreshSample(r,now);
            return s && s->tracker.trigger.IsDormant() && menuCandidate.load(std::memory_order_relaxed)>=0;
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
            xReturn=reinterpret_cast<const void*>(base+0x5d5ca9);
            psReturn=reinterpret_cast<const void*>(base+0x2765f7d);
            auto* candidate=reinterpret_cast<void*>(base+0x5D4C38);
            auto* psCandidate=reinterpret_cast<void*>(base+0x19aa910);
            auto* menuCandidateTarget=reinterpret_cast<void*>(base+0x1b6ea4);
            void* xCandidate{};std::memcpy(&xCandidate,reinterpret_cast<const void*>(base+0x2ff3f80),sizeof xCandidate);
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
                for(auto** saved:{&target,&menuTarget,&psTarget,&xTarget})
                    if(*saved && sdk->hooking->Detach(handle,*saved)) *saved=nullptr;
            };
            if(!attach(xCandidate,reinterpret_cast<void*>(&XReadHook),reinterpret_cast<void**>(&xOriginal),xTarget) ||
               !attach(psCandidate,reinterpret_cast<void*>(&PSReadHook),reinterpret_cast<void**>(&psOriginal),psTarget) ||
               !attach(menuCandidateTarget,reinterpret_cast<void*>(&MenuWriteHook),reinterpret_cast<void**>(&menuOriginal),menuTarget) ||
               !attach(candidate,reinterpret_cast<void*>(&AppendHook),reinterpret_cast<void**>(&original),target)) {
                rollback();Log("G-Controller: hook admission refused; vanilla input");return true;
            }
            admitted.store(true,std::memory_order_release);
            Log("G-Controller: automatic dormancy live candidate; unknown menu or unmatched sample forwards stock input");
            Log(settings.startEnabled
                ?"G-Controller: ON; hold START 2.5 seconds and release to toggle"
                :"G-Controller: OFF; hold START 2.5 seconds and release to toggle");
        } catch(...) {
            Log("G-Controller: startup failed; vanilla input");
        }
    } else if(reason==RED4ext::v1::EMainReason::Unload) {
        admitted.store(false,std::memory_order_release);
        if(sdk && sdk->hooking && sdk->hooking->Detach) {
            for(auto** saved:{&target,&menuTarget,&psTarget,&xTarget}) {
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
    info->runtime=RED4EXT_V1_RUNTIME_VERSION_2_50;
    info->sdk=RED4EXT_V1_SDK_VERSION_CURRENT;
}
RED4EXT_C_EXPORT std::uint32_t RED4EXT_CALL Supports() {return RED4EXT_API_VERSION_1;}
