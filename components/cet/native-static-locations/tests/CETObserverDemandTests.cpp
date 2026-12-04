#include "CETObserverBinding.hpp"
#include "CETObserverRequests.hpp"
#include "CETDispatchIdentity.hpp"
#include <cstring>
#include <array>
#include <cstdlib>
#include <iostream>
#include <thread>
using namespace gcet::cet_dispatch;
static void Check(bool pass,const char* why){if(!pass){std::cerr<<why<<'\n';std::abort();}}
static void CrossThreadSole(){
    DispatchEpoch epoch;
    ObserverBinding binding(epoch);
    SoleBeforeIdentity id{0x1000,0x2000,0x3000,0x4000,0x5000};
    auto foreign=id;foreign.context+=8;
    ObserverBinding::Handle h=0;
    const auto token=epoch.Current();
    // Preparation/control and actual managed callback are distinct threads.
    std::thread callback([&]{
        h=binding.Bind(2,token,id);
        Check(h&&!binding.CanBypass(2,id),"callback binds active on different thread");
        Check(binding.SetDemand(2,h,false),"callback publishes existing Lua sleep");
    });callback.join();
    Check(binding.HasLiveBinding()&&binding.CanBypass(1,id),"scheduler sees published sleep");
    std::thread dispatcher([&]{
        Check(binding.CanBypass(3,id)&&!binding.CanBypass(3,foreign),"exact identity across threads");
    });dispatcher.join();
    Check(binding.SetDemand(1,h,true),"scheduler wake");
    std::thread awakened([&]{Check(!binding.CanBypass(2,id),"completed wake observed by callback");});awakened.join();
    Check(binding.SetDemand(1,h,false),"scheduler sleep");
    // Actual concurrent dispatch and control (no sleep/active count claim
    // during an in-flight transition). Every completed wake must be seen.
    std::atomic<unsigned> phase{0};
    std::thread reader([&]{
        for(unsigned i=1;i<=2000;++i){
            while(phase.load(std::memory_order_acquire)!=2*i-1)std::this_thread::yield();
            Check(!binding.CanBypass(2,id),"completed wake lost");
            Check(!binding.CanBypass(2,foreign),"foreign admitted");
            phase.store(2*i,std::memory_order_release);
        }
    });
    for(unsigned i=1;i<=2000;++i){
        Check(binding.SetDemand(1,h,true),"wake cycle");
        phase.store(2*i-1,std::memory_order_release);
        while(phase.load(std::memory_order_acquire)!=2*i)std::this_thread::yield();
        Check(binding.SetDemand(1,h,false),"sleep cycle");
    }
    reader.join();
    {DispatchEpoch::Invalidation clear(epoch);
     Check(!binding.CanBypass(2,id)&&!binding.SetDemand(1,h,false),"Clear revokes sleep");}
    auto next=binding.Bind(3,epoch.Current(),id);
    Check(next&&next!=h&&!binding.CanBypass(2,id),"same identity fresh epoch active");
    Check(!binding.SetDemand(1,h,false)&&!binding.Release(1,h),"stale handle cannot mutate new record");
    Check(binding.SetDemand(1,next,false),"fresh sleep");
    std::thread release([&]{Check(binding.Release(2,next),"cross-thread release");});release.join();
    Check(!binding.CanBypass(3,id)&&!binding.HasLiveBinding(),"release revokes authorization");
    Check(!binding.Bind(2,epoch.Current(),foreign),"changed immutable identity refused");
    auto again=binding.Bind(2,epoch.Current(),id);
    Check(again&&again!=next&&!binding.CanBypass(1,id),"same identity rebind starts active");
}
static void MultipleSole(){
    DispatchEpoch epoch;LiveObserverBinding m(epoch);
    SoleBeforeIdentity a{0x1000,0x2000,0x3000,0x4000,0x5000};
    auto b=a;b.chain+=16;b.context+=8;b.storage+=8;
    auto collision=a;collision.chain+=0x400;collision.context+=16;
    Check(LiveObserverBinding::Index(a.chain)!=LiveObserverBinding::Index(b.chain),"distinct fixture slots");
    Check(LiveObserverBinding::Index(a.chain)==LiveObserverBinding::Index(collision.chain),"fixture collision");
    const auto ha=m.Bind(1,epoch.Current(),a),hb=m.Bind(2,epoch.Current(),b);
    Check(ha&&hb&&ha!=hb,"independent handles");
    Check(!m.Bind(3,epoch.Current(),collision),"collision refuses only incoming identity");
    Check(m.SetDemand(1,ha,false)&&m.SetDemand(2,hb,false),"both sleep");
    Check(m.CanBypass(3,a)&&m.CanBypass(4,b)&&!m.CanBypass(3,collision),"exact independent identity");
    std::thread wake([&]{Check(m.SetDemand(4,ha,true),"cross-thread wake A");});wake.join();
    Check(!m.CanBypass(3,a)&&m.CanBypass(3,b),"wake A leaves B asleep");
    Check(m.Release(2,ha)&&!m.SetDemand(1,ha,false)&&m.CanBypass(3,b),"stale A leaves B asleep");
    epoch.Disable();
    Check(!m.CanBypass(3,b),"Clear disables all old records");
    // No readers in fixture: mirrors actual exclusive CET lease.
    m.ResetAfterLockedClear();
    Check(epoch.CompleteLockedClear(),"complete locked Clear");
    auto hc=m.Bind(1,epoch.Current(),collision);
    Check(hc&&hc!=ha&&hc!=hb&&m.SetDemand(2,hc,false),"slot safely reused after locked Clear");
    Check(!m.SetDemand(2,ha,true)&&!m.Release(2,hb)&&m.CanBypass(3,collision),"stale handles cannot affect new identity");
}
static void ExactBeforeMembership(){
    std::array<std::byte,CompiledChainView::Size> bytes{};
    auto word=[&](size_t at,uintptr_t value){std::memcpy(bytes.data()+at,&value,sizeof(value));};
    word(0,0x2000);word(8,0x3000);word(24,0x4000);word(32,0x4010);word(40,0x4020);
    word(56,0x5000);word(64,0x5008);word(72,0x5010);
    auto view=CompiledChainView::ReadBefore(0x1000,bytes);
    Check(static_cast<bool>(view),"mixed Before identity with After");
    unsigned reads=0;
    auto read=[&](uintptr_t at,uintptr_t& value)noexcept{++reads;value=at==0x4000?0x6000:0x7000;return true;};
    Check(CompiledChainView::ReadBeforeContext(view,0x4008,read)==0x7000&&reads==1,"exact actual iterator, not first subscriber");
    for(auto invalid:{uintptr_t{0x3ff8},uintptr_t{0x4001},uintptr_t{0x4010},uintptr_t{0x5000}})
        Check(!CompiledChainView::ReadBeforeContext(view,invalid,read)&&reads==1,"foreign iterator never dereferenced");
    // The sole authorization must agree with the actual recovered
    // invocation identity and iterator, not only the number of members.
    word(32,0x4008);word(56,0);word(64,0);word(72,0);
    auto sole=CompiledChainView::Read(0x1000,bytes,read);
    auto soleView=CompiledChainView::ReadBefore(0x1000,bytes);
    Check(sole&&soleView,"sole fixture");
    Check(CompiledChainView::ReadInvocationContext(soleView,0x4000,&sole,read)==sole.context,
          "exact sole protected invocation admitted");
    auto foreign=soleView;foreign.chain+=8;
    const auto readsBefore=reads;
    Check(!CompiledChainView::ReadInvocationContext(foreign,0x4000,&sole,read)&&
          !CompiledChainView::ReadInvocationContext(soleView,0x5000,&sole,read)&&
          reads==readsBefore,"foreign chain/iterator refused before dereference");
    auto changed=sole;changed.context+=8;
    Check(!CompiledChainView::ReadInvocationContext(soleView,0x4000,&changed,read),
          "changed sole Context refused");
    auto grown=soleView;grown.last+=8;
    Check(!CompiledChainView::ReadInvocationContext(grown,0x4000,&sole,read),
          "sole membership drift refused");
    Check(CompiledChainView::ReadInvocationContext(grown,0x4008,nullptr,read)==0x7000,
          "same exact invocation proof retained for mixed");
    bytes[CompiledChainView::GC]=std::byte{1};
    Check(!CompiledChainView::ReadBefore(0x1000,bytes),"GC obligation refused");
    bytes[CompiledChainView::GC]=std::byte{0};
    word(88,0x8000);word(96,0x8008);word(104,0x8010);
    Check(!CompiledChainView::ReadBefore(0x1000,bytes),"Override obligation refused");
}
static void SameTargetRequests(){
    ObserverRequests<4> requests;
    auto* a=requests.Add(10,20,true);
    auto* b=requests.Add(10,20,true,true);
    auto* legacy=requests.Add(10,20,false);
    Check(a&&b&&legacy&&a->ticket>0&&b->ticket>a->ticket&&!a->after&&b->after,"independent phase requests within one target");
    const auto oldA=a->ticket,oldB=b->ticket;
    Check(!requests.Add(10,20,false)&&!requests.Add(10,20,false,true)&&requests.Legacy(10,20)==legacy,"legacy target remains unique and Before only");
    Check(requests.Ticket(oldA)==a&&requests.Ticket(oldB)==b&&requests.PendingTarget(10,20),"ticket-scoped lookup");
    a->handle=100;a->chain=1000;a->context=2000;
    Check(requests.Claimed(1000,2000)==a&&!requests.Claimed(1000,2016),"exact duplicate recognition");
    *b={};
    Check(!requests.Ticket(oldB)&&requests.Ticket(oldA)==a&&requests.PendingTarget(10,20),"cancel B retains A and legacy");
    requests.Poison(*a);
    Check(!requests.Ticket(oldA)&&requests.Claimed(1000,2000)==a&&!a->Pending(),"duplicate tombstone until Clear");
    auto* c=requests.Add(10,20,true);
    Check(c&&c->ticket>oldB&&c!=a,"no reuse of poisoned identity or tickets");
    requests.ResetAfterLockedClear();
    auto* fresh=requests.Add(10,20,true);
    Check(fresh&&fresh->ticket>oldB&&!requests.Ticket(oldA)&&!requests.Claimed(1000,2000),"Clear removes identities not ticket sequence");
}
static void SealedBefore(){
    DispatchEpoch epoch;LiveIndividualObserverBinding m(epoch);
    std::array<uintptr_t,3> members{0x4000,0x4010,0x4020};
    const auto start=reinterpret_cast<uintptr_t>(members.data());
    BeforeChainIdentity view{0x1000,0x2000,0x3000,start,start+16};
    auto reader=[&](uintptr_t at,uintptr_t& value)noexcept{
        if(at<start||at>=start+24||(at&7))return false;
        value=members[(at-start)/8];return true;
    };
    auto ha=m.Bind(1,epoch.Current(),{view.chain,members[0],ObserverPhase::Before});
    Check(ha&&!m.SealBefore(view,reader),"unmanaged member cannot seal");
    auto hb=m.Bind(2,epoch.Current(),{view.chain,members[1],ObserverPhase::Before});
    Check(hb&&m.SealBefore(view,reader),"exact complete Before membership sealed");
    Check(m.SetDemand(1,ha,false)&&!m.CanBypassSealed(view),"one active member prevents bypass");
    Check(m.SetDemand(2,hb,false)&&m.CanBypassSealed(view),"all exact members asleep");
    auto appended=view;appended.last+=8;
    Check(!m.CanBypassSealed(appended)&&!m.SealBefore(appended,reader),"unknown append remains stock");
    auto moved=view;moved.trampoline+=8;
    Check(!m.CanBypassSealed(moved)&&!m.CanBypassSealed(view,1)&&
          !m.CanBypassSealed(view,0,1)&&!m.CanBypassSealed(view,0,0,true),"identity and obligations retained");
    std::thread wake([&]{Check(m.SetDemand(3,hb,true),"sealed aggregate cross-thread wake");});wake.join();
    Check(!m.CanBypassSealed(view)&&m.CanSkip(1,{view.chain,members[0],ObserverPhase::Before}),"wake only one member");
    Check(m.SetDemand(2,hb,false)&&m.CanBypassSealed(view),"sleep reseals authorization");
    auto hc=m.Bind(3,epoch.Current(),{view.chain,members[2],ObserverPhase::Before});
    Check(hc&&m.SealBefore(appended,reader)&&!m.CanBypassSealed(appended),"new exact membership resealed active");
    Check(m.SetDemand(3,hc,false)&&m.CanBypassSealed(appended)&&!m.CanBypassSealed(view),"all appended members asleep");
    Check(m.Release(2,hb)&&!m.CanBypassSealed(appended),"release revokes aggregate");
    epoch.Disable();Check(!m.CanBypassSealed(appended),"Clear revokes seal");
    m.ResetAfterLockedClear();Check(epoch.CompleteLockedClear()&&!m.CanBypassSealed(appended),"no stale seal after Clear");
}
static void DeferredRegistrationLifecycle(){
    DispatchEpoch epoch;LiveIndividualObserverBinding bindings(epoch);
    ObserverRequests<8> requests;
    std::array<uintptr_t,4> members{0x4000,0x4010,0x4020,0x4030};
    const auto first=reinterpret_cast<uintptr_t>(members.data());
    BeforeChainIdentity old{0x1000,0x2000,0x3000,first,first+16};
    auto read=[&](uintptr_t at,uintptr_t& out)noexcept{
        if(at<first||at>=first+32||(at&7))return false;
        out=members[(at-first)/8];return true;
    };
    auto a=bindings.Bind(1,epoch.Current(),{old.chain,members[0],ObserverPhase::Before});
    auto b=bindings.Bind(1,epoch.Current(),{old.chain,members[1],ObserverPhase::Before});
    Check(a&&b&&bindings.SealBefore(old,read),"initial owned chain");
    Check(bindings.SetDemand(1,a,false)&&bindings.SetDemand(1,b,false)&&bindings.CanBypassSealed(old),"initial dormant chain");
    auto* pending=requests.Add(0x7000,0x1234,true);
    auto* after=requests.Add(0x7000,0x1234,true,true);
    Check(pending&&after&&pending->Pending()&&after->Pending(),"independent pending registration phases");
    const auto ticket=pending->ticket,afterTicket=after->ticket;
    Check(bindings.CanBypassSealed(old),"unapplied queue does not change current membership");
    auto applied=old;applied.last+=8;
    Check(!bindings.CanBypassSealed(applied)&&!bindings.SealBefore(applied,read),"applied deferred registration cannot inherit old seal");
    Check(!bindings.CanSkip(1,{old.chain,members[2],ObserverPhase::Before}),"new callback first invocation preserved");
    auto h=bindings.Bind(1,epoch.Current(),{old.chain,members[2],ObserverPhase::Before});
    Check(h&&bindings.SealBefore(applied,read)&&!bindings.CanBypassSealed(applied),"new binding starts awake");
    pending->handle=static_cast<int32_t>(h);
    Check(!pending->Pending()&&after->Pending(),"Before bind leaves After request pending");
    Check(bindings.SetDemand(1,h,false)&&bindings.CanBypassSealed(applied),"all current members may now sleep");
    Check(!bindings.CanBypassSealed(applied,1)&&!bindings.CanBypassSealed(applied,0,1),"late phase obligations preserved");
    auto extra=applied;extra.last+=8;
    Check(!bindings.CanBypassSealed(extra)&&!bindings.CanSkip(2,{old.chain,members[3],ObserverPhase::Before}),"unmanaged deferred append remains awake");
    *after={};
    Check(!requests.Ticket(afterTicket)&&requests.Ticket(ticket)==pending,"independent pending cancellation");
    epoch.Disable();bindings.ResetAfterLockedClear();requests.ResetAfterLockedClear();
    Check(epoch.CompleteLockedClear()&&!bindings.CanBypassSealed(applied)&&!requests.Ticket(ticket),"Clear revokes queue and seals");
    Check(!bindings.SetDemand(1,h,false)&&!bindings.SetDemand(1,a,false),"stale handles cannot sleep reused pointers");
    auto* fresh=requests.Add(0x7000,0x1234,true);
    Check(fresh&&fresh->ticket>afterTicket,"new registration generation cannot reuse ticket");
}
static void ExactTrampolineTargets(){
    constexpr uintptr_t base=0x1000,legacyParent=0x2000,cp25Parent=0x3000;
    constexpr uint64_t fullName=0x123456789abcdef0ull;
    std::array<std::byte,0x100> descriptor{};
    auto put=[&](size_t offset,auto value){std::memcpy(descriptor.data()+offset,&value,sizeof(value));};
    put(8,fullName);put(0xa8,uint32_t{1});put(0xb0,legacyParent);put(0xf0,cp25Parent);
    unsigned reads=0;
    auto read=[&](uintptr_t address,auto& value)noexcept{
        ++reads;
        if(address<base||address-base>descriptor.size()-sizeof(value))return false;
        std::memcpy(&value,descriptor.data()+address-base,sizeof(value));return true;
    };
    uintptr_t parent=0;uint64_t name=0;
    for(auto kind:{ImageKind::Official,ImageKind::PinnedProfiler104})
        Check(ReadTrampolineTarget(kind,base,parent,name,read)&&parent==legacyParent&&name==fullName,
              "legacy class parent unchanged");
    for(auto kind:{ImageKind::Cp25Official,ImageKind::Cp25Profiler})
        Check(ReadTrampolineTarget(kind,base,parent,name,read)&&parent==cp25Parent&&name==fullName,
              "CP2.5 must read new parent, not legacy call-map decoy");
    put(0xa8,uint32_t{2});reads=0;
    Check(!ReadTrampolineTarget(ImageKind::Cp25Official,base,parent,name,read)&&reads==1&&!parent&&!name,
          "non-native static/global descriptor refused before parent read");
    put(0xa8,uint32_t{3});
    Check(ReadTrampolineTarget(ImageKind::Cp25Official,base,parent,name,read)&&parent==cp25Parent,
          "native static class descriptor supported");
    reads=0;
    Check(!ReadTrampolineTarget(ImageKind::Unknown,base,parent,name,read)&&!reads,
          "unknown image must never read descriptor");
    Check(!ReadTrampolineTarget(ImageKind::Cp25Official,UINTPTR_MAX-7,parent,name,read)&&!reads,
          "overflow refused before read");
    auto unreadable=[&](uintptr_t address,auto& value)noexcept{
        return address!=base+0xf0&&read(address,value);
    };
    Check(!ReadTrampolineTarget(ImageKind::Cp25Official,base,parent,name,unreadable)&&!parent&&!name,
          "inaccessible parent refuses without partial publication");
    put(0xf0,uintptr_t{0x3001});
    Check(!ReadTrampolineTarget(ImageKind::Cp25Official,base,parent,name,read)&&!parent&&!name,
          "misaligned parent refused");
    std::cout<<"PASS exact legacy and CP2.5 trampoline target layout and scoped refusal\n";
}
int main(){
    ExactTrampolineTargets();
    SameTargetRequests();SealedBefore();DeferredRegistrationLifecycle();
    CrossThreadSole();MultipleSole();ExactBeforeMembership();
    DispatchEpoch epoch;
    constexpr uint64_t owner=17,foreign=18;
    constexpr uintptr_t chain=0x1000;
    IndividualObserverBindings<256> m(epoch);
    IndividualIdentity a{chain,0x3000,ObserverPhase::Before},
        b{chain,0x3010,ObserverPhase::Before}, after{chain,0x3020,ObserverPhase::After},
        unknown{chain,0x3030,ObserverPhase::Before};
    auto ha=m.Bind(owner,epoch.Current(),a),hb=m.Bind(owner,epoch.Current(),b),
        hc=m.Bind(owner,epoch.Current(),after);
    Check(ha&&hb&&hc,"proven independent contexts");
    // Lua's already-computed demand, never native decision making.
    Check(m.SetDemand(owner,ha,false)&&m.SetDemand(owner,hb,false)&&m.SetDemand(owner,hc,false),"sleep");
    Check(m.CanBypassBefore(owner,chain,2,0,0,false),"all Before asleep");
    Check(!m.CanBypassBefore(owner,chain,3,0,0,false)&&!m.CanSkip(owner,unknown),"foreign append");
    Check(!m.CanBypassBefore(owner,chain,2,1,0,false),"After can wake in original");
    Check(!m.CanBypassBefore(owner,chain,2,0,1,false),"Override retained");
    Check(!m.CanBypassBefore(owner,chain,2,0,0,true),"GC retained");
    Check(m.CanSkip(foreign,a)&&m.CanBypassBefore(foreign,chain,2,0,0,false),"exact dormant identity across threads");
    std::thread crossWake([&]{Check(m.SetDemand(foreign,ha,true),"cross-thread individual wake");});crossWake.join();
    Check(!m.CanSkip(owner,a)&&m.CanSkip(owner,b)&&!m.CanBypassBefore(owner,chain,2,0,0,false),"wake A preserves B and revokes aggregate");
    Check(m.SetDemand(owner,ha,true)&&!m.CanBypassBefore(owner,chain,2,0,0,false),"wake revokes bypass");
    std::array<int,3> trace{};size_t n=0;
    if(!m.CanSkip(owner,a)){trace[n++]=1;Check(m.SetDemand(owner,hb,true),"same dispatch wake");}
    if(!m.CanSkip(owner,b))trace[n++]=2;
    Check(m.SetDemand(owner,hc,true),"original wakes After");
    if(!m.CanSkip(owner,after))trace[n++]=3;
    Check(n==3&&trace==std::array<int,3>{1,2,3},"preserve original order");
    Check(m.SetDemand(owner,ha,false)&&m.SetDemand(owner,hb,false),"sleep again");
    std::atomic<unsigned> phase{0};
    std::thread reader([&]{for(unsigned i=1;i<=2000;++i){
        while(phase.load(std::memory_order_acquire)!=i*2-1)std::this_thread::yield();
        Check(!m.CanSkip(foreign,a)&&m.CanSkip(foreign,b)&&!m.CanBypassBefore(foreign,chain,2,0,0,false),"completed individual wake lost");
        phase.store(i*2,std::memory_order_release);
    }});
    for(unsigned i=1;i<=2000;++i){
        Check(m.SetDemand(owner,ha,true),"individual wake cycle");
        phase.store(i*2-1,std::memory_order_release);
        while(phase.load(std::memory_order_acquire)!=i*2)std::this_thread::yield();
        Check(m.SetDemand(owner,ha,false),"individual sleep cycle");
    }
    reader.join();
    Check(m.Release(foreign,hb)&&!m.CanBypassBefore(owner,chain,2,0,0,false),"cross-thread release stock");
    Check(!m.SetDemand(owner,hb,false)&&m.CanSkip(owner,a),"stale B cannot change A");
    const auto old=epoch.Current();
    epoch.Disable();
    Check(!m.CanSkip(owner,a)&&!m.SetDemand(owner,ha,false),"Clear invalidates before destruction");
    m.ResetAfterLockedClear(); // fixture has drained all readers
    Check(epoch.CompleteLockedClear(),"verified new locked callback");
    Check(!m.Bind(owner,old,a),"stale bind refused");
    auto fresh=m.Bind(owner,epoch.Current(),a);
    Check(fresh&&fresh!=ha&&!m.CanSkip(owner,a),"pointer reuse active");
    Check(m.SetDemand(owner,fresh,false)&&m.CanBypassBefore(owner,chain,1,0,0,false),"new epoch count");
    DispatchEpoch e;IndividualObserverBindings<8> table(e);
    auto t1=table.Bind(owner,e.Current(),{0x1000,0x4000,ObserverPhase::Before});
    auto t2=table.Bind(owner,e.Current(),{0x1080,0x4010,ObserverPhase::Before});
    Check(t1&&t2&&table.SetDemand(owner,t1,false)&&table.SetDemand(owner,t2,false),"aggregate collision");
    Check(table.CanBypassBefore(owner,0x1000,1,0,0,false)&&
          !table.CanBypassBefore(owner,0x1080,1,0,0,false)&&
          table.CanSkip(owner,{0x1080,0x4010,ObserverPhase::Before}),"only affected chain refuses bypass");
    Check(table.Release(owner,t1)&&!table.CanBypassBefore(owner,0x1080,1,0,0,false),"no unsafe slot recycling");
    std::cout<<"PASS cross-thread sole binding, wake, release, immutable identity, demand table, append, phase ordering, Clear, aggregate collision\n";
}
