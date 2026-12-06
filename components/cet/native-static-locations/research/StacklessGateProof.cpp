// Execute both emitted machine gates in a disposable Windows process.
// The actual CET image is never executed or modified. The entry fixture
// reproduces both chain-register choices and active/empty successor edges.
#define NOMINMAX
#include <windows.h>
#include <intrin.h>
#include "CETStacklessGate.hpp"
#include "CETObserverInvocation.hpp"
#include <array>
#include <iostream>
#include <new>
#include <thread>
#include <algorithm>
#include <chrono>
#include "CETObserverIslands.hpp"
#include "GuardUnwindProof.hpp"
#include <filesystem>
#include <fstream>
#include <cstdlib>
using namespace gcet::cet_dispatch;
void Check(bool ok,const char* reason){if(!ok){std::cerr<<reason<<"\n";std::abort();}}
struct Chain {
    std::array<std::byte,120> bytes{};
    alignas(8) uintptr_t callback=0x5000;
    void Word(size_t at,uintptr_t v){std::memcpy(bytes.data()+at,&v,8);}
    void Vector(size_t at,uintptr_t first,uintptr_t last,uintptr_t end){
        Word(at+8,first);Word(at+16,last);Word(at+24,end);
    }
    Chain(){Word(0,0x2000);Word(8,0x3000);
        auto first=reinterpret_cast<uintptr_t>(&callback);Vector(16,first,first+8,first+8);}
    SoleBeforeIdentity Identity(){
        return CompiledChainView::Read(reinterpret_cast<uintptr_t>(bytes.data()),bytes,
            [&](uintptr_t at,uintptr_t& v) noexcept{
                if(at!=reinterpret_cast<uintptr_t>(&callback))return false;v=callback;return true;
            });
    }
};
struct Arena {
    uint8_t* p=static_cast<uint8_t*>(VirtualAlloc(nullptr,GuardArena::Bytes,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE));
    ~Arena(){if(p)VirtualFree(p,0,MEM_RELEASE);}
};
struct Data {
    DispatchEpoch epoch;
    LiveObserverBinding binding{epoch};
    LiveIndividualObserverBinding individual{epoch};
};
using Run=int(*)(const void*);
// Executable Windows x64 fixture for the individual loop. The original
// iterator and callback argument load execute as emitted machine code;
// a C++ callback stands in for the Lua invocation, not the actual CET ASI.
struct MultiData {
    DispatchEpoch epoch;
    IndividualObserverBindings<256> bindings{epoch};
};
struct alignas(16) FakeContext {uint64_t reserved[2]{};uint32_t tag=0;};
static_assert(offsetof(FakeContext,tag)==16);
struct MultiArgs {
    uintptr_t chain=0;
    uintptr_t* begin=nullptr;
    uintptr_t* end=nullptr;
    void (*callback)(MultiArgs*,uintptr_t,uint32_t)=nullptr;
    MultiData* data=nullptr;
    std::array<uint64_t,35> handles{};
    std::array<uint32_t,36> trace{};
    uint64_t calls=0;
    size_t used=0;
    bool record=false,wake=false;
};
static_assert(offsetof(MultiArgs,chain)==0&&offsetof(MultiArgs,begin)==8&&
              offsetof(MultiArgs,end)==16&&offsetof(MultiArgs,callback)==24);
void MultiInvoke(MultiArgs* a,uintptr_t context,uint32_t tag){
    Check(reinterpret_cast<const FakeContext*>(context)->tag==tag,"original argument load changed");
    ++a->calls;
    if(a->record){Check(a->used<a->trace.size(),"trace overflow");a->trace[a->used++]=tag;}
    if(a->wake&&tag==0)Check(a->data->bindings.SetDemand(GetCurrentThreadId(),a->handles[2],true),"same-dispatch wake");
}
void IndividualLoop(ObserverPhase observerPhase=ObserverPhase::Before){
    auto* p=static_cast<uint8_t*>(VirtualAlloc(nullptr,65536,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE));
    Check(p!=nullptr,"multi-context fixture arena");
    auto* data=new(p+4096) MultiData;
    auto emit=[](uint8_t* at,std::initializer_list<uint8_t> bytes){
        std::copy(bytes.begin(),bytes.end(),at);return at+bytes.size();
    };
    using Dispatch=void(*)(MultiArgs*);
    Dispatch run[4]{};
    for(int i=0;i<4;++i){
        const bool profiled=i>=2,guarded=(i&1)!=0;
        const uint8_t chainSlot=profiled?0x58:0x68;
        auto* e=p+i*1024;auto* loop=e+64;auto* active=e+128;auto* tail=e+192;auto* exit=e+256;
        auto* island=e+320;auto* getter=e+768;auto* fail=e+288;
        emit(fail,{0xcc});
        if(profiled)emit(getter,{0xb8,0x26,0x59,0x41,0x31,0xb9,0x7c,0,0,0,0xc3});
        auto jump=[&](uint8_t* at,uint8_t* dst){*at=0xe9;WriteRelative(at+1,reinterpret_cast<uintptr_t>(dst));};
        // Three saved registers + 128-byte frame preserve Win64 alignment,
        // original stack slot +0x68 and callback home-space.
        auto* b=emit(e,{0x57,0x56,0x53,0x48,0x81,0xec,0x80,0,0,0,
            0x48,0x89,0xcb,0x48,0x8b,0x03,0x48,0x89,0x44,0x24,chainSlot,
            0x48,0x8b,0x73,0x08,0x48,0x8b,0x43,0x10,0x48,0x89,0x44,0x24,0x70,
            0x48,0x39,0xc6,0x0f,0x84,0,0,0,0});
        WriteRelative(b-4,reinterpret_cast<uintptr_t>(exit));
        if(profiled)b=emit(b,{0xbf,0x78,0x56,0x34,0x12}); // original nonvolatile lifetime flags
        jump(b,loop);
        if(!guarded){
            if(profiled){auto* x=emit(loop,{0xe8,0,0,0,0});WriteRelative(x-4,reinterpret_cast<uintptr_t>(getter));jump(x,active);}
            else{auto* x=emit(loop,{0x48,0x8b,0x3e,0x8b,0x47,0x10});jump(x,active);}
        }else{
            jump(loop,island);
            StacklessGate gate(reinterpret_cast<uintptr_t>(island),data->bindings,data->epoch,
                reinterpret_cast<uintptr_t>(active),reinterpret_cast<uintptr_t>(tail),chainSlot,
                profiled?reinterpret_cast<uintptr_t>(getter):0,observerPhase);
            Check(gate.Code().size()<448,"individual gate capacity");
            Check(bool(gate.RelocatedReturn())==profiled,"relocated getter return identity");
            std::memcpy(island,gate.Code().data(),gate.Code().size());
            std::cout<<"Individual "<<(profiled?"profiled":"official")<<" guard bytes="<<gate.Code().size()<<"\n";
        }
        // Actual machine call only when the individual gate admits it.
        if(profiled){
            b=emit(active,{0x3d,0x26,0x59,0x41,0x31,0x0f,0x85,0,0,0,0});
            WriteRelative(b-4,reinterpret_cast<uintptr_t>(fail)); // original getter RAX preserved
            b=emit(b,{0x48,0x8b,0x16,0x44,0x8b,0x42,0x10,0x48,0x89,0xd9,0xff,0x53,0x18});
        }else b=emit(active,{0x48,0x89,0xd9,0x48,0x89,0xfa,0x41,0x89,0xc0,0xff,0x53,0x18});
        jump(b,tail);
        b=tail;
        if(profiled){
            b=emit(b,{0x81,0xff,0x78,0x56,0x34,0x12,0x0f,0x85,0,0,0,0});
            WriteRelative(b-4,reinterpret_cast<uintptr_t>(fail)); // RDI untouched on both edges
        }
        b=emit(b,{0x48,0x83,0xc6,0x08,0x48,0x3b,0x74,0x24,0x70,0x0f,0x85,0,0,0,0});
        WriteRelative(b-4,reinterpret_cast<uintptr_t>(loop));jump(b,exit);
        emit(exit,{0x48,0x81,0xc4,0x80,0,0,0,0x5b,0x5e,0x5f,0xc3});
        run[i]=reinterpret_cast<Dispatch>(e);
    }
    DWORD old=0;Check(VirtualProtect(p,4096,PAGE_EXECUTE_READ,&old)!=0,"individual RX code");
    Check(FlushInstructionCache(GetCurrentProcess(),p,4096)!=0,"individual flush");
    std::array<FakeContext,36> contexts{};
    std::array<uintptr_t,36> pointers{};
    Chain chainFixture,foreignFixture;
    MultiArgs a;a.chain=reinterpret_cast<uintptr_t>(chainFixture.bytes.data());a.begin=pointers.data();a.end=a.begin+pointers.size();
    chainFixture.Vector(observerPhase==ObserverPhase::After?48:16,reinterpret_cast<uintptr_t>(a.begin),reinterpret_cast<uintptr_t>(a.end),reinterpret_cast<uintptr_t>(a.end));
    a.data=data;a.callback=&MultiInvoke;
    const auto thread=GetCurrentThreadId();
    for(size_t i=0;i<35;++i){
        contexts[i].tag=static_cast<uint32_t>(i);
        auto id=IndividualIdentity{a.chain,reinterpret_cast<uintptr_t>(&contexts[i]),observerPhase};
        a.handles[i]=data->bindings.Bind(thread,data->epoch.Current(),id);
        Check(a.handles[i]!=0,"individual distinct live storage");
        pointers[i+(i>=1?1:0)]=id.context;
    }
    contexts[35].tag=99;pointers[1]=reinterpret_cast<uintptr_t>(&contexts[35]);
    a.record=true;run[0](&a);
    Check(a.used==36&&a.trace[0]==0&&a.trace[1]==99&&a.trace[3]==2,"original loop order");
    a.used=0;a.calls=0;
    for(auto handle:a.handles)Check(data->bindings.SetDemand(thread,handle,false),"sleep all");
    Check(data->bindings.SetDemand(thread,a.handles[0],true),"wake first");
    a.wake=true;run[1](&a);
    Check(a.calls==3&&a.used==3&&a.trace[0]==0&&a.trace[1]==99&&a.trace[2]==2,
          "emitted mixed-context skip/order/immediate wake");
    a.wake=false;a.record=true;a.calls=0;a.used=0;
    // Run the actual emitted loop on a different dispatch thread, then
    // revoke one authorization from that thread and observe it on main.
    std::thread mixedThread([&]{
        run[1](&a);
        Check(a.calls==3&&a.used==3&&a.trace[0]==0&&a.trace[1]==99&&a.trace[2]==2,"cross-thread emitted individual skip/order");
        Check(data->bindings.SetDemand(GetCurrentThreadId(),a.handles[3],true),"cross-thread emitted individual wake");
    });mixedThread.join();
    a.calls=0;a.used=0;run[1](&a);
    Check(a.calls==4&&a.used==4&&a.trace[3]==3,"completed individual wake reaches machine gate");
    a.record=false;a.calls=0;
    // Foreign chain using the same pointers still executes every callback.
    auto chain=a.chain;a.chain=reinterpret_cast<uintptr_t>(foreignFixture.bytes.data());run[1](&a);
    Check(a.calls==36,"foreign chain identity");
    a.chain=chain;a.calls=0;
    // Same emitted lookup, different exact stock replay and frame slot.
    for(auto h:a.handles)Check(data->bindings.SetDemand(thread,h,false),"profiled sleep all");
    Check(data->bindings.SetDemand(thread,a.handles[0],true),"profiled wake first");
    a.record=true;a.wake=true;a.used=0;run[3](&a);
    Check(a.calls==3&&a.used==3&&a.trace[0]==0&&a.trace[1]==99&&a.trace[2]==2,"profiled mixed same-dispatch order");
    a.record=false;a.wake=false;a.calls=0;
    if(observerPhase==ObserverPhase::After){
        // An original function runs between the Before and After phases.
        // Its completed wake must be visible to the emitted After loop.
        for(auto h:a.handles)Check(data->bindings.SetDemand(thread,h,false),"After idle");
        auto original=[&]{Check(data->bindings.SetDemand(thread,a.handles[4],true),"original function wakes After");};
        original();a.record=true;a.used=0;run[1](&a);
        Check(a.calls==2&&a.trace[0]==99&&a.trace[1]==4,"After sees original-function wake and foreign observer");
        a.calls=0;a.used=0;run[3](&a);
        Check(a.calls==2&&a.trace[0]==99&&a.trace[1]==4,"profiled After sees original wake");
        a.record=false;a.calls=0;
        // Same chain/context in the opposite phase is not authorization.
        Check(!data->bindings.CanSkip(thread,{a.chain,reinterpret_cast<uintptr_t>(&contexts[0]),ObserverPhase::Before}),"phase identity");
    }
    chainFixture.bytes[CompiledChainView::GC]=std::byte{1};
    run[1](&a);run[3](&a);Check(a.calls==72,"late GC obligation keeps all callbacks");
    chainFixture.bytes[CompiledChainView::GC]=std::byte{0};a.calls=0;
    chainFixture.Vector(80,0x8000,0x8008,0x8010);
    run[1](&a);run[3](&a);Check(a.calls==72,"late Override keeps all callbacks");
    chainFixture.Vector(80,0,0,0);a.calls=0;
    run[2](&a);Check(a.calls==36,"profiled stock replay callback count");
    a.calls=0;
    {DispatchEpoch::Invalidation invalidate(data->epoch);run[1](&a);run[3](&a);}
    Check(a.calls==72,"invalid epoch stock execution on both layouts");
    for(size_t i=0;i<35;++i){
        a.handles[i]=data->bindings.Bind(thread,data->epoch.Current(),
            {a.chain,reinterpret_cast<uintptr_t>(&contexts[i]),observerPhase});
        Check(a.handles[i]!=0,"new epoch bind");
    }
    // Report CPU cost, never make wall-clock timing a CI pass threshold.
    // Both paths invoke the same no-allocation C++ callback. The second
    // measurement includes the full identity lookup on a foreign chain.
    constexpr size_t passes=20000;
    auto measure=[&](Dispatch fn){
        const auto before=a.calls;const auto start=std::chrono::steady_clock::now();
        for(size_t i=0;i<passes;++i)fn(&a);
        const auto elapsed=std::chrono::duration<double,std::nano>(std::chrono::steady_clock::now()-start).count();
        Check(a.calls-before==passes*36,"all-active benchmark callback count");
        return elapsed/(passes*36);
    };
    std::array<double,5> stock{},guard{},lookup{};
    for(size_t i=0;i<stock.size();++i){
        stock[i]=measure(run[0]);guard[i]=measure(run[1]);
    }
    Check(data->bindings.SetDemand(thread,a.handles[0],false),"one dormant entry");
    a.chain=reinterpret_cast<uintptr_t>(foreignFixture.bytes.data());
    for(auto& value:lookup)value=measure(run[1]);
    std::sort(stock.begin(),stock.end());std::sort(guard.begin(),guard.end());std::sort(lookup.begin(),lookup.end());
    std::cout<<"Individual guard synthetic ns/slot: stock="<<stock[2]
        <<", no sleepers="<<guard[2]<<", unknown chain with sleeper="<<lookup[2]<<"\n";
    std::cout<<"Both emitted individual guards: 36 -> 3 callback invocations, shared marshalling not eliminated (synthetic fixture) PASS\n";
    data->~MultiData();VirtualFree(p,0,MEM_RELEASE);
}
struct ColdProbeArgs {
    uintptr_t image,chain;
    BeforeInvocationFrame frame;
    BeforeFrameResult result{};
};
__declspec(noinline) uintptr_t ColdProbe(ColdProbeArgs* a){
    a->result=CaptureBeforeInvocation(a->image,a->frame,a->chain);
    return a->result.iterator;
}
void ColdInvocationFrame(){
    auto* p=static_cast<uint8_t*>(VirtualAlloc(nullptr,4096,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE));
    Check(p!=nullptr,"cold frame arena");
    // Preserve RSI, allocate actual Win64 shadow space + chain slot.
    // RCX=chain, RDX=iterator, R8=probe. Call into real C++ unwinder.
    const uint8_t code[]={0x56,0x48,0x83,0xec,0x30,
        0x48,0x8b,0xf2,0x48,0x89,0x4c,0x24,0x28,0x49,0x8b,0xc8,
        0x48,0xb8,0,0,0,0,0,0,0,0,0xff,0xd0,
        0x48,0x83,0xc4,0x30,0x5e,0xc3};
    std::memcpy(p,code,sizeof(code));
    const auto fn=reinterpret_cast<uintptr_t>(&ColdProbe);
    std::memcpy(p+18,&fn,8);
    // UWOP_ALLOC_SMALL 48; UWOP_PUSH_NONVOL RSI. Both prologue ops proved.
    const uint8_t unwind[]={1,5,2,0,5,0x52,1,0x60};
    std::memcpy(p+128,unwind,sizeof(unwind));
    RUNTIME_FUNCTION function{0,static_cast<DWORD>(sizeof(code)),128};
    DWORD old=0;Check(VirtualProtect(p,4096,PAGE_EXECUTE_READ,&old)!=0,"cold frame RX");
    Check(FlushInstructionCache(GetCurrentProcess(),p,4096)!=0,"cold frame flush");
    Check(RtlAddFunctionTable(&function,1,reinterpret_cast<DWORD64>(p))!=0,"cold frame unwind table");
    using Invoke=uintptr_t(*)(uintptr_t,uintptr_t,ColdProbeArgs*);
    auto invoke=reinterpret_cast<Invoke>(p);
    ColdProbeArgs a{reinterpret_cast<uintptr_t>(p),0x1000,{0,static_cast<uint32_t>(sizeof(code)),128,0x28,{28,28}}};
    Check(invoke(0x1000,0x4008,&a)==0x4008&&a.result.status==BeforeFrameStatus::Found,"actual unwind recovers iterator and saved chain");
    Check(invoke(0x2000,0x4008,&a)==0&&a.result.status==BeforeFrameStatus::WrongChain,"wrong innermost chain refused");
    a.frame.returns={29,29};
    Check(invoke(0x1000,0x4008,&a)==0&&a.result.status==BeforeFrameStatus::WrongInvocation,"unapproved return address refused");
    a.frame.returns={28,28};a.frame.unwind=132;
    Check(invoke(0x1000,0x4008,&a)==0&&a.result.status==BeforeFrameStatus::UnsupportedFrame,"foreign unwind layout refused");
    Check(RtlDeleteFunctionTable(&function)!=0,"cold frame unwind retirement");
    VirtualFree(p,0,MEM_RELEASE);
    std::cout<<"Cold real Windows unwind: exact iterator, chain, invocation and frame refusal PASS\n";
}
// Execute an RBP-relative chain slot and R14 iterator frame with real
// Windows stack walking. The candidate descriptor is not in ImageLayout.
void Cp25ColdInvocationFrame(bool corrected=false){
    auto* p=static_cast<uint8_t*>(VirtualAlloc(nullptr,4096,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE));
    Check(p!=nullptr,"CP2.5 cold frame arena");
    // push rbp; push r14; sub rsp,0xa8; lea rbp,[rsp+0x90].
    // RBP is a general nonvolatile register (not UNWIND_INFO frame reg).
    // RCX=chain; RDX=iterator; R8=probe. Saved chain at RBP-0x68.
    const uint8_t code[]={0x55,0x41,static_cast<uint8_t>(corrected?0x54:0x56),0x48,0x81,0xec,0xa8,0,0,0,
        0x48,0x8d,0xac,0x24,0x90,0,0,0,0x49,0x89,static_cast<uint8_t>(corrected?0xd4:0xd6),
        0x48,0x89,0x4d,0x98,0x49,0x8b,0xc8,
        0x48,0xb8,0,0,0,0,0,0,0,0,0xff,0xd0,
        0x48,0x81,0xc4,0xa8,0,0,0,0x41,static_cast<uint8_t>(corrected?0x5c:0x5e),0x5d,0xc3};
    std::memcpy(p,code,sizeof(code));
    const auto fn=reinterpret_cast<uintptr_t>(&ColdProbe);
    std::memcpy(p+30,&fn,8);
    // UWOP_ALLOC_LARGE 0xa8, PUSH_NONVOL R14 and RBP.
    const uint8_t unwind[]={1,10,4,0,10,0x01,0x15,0,3,static_cast<uint8_t>(corrected?0xc0:0xe0),1,0x50};
    std::memcpy(p+128,unwind,sizeof(unwind));
    RUNTIME_FUNCTION function{0,static_cast<DWORD>(sizeof(code)),128};
    DWORD old=0;Check(VirtualProtect(p,4096,PAGE_EXECUTE_READ,&old)!=0,"CP2.5 cold frame RX");
    Check(FlushInstructionCache(GetCurrentProcess(),p,4096)!=0,"CP2.5 cold frame flush");
    Check(RtlAddFunctionTable(&function,1,reinterpret_cast<DWORD64>(p))!=0,"CP2.5 cold frame table");
    using Invoke=uintptr_t(*)(uintptr_t,uintptr_t,ColdProbeArgs*);
    auto invoke=reinterpret_cast<Invoke>(p);
    ColdProbeArgs a{reinterpret_cast<uintptr_t>(p),0x1000,
        {0,static_cast<uint32_t>(sizeof(code)),128,corrected?0x28u:0x68u,{40,40},
         corrected?InvocationFrameShape::RspR12:InvocationFrameShape::RbpMinusR14}};
    Check(invoke(0x1000,0x4008,&a)==0x4008&&a.result.status==BeforeFrameStatus::Found,
          "CP2.5 real unwind recovers R14 and RBP slot");
    Check(invoke(0x2000,0x4008,&a)==0&&a.result.status==BeforeFrameStatus::WrongChain,
          "CP2.5 wrong chain refused");
    a.frame.returns={41,41};
    Check(invoke(0x1000,0x4008,&a)==0&&a.result.status==BeforeFrameStatus::WrongInvocation,
          "CP2.5 wrong protected return refused");
    a.frame.returns={40,40};a.frame.unwind=132;
    Check(invoke(0x1000,0x4008,&a)==0&&a.result.status==BeforeFrameStatus::UnsupportedFrame,
          "CP2.5 wrong unwind identity refused");
    a.frame.unwind=128;
    if(!corrected){
        a.frame.chainStackOffset=0x98;
        Check(invoke(0x1000,0x4008,&a)==0&&a.result.status==BeforeFrameStatus::UnsupportedFrame,
              "CP2.5 below-current-frame slot refused");
    }
    // Same executed frame's RBP-0x68 aliases RSP+0x28. Exercise the
    // independent RSP/R14 recovery path without using a fake context.
    a.frame.shape=corrected?InvocationFrameShape::RspR12:InvocationFrameShape::RspR14;a.frame.chainStackOffset=0x28;
    Check(invoke(0x1000,0x4008,&a)==0x4008&&a.result.status==BeforeFrameStatus::Found,
          "CP2.5 profiled RSP/R14 frame recovered");
    Check(invoke(0x2000,0x4008,&a)==0&&a.result.status==BeforeFrameStatus::WrongChain,
          "CP2.5 profiled wrong chain refused");
    Check(RtlDeleteFunctionTable(&function)!=0,"CP2.5 cold frame retirement");
    VirtualFree(p,0,MEM_RELEASE);
    std::cout<<(corrected?"CP2.5 RSP/R12":"CP2.5 RBP/R14 and RSP/R14")
             <<" cold invocation: real Windows stack unwind and identity refusals PASS\n";
}
void ObserverSiteTransaction(){
    // Same transaction type and capacity used by production. Exercise
    // both actual active counts: legacy seven, CP2.5 dual Clear eight.
    for(size_t count:{size_t{7},size_t{8}}){
        auto* p=static_cast<uint8_t*>(VirtualAlloc(nullptr,4096,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE));
        Check(p!=nullptr,"observer transaction arena");
        std::array<GuardEdit,8> edits{};
        for(size_t i=0;i<count;++i){
            auto& edit=edits[i];
            edit.address=p+32*i;
            edit.stock={0x90,0x90,0x90,0x90,0x90,0x90,0x90,0x90,0x90,0x90,0x90};
            edit.length=i<2?11:i==4||i==7?(count==8?8:5):i>=5?6:5;
            edit.installed=Redirect(reinterpret_cast<uintptr_t>(edit.address),reinterpret_cast<uintptr_t>(p+512));
            std::memcpy(edit.address,edit.stock.data(),edit.stock.size());
        }
        p[512]=0xc3;p[32*7+16]=0xa5;
        DWORD old=0;Check(VirtualProtect(p,4096,PAGE_EXECUTE_READ,&old)!=0,"observer transaction RX");
        SRWLOCK owner=SRWLOCK_INIT;
        GuardTransaction<8> tx(&owner,p,MEM_PRIVATE,edits,count);
        auto all=[&](bool installed){
            for(size_t i=0;i<count;++i){
                const auto& edit=edits[i];
                if(std::memcmp(edit.address,(installed?edit.installed:edit.stock).data(),edit.length)!=0)return false;
            }
            return p[32*7+16]==0xa5;
        };
        {
            ExistingMutexLease lease(&owner);
            Check(static_cast<bool>(lease),"existing CET-shaped lease");
            GuardTransaction<8> empty(&owner,p,MEM_PRIVATE,edits,0),overflow(&owner,p,MEM_PRIVATE,edits,9);
            Check(empty.Change(lease,true)==GuardResult::Refused&&overflow.Change(lease,true)==GuardResult::Refused&&all(false),
                  "invalid transaction counts refused without writes");
            for(size_t i=0;i<count;++i)
                Check(tx.Change(lease,true,static_cast<int>(i))==GuardResult::RolledBack&&all(false),
                      "attach rollback restores every prior edit");
            Check(tx.Change(lease,true)==GuardResult::Success&&all(true),"complete observer install");
            for(size_t i=0;i<count;++i)
                Check(tx.Change(lease,false,static_cast<int>(i))==GuardResult::RolledBack&&all(true),
                      "restore rollback retains complete transaction");
            Check(tx.Change(lease,false)==GuardResult::Success&&all(false)&&!tx.MustRetain(),"exact restoration");
            auto overlap=edits;overlap[count-1].address=overlap[0].address;
            GuardTransaction<8> bad(&owner,p,MEM_PRIVATE,overlap,count);
            Check(bad.Change(lease,true)==GuardResult::Refused&&all(false),"overlap refusal before writes");
        }
        VirtualFree(p,0,MEM_RELEASE);
        std::cout<<count<<"-site original-owner transaction all-position rollback and exact restoration PASS\n";
    }
}
// Actual 1.38.1 candidate node/frame shape in a disposable process.
// Both stock successors require RAX == CallChain. Wrong saved frame
// identity must never authorize sleep.
void Cp25BiasedChainGate(bool profiled=false){
    Arena a;Check(a.p!=nullptr,"CP2.5 node gate arena");
    auto* d=new(a.p+GuardArena::CodeBytes) Data;
    using Invoke=int(*)(const void*,const void*);
    Invoke runs[2]{};
    for(size_t i=0;i<2;++i){
        auto* entry=a.p+i*GuardArena::GateStride;
        auto* active=entry+48;auto* empty=entry+96;auto* fail=entry+160;auto* island=entry+224;
        auto emit=[](uint8_t* at,std::initializer_list<uint8_t> bytes){
            std::copy(bytes.begin(),bytes.end(),at);return at+bytes.size();
        };
        auto* b=emit(entry,{0x53,0x55,0x48,0x83,0xec,0x40,
            0x48,0x8d,0x6c,0x24,0x28, // frame base
            0x48,0x8d,0x59,0xf8,       // node = chain-8
            0x48,0x89,0x55,i==0?(profiled?uint8_t{0xe8}:uint8_t{0xd8}):uint8_t{0}, // original saved chain
            0x48,0x8d,0x43,0x08,       // live RAX
            0xe9,0,0,0,0});
        WriteRelative(b-4,reinterpret_cast<uintptr_t>(island));
        auto requireEqual=[&](uint8_t* at){
            auto* next=emit(at,{0x0f,0x85,0,0,0,0});WriteRelative(next-4,reinterpret_cast<uintptr_t>(fail));
            return next;
        };
        auto finish=[&](uint8_t* at,uint8_t value){
            emit(at,{0xb8,value,0,0,0,0x48,0x83,0xc4,0x40,0x5d,0x5b,0xc3});
        };
        // Active: original CMP flags must survive. Both edges prove
        // live RAX and preserved RBX; no extra scratch register or spill.
        b=requireEqual(active);
        b=emit(b,{0x48,0x39,0xc8});b=requireEqual(b);
        b=emit(b,{0x48,0x8d,0x53,0x08,0x48,0x39,0xca});b=requireEqual(b);
        finish(b,1);
        b=emit(empty,{0x80,0x7b,0x79,0}); // original GC resets flags
        b=emit(b,{0x48,0x39,0xc8});b=requireEqual(b);
        b=emit(b,{0x48,0x8d,0x53,0x08,0x48,0x39,0xca});b=requireEqual(b);
        finish(b,2);finish(fail,0);
        const auto shape=i==0?(profiled?PreMarshallingShape::RbxNodeRbpMinus18:PreMarshallingShape::RbxNodeRbpMinus28):PreMarshallingShape::RbxNodeRbpZero;
        StacklessGate gate(reinterpret_cast<uintptr_t>(island),shape,d->binding.Guard(),d->epoch,
            reinterpret_cast<uintptr_t>(active),reinterpret_cast<uintptr_t>(empty),&d->individual.AggregateGuard());
        Check(gate.Code().size()<GuardArena::GateStride-224,"CP2.5 node gate capacity");
        std::memcpy(island,gate.Code().data(),gate.Code().size());
        runs[i]=reinterpret_cast<Invoke>(entry);
    }
    DWORD old=0;Check(VirtualProtect(a.p,GuardArena::CodeBytes,PAGE_EXECUTE_READ,&old)!=0,"CP2.5 gate RX");
    Check(FlushInstructionCache(GetCurrentProcess(),a.p,GuardArena::CodeBytes)!=0,"CP2.5 gate flush");
    alignas(8) Chain chain,foreign;
    auto verify=[&](Chain& f,int result,const char* why,const void* saved=nullptr){
        for(auto run:runs)Check(run(f.bytes.data(),saved?saved:f.bytes.data())==result,why);
    };
    verify(chain,1,"CP2.5 no sleepers preserves live RAX/flags");
    chain.bytes[CompiledChainView::Empty]=std::byte{1};verify(chain,2,"CP2.5 original empty preserves RAX");
    chain.bytes[CompiledChainView::Empty]=std::byte{0};
    const auto id=chain.Identity();const auto thread=GetCurrentThreadId();
    auto h=d->binding.Bind(thread,d->epoch.Current(),id);
    Check(h&&d->binding.SetDemand(thread,h,false),"CP2.5 exact sole sleep");
    verify(chain,2,"CP2.5 sole skip restores live chain pointer");
    verify(foreign,1,"CP2.5 unknown chain");
    verify(chain,1,"CP2.5 wrong frame witness falls back",foreign.bytes.data());
    chain.bytes[CompiledChainView::GC]=std::byte{1};verify(chain,1,"CP2.5 GC obligation");
    chain.bytes[CompiledChainView::GC]=std::byte{0};
    chain.Vector(48,0x6000,0x6008,0x6010);verify(chain,1,"CP2.5 late After");
    chain.Vector(48,0,0,0);
    chain.Vector(80,0x7000,0x7008,0x7010);verify(chain,1,"CP2.5 late Override");
    chain.Vector(80,0,0,0);
    Check(d->binding.SetDemand(thread,h,true),"CP2.5 wake");
    verify(chain,1,"CP2.5 completed wake");
    Check(d->binding.Release(thread,h),"CP2.5 release");
    std::array<uintptr_t,3> members{0x4000,0x4010,0x4020};
    const auto first=reinterpret_cast<uintptr_t>(members.data());
    chain.Vector(16,first,first+16,first+24);
    auto view=CompiledChainView::ReadBefore(id.chain,chain.bytes);
    auto read=[&](uintptr_t at,uintptr_t& value)noexcept{
        if(at<first||at>=first+24||(at&7))return false;
        value=members[(at-first)/8];return true;
    };
    auto x=d->individual.Bind(thread,d->epoch.Current(),{id.chain,members[0],ObserverPhase::Before});
    auto y=d->individual.Bind(thread,d->epoch.Current(),{id.chain,members[1],ObserverPhase::Before});
    Check(x&&y&&d->individual.SealBefore(view,read)&&
          d->individual.SetDemand(thread,x,false)&&d->individual.SetDemand(thread,y,false),"CP2.5 sealed mixed sleep");
    verify(chain,2,"CP2.5 aggregate skip preserves live RAX");
    verify(chain,1,"CP2.5 aggregate wrong frame witness",foreign.bytes.data());
    chain.Vector(16,first,first+24,first+24);verify(chain,1,"CP2.5 deferred append stock");
    auto appended=CompiledChainView::ReadBefore(id.chain,chain.bytes);
    auto z=d->individual.Bind(thread,d->epoch.Current(),{id.chain,members[2],ObserverPhase::Before});
    Check(z&&d->individual.SealBefore(appended,read),"CP2.5 new actual membership");
    verify(chain,1,"CP2.5 new member awake");
    Check(d->individual.SetDemand(thread,z,false),"CP2.5 new member sleep");
    verify(chain,2,"CP2.5 resealed aggregate");
    d->epoch.Disable();verify(chain,1,"CP2.5 invalidated generation stock");
    d->binding.ResetAfterLockedClear();d->individual.ResetAfterLockedClear();
    Check(d->epoch.CompleteLockedClear(),"CP2.5 clear rearm");
    verify(chain,1,"CP2.5 reused addresses start awake");
    d->~Data();
    std::cout<<"CP2.5 RBX node/RBP frame candidate guards: actual machine code, live RAX/flags, sleep/wake, append, Clear PASS\n";
}
// Candidate-only exact official individual frame replay. This disposable
// wrapper checks machine behavior, not actual CET liveness or attachment.
void Cp25IndividualGate(ObserverPhase phase,bool profiled=false,bool corrected=false){
    auto* p=static_cast<uint8_t*>(VirtualAlloc(nullptr,65536,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE));
    Check(p!=nullptr,"CP2.5 individual arena");
    auto* data=new(p+4096) MultiData;
    auto emit=[](uint8_t* at,std::initializer_list<uint8_t> bytes){
        std::copy(bytes.begin(),bytes.end(),at);return at+bytes.size();
    };
    auto jump=[&](uint8_t* at,uint8_t* dst){*at=0xe9;WriteRelative(at+1,reinterpret_cast<uintptr_t>(dst));};
    auto* entry=p;auto* active=p+128;auto* skip=p+256;auto* fail=p+320;auto* island=p+512;
    // RBP = RSP+0xd0, saved chain at RBP-0x68. R14 is the iterator.
    auto* x=emit(entry,{0x55,0x41,static_cast<uint8_t>(corrected?0x54:0x56),0x41,0x55,0x48,0x81,0xec,0xe0,0,0,0,
        0x48,0x8d,0xac,0x24,0xd0,0,0,0,0x48,0x89,0x4d,0x98,
        0x49,0x89,static_cast<uint8_t>(corrected?0xd4:0xd6),0x41,0xbd,0x78,0x56,0x34,0x12,
        0x48,0xc7,0x44,0x24,0x50,0x21,0x43,0x65,0x07});
    jump(x,island);
    auto* getter=p+1600;
    if(profiled)emit(getter,{0xb8,0x21,0x43,0x65,0x07,0xb9,0x7c,0,0,0,0xc3});
    StacklessGate gate(reinterpret_cast<uintptr_t>(island),data->bindings,data->epoch,
        reinterpret_cast<uintptr_t>(active),reinterpret_cast<uintptr_t>(skip),0x68,
        profiled?reinterpret_cast<uintptr_t>(getter):0,phase,
        corrected?IndividualFrameShape::Cp25RspR12Getter:
        profiled?IndividualFrameShape::Cp25RspR14Getter:IndividualFrameShape::Cp25RbpR14);
    Check(gate.Code().size()<1024&&bool(gate.RelocatedReturn())==profiled,"CP2.5 individual candidate capacity/relocated return");
    std::memcpy(island,gate.Code().data(),gate.Code().size());
    if(phase==ObserverPhase::Before&&!profiled){
        x=emit(active,{0x48,0x8d,0x45,0xa8,0x4c,0x3b,0xc0,0x0f,0x85,0,0,0,0});
        WriteRelative(x-4,reinterpret_cast<uintptr_t>(fail));
        x=emit(x,{0x4d,0x39,0x28,0x0f,0x85,0,0,0,0});
        WriteRelative(x-4,reinterpret_cast<uintptr_t>(fail));
    }else{
        x=emit(active,{0x48,0x3d,0x21,0x43,0x65,0x07,0x0f,0x85,0,0,0,0});
        WriteRelative(x-4,reinterpret_cast<uintptr_t>(fail));
    }
    auto finish=[&](uint8_t* at,uint8_t value){
        emit(at,{0xb8,value,0,0,0,0x48,0x81,0xc4,0xe0,0,0,0,0x41,0x5d,0x41,static_cast<uint8_t>(corrected?0x5c:0x5e),0x5d,0xc3});
    };
    finish(x,1);finish(skip,2);finish(fail,3);
    DWORD old=0;Check(VirtualProtect(p,4096,PAGE_EXECUTE_READ,&old)!=0,"CP2.5 individual RX");
    Check(FlushInstructionCache(GetCurrentProcess(),p,4096)!=0,"CP2.5 individual flush");
    using Dispatch=int(*)(uintptr_t,uintptr_t*);
    auto run=reinterpret_cast<Dispatch>(entry);
    alignas(8) Chain chain,foreign;
    alignas(16) FakeContext context,unbound;
    uintptr_t member=reinterpret_cast<uintptr_t>(&context),other=reinterpret_cast<uintptr_t>(&unbound);
    auto id=reinterpret_cast<uintptr_t>(chain.bytes.data());
    auto foreignId=reinterpret_cast<uintptr_t>(foreign.bytes.data());
    auto thread=GetCurrentThreadId();
    auto handle=data->bindings.Bind(thread,data->epoch.Current(),{id,member,phase});
    Check(handle&&run(id,&member)==1,"CP2.5 individual awake exact stock replay");
    Check(data->bindings.SetDemand(thread,handle,false)&&run(id,&member)==2,"CP2.5 individual dormant skip");
    Check(run(id,&other)==1&&run(foreignId,&member)==1,"CP2.5 individual unknown identity stock");
    chain.bytes[CompiledChainView::GC]=std::byte{1};
    Check(run(id,&member)==1,"CP2.5 individual GC stock");chain.bytes[CompiledChainView::GC]=std::byte{0};
    chain.Vector(80,0x8000,0x8008,0x8010);
    Check(run(id,&member)==1,"CP2.5 individual Override stock");chain.Vector(80,0,0,0);
    Check(data->bindings.SetDemand(thread,handle,true)&&run(id,&member)==1,"CP2.5 individual wake replay");
    Check(data->bindings.SetDemand(thread,handle,false)&&run(id,&member)==2,"CP2.5 individual sleep again");
    {DispatchEpoch::Invalidation clear(data->epoch);Check(run(id,&member)==1,"CP2.5 individual Clear stock");}
    Check(run(id,&member)==1,"CP2.5 individual stale authorization refused");
    data->~MultiData();VirtualFree(p,0,MEM_RELEASE);
    std::cout<<(corrected?"CP2.5 RSP/R12 individual ":profiled?"CP2.5 RSP/R14 individual ":"CP2.5 RBP/R14 individual ")<<(phase==ObserverPhase::Before?"Before":"After")<<" candidate machine replay PASS\n";
}
// Execute both actual CP2.5 seven-byte locked Clear replay candidates.
// The caller owns a real SRW exclusive lock; the actual CET image is not used.
void Cp25LockedClearReplay(bool profiled=false){
    auto* p=static_cast<uint8_t*>(VirtualAlloc(nullptr,65536,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE));
    Check(p!=nullptr,"CP2.5 locked Clear arena");
    struct ClearData {MultiData multi;std::atomic<uint8_t> armed{1};};
    auto* data=new(p+4096) ClearData;
    auto emit=[](uint8_t* at,std::initializer_list<uint8_t> bytes){
        std::copy(bytes.begin(),bytes.end(),at);return at+bytes.size();
    };
    auto jump=[&](uint8_t* at,uint8_t* dst){*at=0xe9;WriteRelative(at+1,reinterpret_cast<uintptr_t>(dst));};
    using Call=int(*)(const void*,int);
    std::array<Call,2> run{};
    constexpr std::array<std::array<uint8_t,7>,2> replay{{
        {{0x49,0x8b,0x9d,0x70,0x04,0,0}},
        {{0x49,0x8b,0x9e,0xe8,0x02,0,0}}
    }};
    constexpr std::array<std::array<uint8_t,8>,2> profReplay{{
        {{0x90,0x4d,0x8b,0xbd,0x70,0x04,0,0}},
        {{0x90,0x4c,0x8b,0xb5,0xe8,0x02,0,0}}
    }};
    constexpr std::array<uint64_t,2> markers{0x1122334455667788ull,0x8877665544332211ull};
    alignas(8) std::array<uint8_t,0x480> owner{};
    std::memcpy(owner.data()+0x470,&markers[0],8);
    std::memcpy(owner.data()+0x2e8,&markers[1],8);
    for(size_t i=0;i<run.size();++i){
        auto* entry=p+i*1024;auto* stock=entry+128;auto* fail=entry+256;auto* island=entry+384;
        // Preserve nonvolatile RBX/R13/R14. Both stock candidate bases
        // refer to the inert owner; EDX selects ZF, STC establishes CF.
        auto* x=emit(entry,{0x53,0x55,0x41,0x55,0x41,0x56,0x41,0x57,
            0x48,0x89,0xcd,0x49,0x89,0xcd,0x49,0x89,0xce,0x83,0xfa,0x01,0xf9});
        jump(x,island);
        const auto bytes=profiled?std::span<const uint8_t>(profReplay[i]):std::span<const uint8_t>(replay[i]);
        EmitLockedClearSpan(island,reinterpret_cast<uintptr_t>(&data->multi.epoch.ClearDepthWord()),
                            reinterpret_cast<uintptr_t>(&data->armed),bytes,reinterpret_cast<uintptr_t>(stock));
        Check(LockedClearIslandSizeFor(bytes.size())==(profiled?38:37),"CP2.5 Clear island span size");
        // Verify both original arithmetic flags BEFORE modifying them.
        x=emit(stock,{0x0f,0x94,0xc0,0x0f,0x92,0xc1,0x0f,0xb6,0xc0,0x39,0xd0,0x0f,0x85,0,0,0,0});
        WriteRelative(x-4,reinterpret_cast<uintptr_t>(fail));
        x=emit(x,{0x80,0xf9,0x01,0x0f,0x85,0,0,0,0});
        WriteRelative(x-4,reinterpret_cast<uintptr_t>(fail));
        x=emit(x,{0x48,0xb8});std::memcpy(x,&markers[i],8);x+=8;
        if(profiled)x=emit(x,{0x49,0x39,i==0?uint8_t{0xc7}:uint8_t{0xc6},0x0f,0x85,0,0,0,0});
        else x=emit(x,{0x48,0x39,0xc3,0x0f,0x85,0,0,0,0});
        WriteRelative(x-4,reinterpret_cast<uintptr_t>(fail));
        emit(x,{0xb8,1,0,0,0,0x41,0x5f,0x41,0x5e,0x41,0x5d,0x5d,0x5b,0xc3});
        emit(fail,{0x31,0xc0,0x41,0x5f,0x41,0x5e,0x41,0x5d,0x5d,0x5b,0xc3});
        run[i]=reinterpret_cast<Call>(entry);
    }
    DWORD old=0;Check(VirtualProtect(p,4096,PAGE_EXECUTE_READ,&old)!=0,"CP2.5 Clear RX");
    Check(FlushInstructionCache(GetCurrentProcess(),p,4096)!=0,"CP2.5 Clear flush");
    SRWLOCK lock=SRWLOCK_INIT;
    auto& epoch=data->multi.epoch;auto& bindings=data->multi.bindings;
    auto thread=GetCurrentThreadId();
    const IndividualIdentity id{0x2000,0x4000,ObserverPhase::Before};
    for(size_t i=0;i<run.size();++i){
        for(int zf=0;zf<=1;++zf){
            auto handle=bindings.Bind(thread,epoch.Current(),id);
            Check(handle&&bindings.SetDemand(thread,handle,false)&&bindings.CanSkip(thread,id),"Clear fixture sleeper");
            data->armed.store(1,std::memory_order_release);
            AcquireSRWLockExclusive(&lock);
            Check(run[i](owner.data(),zf)==1,"CP2.5 Clear exact stock replay/flags");
            Check(epoch.ClearDepthWord().load()==DispatchEpoch::LockedClearSentinel&&
                  data->armed.load()==0&&!epoch.Current()&&!bindings.CanSkip(thread,id),"CP2.5 Clear invalidates before reuse");
            bindings.ResetAfterLockedClear();
            Check(epoch.CompleteLockedClear()&&!bindings.SetDemand(thread,handle,false),"CP2.5 Clear stale handle");
            ReleaseSRWLockExclusive(&lock);
        }
    }
    data->~ClearData();VirtualFree(p,0,MEM_RELEASE);
    std::cout<<"CP2.5 "<<(profiled?"profiler eight-byte":"official seven-byte")<<" both Clear candidates: exact stock register/flags, epoch, disarm and stale-handle replay PASS\n";
}
// Same arena implementation used by the production transaction. Register
// six sorted runtime functions, including the second Clear map; reject an
// overlapping plan before publication and prove actual OS retirement.
void DualClearArena(){
    GuardArena a;
    Check(a.Base()!=nullptr,"six-map arena");
    auto* p=a.Base();
    std::array<RUNTIME_FUNCTION,6> records{};
    const auto base=reinterpret_cast<DWORD64>(p);
    for(size_t i=0;i<records.size();++i){
        const auto offset=static_cast<uint32_t>(i*64);
        p[offset]=0xc3; // never executed
        const uint8_t unwind[]{1,0,0,0};
        std::memcpy(p+offset+32,unwind,sizeof(unwind));
        records[i]={offset,offset+1,offset+32};
    }
    auto bad=records;bad[5].BeginAddress=bad[4].BeginAddress;
    Check(!a.Seal(bad,6)&&!a.Registered(),"overlapping six-map plan refused");
    Check(!a.Seal(records,7)&&!a.Registered(),"oversized runtime table refused");
    Check(a.Seal(records,6)&&a.Registered(),"six-map registration");
    for(auto& record:records){
        DWORD64 foundBase=0;
        auto* found=RtlLookupFunctionEntry(base+record.BeginAddress,&foundBase,nullptr);
        Check(found&&foundBase==base&&found->BeginAddress==record.BeginAddress&&
              found->UnwindData==record.UnwindData,"six-map actual runtime lookup");
    }
    Check(a.ReclaimMetadataAfterDrain()&&!a.MustRetain(),"six-map OS retirement");
    std::cout<<"Six-map arena: actual runtime registration, overlap refusal and retirement PASS\n";
}
// Compare Windows OS unwind against the actual, exact official image.
// The PE stays unexecuted; only read its copied instructions and metadata.
// Existing synthetic tests separately execute the emitted islands.
void Cp25ExactUnwind(const std::filesystem::path& path){
    using namespace gcet::research;
    std::ifstream file(path,std::ios::binary|std::ios::ate);
    Check(bool(file),"open exact CP2.5 ASI");
    auto length=file.tellg();
    Check(length>0&&length<64*1024*1024,"bounded CP2.5 PE");
    std::vector<uint8_t> disk(static_cast<size_t>(length));
    file.seekg(0);file.read(reinterpret_cast<char*>(disk.data()),disk.size());
    Check(bool(file),"read exact CP2.5 ASI");
    Check(disk.size()>=sizeof(IMAGE_DOS_HEADER),"PE DOS extent");
    auto* dos=reinterpret_cast<const IMAGE_DOS_HEADER*>(disk.data());
    Check(dos->e_magic==IMAGE_DOS_SIGNATURE&&dos->e_lfanew>=0&&
          size_t(dos->e_lfanew)+sizeof(IMAGE_NT_HEADERS64)<=disk.size(),"PE DOS identity");
    auto* nt=reinterpret_cast<const IMAGE_NT_HEADERS64*>(disk.data()+dos->e_lfanew);
    const auto size=nt->OptionalHeader.SizeOfImage;
    const bool profiled=size==Cp25ProfilerCandidate.imageSize;
    Check(nt->Signature==IMAGE_NT_SIGNATURE&&nt->FileHeader.Machine==IMAGE_FILE_MACHINE_AMD64&&
          (size==7811072||profiled)&&nt->OptionalHeader.SizeOfHeaders<=disk.size()&&
          nt->OptionalHeader.SizeOfHeaders<=size,"exact CP2.5 PE layout");
    constexpr uint32_t stride=GuardArena::GateStride;
    constexpr uint32_t siteBytes=6*stride;
    auto* image=static_cast<uint8_t*>(VirtualAlloc(nullptr,size+siteBytes+65536,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE));
    Check(image!=nullptr,"private exact unwind image");
    std::memcpy(image,disk.data(),nt->OptionalHeader.SizeOfHeaders);
    auto* sections=IMAGE_FIRST_SECTION(nt);
    Check(reinterpret_cast<const uint8_t*>(sections+nt->FileHeader.NumberOfSections)<=disk.data()+disk.size(),
          "PE section table extent");
    for(unsigned i=0;i<nt->FileHeader.NumberOfSections;++i){
        auto& s=sections[i];
        Check(s.VirtualAddress<=size&&s.SizeOfRawData<=size-s.VirtualAddress&&
              s.PointerToRawData<=disk.size()&&s.SizeOfRawData<=disk.size()-s.PointerToRawData,"PE section extent");
        if(s.SizeOfRawData)std::memcpy(image+s.VirtualAddress,disk.data()+s.PointerToRawData,s.SizeOfRawData);
    }
    const auto dir=nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_EXCEPTION];
    Check(dir.VirtualAddress<=size&&dir.Size<=size-dir.VirtualAddress,"PE exception extent");
    auto base=reinterpret_cast<uintptr_t>(image);
    struct ProofData {MultiData multi;Data aggregate;std::atomic<uint8_t> armed{1};};
    static_assert(sizeof(ProofData)<=65536);
    auto* data=new(image+size+siteBytes) ProofData;
    struct Site {uint32_t guard,active,next,start,end,unwind;uint8_t kind;};
    constexpr std::array<Site,6> officialSites{{
        {0x11dd30,0x11dd38,0x11de5f,0x11dc30,0x11e76d,0x6b0bb0,0},
        {0x11e470,0x11e475,0x11e596,0x11dc30,0x11e76d,0x6b0bb0,1},
        {0x153034,0x15303b,0,0x152e60,0x1538e5,0x6b6244,2},
        {0x152c4f,0x152c56,0,0x152b80,0x152c7e,0x6b6200,3},
        {0x11c97d,0x11c987,0,0x11c7c0,0x11cfac,0x6b0a00,4},
        {0x11d238,0x11d242,0,0x11cfb0,0x11dc2a,0x6b0ad0,5}
    }};
    constexpr std::array<Site,6> profilerSites{{
        {0x123518,0x12351d,0x1237e9,0x123410,0x12433a,0x6fea18,0},
        {0x123e91,0x123e96,0x124163,0x123410,0x12433a,0x6fea18,1},
        {0x15e3da,0x15e3e2,0,0x15e200,0x15ecca,0x704c64,2},
        {0x15dfc0,0x15dfc8,0,0x15df00,0x15e1c7,0x704c28,3},
        {0x122037,0x122041,0,0x121e80,0x122753,0x6fe854,4},
        {0x122916,0x122920,0,0x122760,0x123402,0x6fe92c,5}
    }};
    const auto& sites=profiled?profilerSites:officialSites;
    constexpr std::array<uint8_t,8> before{0x4c,0x89,0x6d,0xa8,0x4c,0x8d,0x45,0xa8};
    constexpr std::array<uint8_t,5> after{0x48,0x8b,0x44,0x24,0x50};
    constexpr std::array<uint8_t,7> clear1{0x49,0x8b,0x9d,0x70,0x04,0,0};
    constexpr std::array<uint8_t,7> clear2{0x49,0x8b,0x9e,0xe8,0x02,0,0};
    constexpr std::array<uint8_t,5> profBefore{0xe8,0x83,0xb5,0xf8,0xff};
    constexpr std::array<uint8_t,5> profAfter{0xe8,0x0a,0xac,0xf8,0xff};
    constexpr std::array<uint8_t,8> profClear1{0x90,0x4d,0x8b,0xbd,0x70,0x04,0,0};
    constexpr std::array<uint8_t,8> profClear2{0x90,0x4c,0x8b,0xb5,0xe8,0x02,0,0};
    for(size_t i=0;i<std::size(sites);++i){
        auto& s=sites[i];uint32_t island=size+static_cast<uint32_t>(i*stride),meta=island+stride-512;
        auto original=FindRuntimeFunction(image,s.guard);
        Check(original.BeginAddress==s.start&&original.EndAddress==s.end&&original.UnwindData==s.unwind,
              "CP2.5 exact runtime extent drift");
        const auto* info=image+s.unwind;
        const auto flags=info[0]>>3;
        Check((info[0]&7)==1&&(flags==3||flags==2||flags==0)&&s.guard-s.start>info[1],"CP2.5 original completed frame");
        const size_t padded=(info[2]+1)&~1u;
        const size_t infoSize=4+padded*2+(flags?4:0);
        std::vector<uint8_t> completed;
        const uint32_t handlerRva=flags?meta+256:0;
        Check(BuildCompletedFrameUnwind(std::span<const uint8_t>(info,infoSize),handlerRva,completed),
              "CP2.5 exact completed-frame generation");
        std::memcpy(image+meta,completed.data(),completed.size());
        size_t codeSize=0;
        uintptr_t relocatedReturn=0;
        if(s.kind<2){
            if(profiled){
                const auto& stock=s.kind==0?profBefore:profAfter;
                Check(std::memcmp(image+s.guard,stock.data(),stock.size())==0,"exact profiler getter replay");
            }else Check(s.kind==0?std::memcmp(image+s.guard,before.data(),before.size())==0:
                                 std::memcmp(image+s.guard,after.data(),after.size())==0,"exact individual replay bytes");
            StacklessGate gate(base+island,data->multi.bindings,data->multi.epoch,base+s.active,base+s.next,
                               0x68,profiled?base+0xaeaa0:0,s.kind==0?ObserverPhase::Before:ObserverPhase::After,
                               profiled?IndividualFrameShape::Cp25RspR12Getter:IndividualFrameShape::Cp25RbpR14);
            codeSize=gate.Code().size();relocatedReturn=gate.RelocatedReturn();
            std::memcpy(image+island,gate.Code().data(),codeSize);
        }else if(s.kind<4){
            auto clear=[&](const auto& stock){
                Check(std::memcmp(image+s.guard,stock.data(),stock.size())==0,"exact Clear replay bytes");
                EmitLockedClear(image+island,reinterpret_cast<uintptr_t>(&data->multi.epoch.ClearDepthWord()),
                    reinterpret_cast<uintptr_t>(&data->armed),stock,base+s.active);
                codeSize=LockedClearIslandSizeFor(stock.size());
            };
            if(profiled)clear(s.kind==2?profClear1:profClear2);
            else clear(s.kind==2?clear1:clear2);
        }else{
            constexpr uint8_t prefix[]{0x80,0x7b,0x78,0,0x0f,0x85};
            Check(std::memcmp(image+s.guard,prefix,sizeof(prefix))==0&&s.active==s.guard+10,
                  "exact aggregate stock compare/branch");
            int32_t delta=0;std::memcpy(&delta,image+s.guard+6,4);
            const auto empty=static_cast<int64_t>(s.active)+delta;
            Check(empty>=s.start&&empty<s.end,"aggregate empty edge outside original extent");
            auto shape=s.kind==5?PreMarshallingShape::RbxNodeRbpZero:
                profiled?PreMarshallingShape::RbxNodeRbpMinus18:PreMarshallingShape::RbxNodeRbpMinus28;
            StacklessGate gate(base+island,shape,data->aggregate.binding.Guard(),data->aggregate.epoch,
                base+s.active,base+static_cast<uintptr_t>(empty),&data->aggregate.individual.AggregateGuard());
            codeSize=gate.Code().size();
            std::memcpy(image+island,gate.Code().data(),codeSize);
        }
        Check(codeSize<stride-512&&codeSize>=12,"exact candidate island extent");
        RUNTIME_FUNCTION entry{island,island+static_cast<uint32_t>(codeSize),meta};
        Check(RtlAddFunctionTable(&entry,1,base)!=0,"register CP2.5 candidate metadata");
        alignas(16) std::array<uint64_t,8192> stack{};
        for(size_t k=0;k<stack.size();++k)stack[k]=base+0x1000+k*8;
        CONTEXT initial{};
        initial.ContextFlags=CONTEXT_FULL;
        initial.Rsp=reinterpret_cast<DWORD64>(stack.data()+64);
        initial.Rbp=initial.Rsp+0x100;initial.Rbx=0x2233445566778899ull;
        initial.Rsi=0x3333;initial.Rdi=0x4444;initial.R12=0x1212;
        initial.R13=0x1313;initial.R14=0x1414;initial.R15=0x1515;
        // Test actual island entry and conditional exits. No original CET
        // instructions or language-specific handlers execute in this fixture.
        std::vector<uint32_t> pcs{island,island+static_cast<uint32_t>(codeSize)-6};
        if(s.kind>=2)pcs.push_back(island+static_cast<uint32_t>(codeSize)-12);
        if(s.kind>=4)pcs.push_back(island+static_cast<uint32_t>(codeSize)-26);
        if(s.kind<2){
            pcs.push_back(island+static_cast<uint32_t>(codeSize)-((!profiled&&s.kind==0)?17:14)-6);
            if(relocatedReturn)pcs.push_back(static_cast<uint32_t>(relocatedReturn-base));
        }
        for(DWORD kind:{DWORD{UNW_FLAG_NHANDLER},DWORD{UNW_FLAG_EHANDLER},DWORD{UNW_FLAG_UHANDLER}}){
            const auto expected=UnwindAt(image,original,s.guard,initial,kind);
            Check(expected.context.Rsp>initial.Rsp&&expected.context.Rsp<reinterpret_cast<DWORD64>(stack.data()+stack.size()),
                  "exact original reference unwind stack");
            for(auto pc:pcs){
                DWORD64 foundBase=0;
                auto* found=RtlLookupFunctionEntry(base+pc,&foundBase,nullptr);
                Check(found&&foundBase==base&&found->BeginAddress==entry.BeginAddress&&
                      found->EndAddress==entry.EndAddress,"candidate runtime lookup");
                auto actual=UnwindAt(image,*found,pc,initial,kind);
                Check(SameFrame(expected,actual),"CP2.5 exact-image OS unwind frame mismatch");
                if(kind&&expected.handler){
                    Check(actual.handler==reinterpret_cast<PEXCEPTION_ROUTINE>(base+handlerRva)&&
                          expected.handlerData&&actual.handlerData,"candidate handler identity");
                    PersonalityMap map;
                    map.imageBase=base;map.original=original;map.island=entry;
                    map.originalHandler=expected.handler;map.originalHandlerData=expected.handlerData;
                    map.originalPc=base+s.guard;
                    if(relocatedReturn){
                        map.mode=ControlPcMode::GuardWithRelocatedReturn;
                        map.islandReturn=relocatedReturn;map.originalReturn=base+s.active;
                    }
                    DISPATCHER_CONTEXT source{},mapped{};
                    source.ImageBase=base;source.ControlPc=base+pc;source.FunctionEntry=found;
                    source.LanguageHandler=actual.handler;source.HandlerData=actual.handlerData;
                    source.ScopeIndex=7;
                    const auto expectedPc=relocatedReturn==base+pc?base+s.active:base+s.guard;
                    Check(map.Translate(source,mapped)&&mapped.ControlPc==expectedPc&&
                          mapped.HandlerData==expected.handlerData&&mapped.LanguageHandler==expected.handler&&
                          mapped.ScopeIndex==7,"candidate original personality translation");
                }else Check(!actual.handler,"unexpected candidate handler");
            }
        }
        Check(RtlDeleteFunctionTable(&entry)!=0,"retire exact candidate metadata");
        std::cout<<"CP2.5 exact "<<(profiled?"profiler":"official")<<" OS unwind/handler mapping site 0x"<<std::hex<<s.guard<<std::dec<<" PASS\n";
    }
    data->~ProofData();VirtualFree(image,0,MEM_RELEASE);
}
int main(int argc,char** argv){
    if(argc==2){Cp25ExactUnwind(std::filesystem::path(argv[1]));return 0;}
    Check(argc==1,"unexpected proof arguments");
    Cp25LockedClearReplay();
    Cp25LockedClearReplay(true);
    DualClearArena();
    Cp25IndividualGate(ObserverPhase::Before);
    Cp25IndividualGate(ObserverPhase::After);
    Cp25IndividualGate(ObserverPhase::Before,true);
    Cp25IndividualGate(ObserverPhase::After,true);
    Cp25IndividualGate(ObserverPhase::Before,true,true);
    Cp25IndividualGate(ObserverPhase::After,true,true);
    Cp25BiasedChainGate();
    Cp25BiasedChainGate(true);
    ObserverSiteTransaction();
    ColdInvocationFrame();
    Cp25ColdInvocationFrame();
    Cp25ColdInvocationFrame(true);
    IndividualLoop();
    IndividualLoop(ObserverPhase::After);
    Check(__readgsqword(0x48)==GetCurrentThreadId(),"TEB owner thread identity");
    Arena a;Check(a.p!=nullptr,"allocate research gate arena");
    auto* d=new(a.p+GuardArena::CodeBytes) Data;
    // Fixture prologue: push preserved chain register; mov r14/r15,rcx;
    // jmp island. Active successor tests the original cmp flags (ZF=1).
    // Empty successor overwrites flags as in CET and returns 2.
    Run runs[2]{};
    for(int i=0;i<2;++i){
        bool r15=i==1;
        auto* entry=a.p+i*GuardArena::GateStride;
        uint8_t prologue[]={0x41,r15?uint8_t{0x57}:uint8_t{0x56},
                            0x49,0x89,r15?uint8_t{0xcf}:uint8_t{0xce},
                            0xe9,0,0,0,0};
        // island at +128; jump displacement from end of prologue.
        int32_t displacement=128-sizeof(prologue);
        std::memcpy(prologue+6,&displacement,4);std::memcpy(entry,prologue,sizeof(prologue));
        uint8_t active[]={0x0f,0x94,0xc0,0x0f,0xb6,0xc0,0x41,r15?uint8_t{0x5f}:uint8_t{0x5e},0xc3};
        uint8_t empty[]={0xb8,2,0,0,0,0x41,r15?uint8_t{0x5f}:uint8_t{0x5e},0xc3};
        std::memcpy(entry+32,active,sizeof(active));std::memcpy(entry+64,empty,sizeof(empty));
        StacklessGate gate(reinterpret_cast<uintptr_t>(entry+128),r15,d->binding.Guard(),d->epoch,
            reinterpret_cast<uintptr_t>(entry+32),reinterpret_cast<uintptr_t>(entry+64),&d->individual.AggregateGuard());
        Check(gate.Code().size()<GuardArena::GateStride-128,"gate fixture overflow");
        std::memcpy(entry+128,gate.Code().data(),gate.Code().size());
        std::cout<<"Stackless gate "<<(r15?"r15":"r14")<<" bytes="<<gate.Code().size()<<"\n";
        runs[i]=reinterpret_cast<Run>(entry);
    }
    DWORD old=0;Check(VirtualProtect(a.p,GuardArena::CodeBytes,PAGE_EXECUTE_READ,&old)!=0,"W^X code page");
    Check(FlushInstructionCache(GetCurrentProcess(),a.p,GuardArena::CodeBytes)!=0,"flush fixture");
    alignas(8) Chain f;alignas(8) Chain foreign;
    const auto thread=GetCurrentThreadId();
    auto verify=[&](Chain& chain,int expected,const char* reason){
        for(auto run:runs)Check(run(chain.bytes.data())==expected,reason);
    };
    verify(f,1,"no binding must preserve stock active");
    f.bytes[112]=std::byte{1};verify(f,2,"stock empty always wins");f.bytes[112]=std::byte{0};
    auto id=f.Identity();Check(static_cast<bool>(id),"fixture membership");
    auto handle=d->binding.Bind(thread,d->epoch.Current(),id);
    Check(handle!=0,"bind");verify(f,1,"new binding starts active");
    Check(d->binding.SetDemand(thread,handle,false),"sleep");
    verify(f,2,"dormant bypass");verify(foreign,1,"unmanaged chain");
    std::array<Chain,128> extra{};
    Chain* second=nullptr;
    for(auto& x:extra)if(LiveObserverBinding::Index(x.Identity().chain)!=LiveObserverBinding::Index(id.chain)){second=&x;break;}
    Check(second!=nullptr,"distinct second actual gate bucket");
    const auto secondHandle=d->binding.Bind(thread,d->epoch.Current(),second->Identity());
    Check(secondHandle&&secondHandle!=handle&&d->binding.SetDemand(thread,secondHandle,false),"independent second target");
    verify(*second,2,"second dormant target");
    Check(d->binding.SetDemand(thread,handle,true),"wake only first target");
    verify(f,1,"first active");verify(*second,2,"second still asleep");
    Check(d->binding.SetDemand(thread,handle,false),"sleep first again");
    Check(d->binding.Release(thread,secondHandle),"release only second");
    verify(*second,1,"released second stock");verify(f,2,"first unaffected");
    f.bytes[113]=std::byte{1};verify(f,1,"GC obligation");f.bytes[113]=std::byte{0};
    f.Word(32,id.storage+16);f.Word(40,id.storage+16);verify(f,1,"mixed Before");
    f.Word(32,id.storage+8);f.Word(40,id.storage+8);
    f.Vector(48,0x6000,0x6008,0x6010);verify(f,1,"After");
    f.Vector(48,0x6000,0x6000,0x6010);verify(f,2,"allocated empty After");
    f.Vector(48,0,0,8);verify(f,1,"malformed After capacity");f.Vector(48,0,0,0);
    f.Vector(80,0x7000,0x7008,0x7010);verify(f,1,"Override");f.Vector(80,0,0,0);
    f.callback+=8;verify(f,1,"different Context");f.callback-=8;
    f.Word(24,0x8000);verify(f,1,"unknown vector storage must not dereference");f.Word(24,id.storage);
    f.Word(0,0x9000);verify(f,1,"different trampoline");f.Word(0,id.trampoline);
    std::thread other([&]{
        Check(__readgsqword(0x48)==GetCurrentThreadId(),"foreign TEB identity");
        verify(f,2,"exact dormant chain on callback thread");
        verify(foreign,1,"unmanaged chain on callback thread");
        Check(d->binding.SetDemand(GetCurrentThreadId(),handle,true),"cross-thread wake");
        verify(f,1,"callback thread sees own wake");
    });other.join();
    verify(f,1,"preparation thread sees completed cross-thread wake");
    Check(d->binding.SetDemand(thread,handle,false),"sleep again");verify(f,2,"immediate sleep");
    {DispatchEpoch::Invalidation clear(d->epoch);verify(f,1,"Clear in progress");}
    verify(f,1,"pointer reuse after Clear");
    auto next=d->binding.Bind(thread,d->epoch.Current(),id);
    Check(next&&next!=handle,"new handle");verify(f,1,"rebound active");
    Check(!d->binding.SetDemand(thread,handle,false),"stale transition");
    Check(d->binding.SetDemand(thread,next,false),"new sleep");verify(f,2,"new sleep executes");
    Check(d->binding.Release(thread,next),"release");verify(f,1,"released fallback");
    // Actual emitted pre-marshalling guards: two independent managed
    // contexts, exact cold seal, foreign append and original obligations.
    alignas(8) Chain mixed;
    std::array<uintptr_t,3> members{0x4000,0x4010,0x4020};
    const auto first=reinterpret_cast<uintptr_t>(members.data());
    mixed.Vector(16,first,first+16,first+24);
    auto view=CompiledChainView::ReadBefore(reinterpret_cast<uintptr_t>(mixed.bytes.data()),mixed.bytes);
    auto reader=[&](uintptr_t at,uintptr_t& value)noexcept{
        if(at<first||at>=first+24||(at&7))return false;
        value=members[(at-first)/8];return true;
    };
    auto ha=d->individual.Bind(thread,d->epoch.Current(),{view.chain,members[0],ObserverPhase::Before});
    Check(ha&&!d->individual.SealBefore(view,reader),"foreign member cannot seal");verify(mixed,1,"foreign stock");
    auto hb=d->individual.Bind(thread,d->epoch.Current(),{view.chain,members[1],ObserverPhase::Before});
    Check(hb&&d->individual.SealBefore(view,reader),"exact full mixed membership");
    Check(d->individual.SetDemand(thread,ha,false),"first mixed sleep");verify(mixed,1,"active neighbor");
    Check(d->individual.SetDemand(thread,hb,false),"second mixed sleep");verify(mixed,2,"both managed asleep before marshalling");
    mixed.Vector(16,first,first+24,first+24);verify(mixed,1,"foreign append stock");
    mixed.Vector(16,first,first+16,first+24);
    mixed.Vector(48,0x6000,0x6008,0x6010);verify(mixed,1,"mixed After stock");mixed.Vector(48,0,0,0);
    mixed.Vector(80,0x7000,0x7008,0x7010);verify(mixed,1,"mixed Override stock");mixed.Vector(80,0,0,0);
    mixed.bytes[113]=std::byte{1};verify(mixed,1,"mixed GC stock");mixed.bytes[113]=std::byte{0};
    mixed.Word(0,0x9000);verify(mixed,1,"mixed foreign trampoline stock");mixed.Word(0,view.trampoline);
    mixed.Vector(16,first+8,first+24,first+24);verify(mixed,1,"changed vector storage stock");
    mixed.Vector(16,first,first+16,first+24);
    std::thread wakeMixed([&]{Check(d->individual.SetDemand(GetCurrentThreadId(),hb,true),"cross-thread mixed wake");});
    wakeMixed.join();verify(mixed,1,"completed wake revokes whole bypass");
    Check(d->individual.SetDemand(thread,hb,false),"mixed sleep");verify(mixed,2,"mixed sleep again");
    // A deferred CET registration only becomes visible once ApplyOverride
    // appends under the exclusive lock. Execute both emitted guards after
    // the append, including a relocation of the owning vector. The queued
    // callback cannot inherit the prior aggregate seal.
    mixed.Vector(16,first,first+24,first+24);
    auto appended=CompiledChainView::ReadBefore(view.chain,mixed.bytes);
    Check(appended&&!d->individual.SealBefore(appended,reader),"unbound deferred member refuses reseal");
    verify(mixed,1,"applied deferred member executes, old seal invalid");
    Check(d->individual.CanSkip(thread,{view.chain,members[0],ObserverPhase::Before})&&
          !d->individual.CanSkip(thread,{view.chain,members[2],ObserverPhase::Before}),
          "old dormant member not confused with deferred member");
    auto hc=d->individual.Bind(thread,d->epoch.Current(),{view.chain,members[2],ObserverPhase::Before});
    Check(hc&&d->individual.SealBefore(appended,reader),"deferred member binds only after invocation");
    verify(mixed,1,"new member initially active");
    Check(d->individual.SetDemand(thread,hc,false),"new member mirrors dormant Lua demand");
    verify(mixed,2,"all three exact members dormant");
    std::array<uintptr_t,4> relocated{members[0],members[1],members[2],0x4030};
    const auto moved=reinterpret_cast<uintptr_t>(relocated.data());
    mixed.Vector(16,moved,moved+32,moved+32);
    verify(mixed,1,"deferred append relocated vector, old seal invalid");
    auto movedView=CompiledChainView::ReadBefore(view.chain,mixed.bytes);
    auto movedReader=[&](uintptr_t at,uintptr_t& value)noexcept{
        if(at<moved||at>=moved+32||(at&7))return false;
        value=relocated[(at-moved)/8];return true;
    };
    Check(movedView&&!d->individual.SealBefore(movedView,movedReader),"foreign relocated append refuses seal");
    Check(!d->individual.CanSkip(thread,{view.chain,relocated[3],ObserverPhase::Before}),
          "foreign late callback retains original dispatch");
    auto hd=d->individual.Bind(thread,d->epoch.Current(),{view.chain,relocated[3],ObserverPhase::Before});
    Check(hd&&d->individual.SealBefore(movedView,movedReader),"exact relocated membership sealed");
    verify(mixed,1,"relocated member starts awake");
    Check(d->individual.SetDemand(thread,hd,false),"relocated member sleep");
    verify(mixed,2,"new seal admits four asleep");
    // Even when every Before observer sleeps, late After/Override must run.
    mixed.Vector(48,0x6000,0x6008,0x6010);verify(mixed,1,"deferred After retains original dispatch");
    mixed.Vector(48,0,0,0);
    mixed.Vector(80,0x7000,0x7008,0x7010);verify(mixed,1,"deferred Override retains original dispatch");
    mixed.Vector(80,0,0,0);
    Check(d->individual.Release(thread,ha),"mixed release");verify(mixed,1,"released mixed stock");
    {DispatchEpoch::Invalidation clear(d->epoch);verify(mixed,1,"mixed Clear stock");}
    // Clear discards queued ownership and revokes existing sleep before
    // pointer reuse. Old requests/handles must never authorize the new chain.
    d->epoch.Disable();
    d->binding.ResetAfterLockedClear();d->individual.ResetAfterLockedClear();
    Check(d->epoch.CompleteLockedClear(),"locked Clear rearm");
    verify(mixed,1,"reused vector after Clear executes stock");
    Check(!d->individual.SetDemand(thread,hc,false)&&!d->individual.SetDemand(thread,hd,false),
          "old deferred handles refused after Clear");
    verify(mixed,1,"stale deferred handles cannot suppress new generation");
    std::cout<<"Deferred append: actual emitted sole/mixed guards, relocation, After/Override, wake and Clear PASS\n";
    d->~Data();
    std::cout<<"Both emitted x64 stackless guards: stock, dormant, wake, foreign, GC, reload PASS\n";
}
