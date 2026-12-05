#include "ControllerGate.hpp"
#include <cstdlib>
#include <cstring>
#include <iostream>
#include <limits>
#include <vector>
using namespace gcet::controller;
#define CHECK(x) do { if(!(x)) { std::cerr<<"FAIL line "<<__LINE__<<": " #x "\n";std::exit(1); } } while(false)
#include "DormancyTriggerTests.hpp"

Record R(unsigned key,unsigned action,float value=0,std::uint64_t slot=257,std::uint64_t device=1) {
    Record r{};r.kind=KeyEvent;r.key=key;r.action=action;r.value=value;r.device=device;r.slot=slot;
    r.payload[0]=std::byte{0x5a};r.tail[15]=std::byte{0xa5};return r;
}
bool Same(const Record& a,const Record& b) {return std::memcmp(&a,&b,sizeof a)==0;}
Sample Neutral(std::uint32_t slot=257,Backend backend=Backend::PlayStation) {
    Sample s{};s.backend=backend;s.slot=slot;s.valid=true;
    if(backend==Backend::PlayStation) s.axes={128,128,128,128};
    return s;
}
struct Fixture {
    Gate gate;std::vector<Record> out;std::vector<GateNotice> events;
    std::uint64_t now{};
    void SampleAt(const Sample& s,std::uint64_t t) {
        now=t;gate.Observe(s,t,[&](const GateNotice& n){events.push_back(n);});
    }
    void Batch(const Record* records,std::size_t n) {
        gate.ProcessBatch(records,n,now,[&](const Record& r){out.push_back(r);},
            [&](const Record& r){out.push_back(r);},
            [&](const GateNotice& n){events.push_back(n);});
    }
    void Batch(const Record& r) {Batch(&r,1);}
    unsigned Count(GateEvent e) const {
        unsigned n=0;for(auto& x:events) if(x.event==e) ++n;return n;
    }
    void Idle(const Sample& s,std::uint64_t begin,std::uint64_t end,const Record& r) {
        for(auto t=begin;t<=end;t+=16) {SampleAt(s,t);Batch(r);}
    }
};
int main() {
    CheckDormancyTrigger();
    // Complete stock packet layouts, activity and acquisition continuity.
    std::array<unsigned char,16> xi{};
    xi[6]=30;xi[7]=30;
    auto xs=DecodeXInput(1,xi.data(),0);
    CHECK(xs.valid && xs.slot==1 && xs.axes[0]==0);
    SampleTracker xt;
    CHECK(!xt.Classify(xs,0).AllNeutral());
    CHECK(xt.Classify(xs,16).AllNeutral());
    xi[6]=31;CHECK(xt.Classify(DecodeXInput(1,xi.data(),0),32).triggers==InputActivity::Active);
    xi[6]=30;xi[4]=1;
    CHECK(xt.Classify(DecodeXInput(1,xi.data(),0),48).buttons==InputActivity::Active);
    xi[4]=0;CHECK(xt.Classify(DecodeXInput(1,xi.data(),0),64).buttons==InputActivity::Active);
    CHECK(xt.Classify(DecodeXInput(1,xi.data(),0),80).AllNeutral());
    CHECK(!DecodeXInput(1,xi.data(),1167).valid);
    CHECK(!xt.Classify(DecodeXInput(1,xi.data(),1167),96).AllNeutral());
    CHECK(!xt.Classify(xs,112).AllNeutral());
    CHECK(xt.Classify(xs,128).AllNeutral());
    CHECK(!xt.Classify(xs,1000).AllNeutral());
    std::array<unsigned char,0x78> ps{};
    ps[4]=127;ps[5]=128;ps[6]=128;ps[7]=127;ps[0x4c]=1;
    auto p=DecodePlayStation(257,ps.data(),0);
    CHECK(p.valid && p.slot==257);
    SampleTracker pt;(void)pt.Classify(p,0);
    CHECK(pt.Classify(p,16).AllNeutral());
    ps[5]=119;CHECK(pt.Classify(DecodePlayStation(257,ps.data(),0),32).leftStick==InputActivity::Active);
    ps[5]=128;ps[8]=1;CHECK(pt.Classify(DecodePlayStation(257,ps.data(),0),48).triggers==InputActivity::Active);
    ps[8]=0;ps[3]=0x80;CHECK(!DecodePlayStation(257,ps.data(),0).valid);
    ps[3]=0;ps[0x4c]=0;CHECK(!DecodePlayStation(257,ps.data(),0).valid);
    ps[0x4c]=1;CHECK(!DecodePlayStation(257,ps.data(),-1).valid);
    CHECK(ClassifyStick(Backend::PlayStation,130,128)==InputActivity::Neutral);
    CHECK(ClassifyStick(Backend::PlayStation,132,128)==InputActivity::Active);
    CHECK(ClassifyStick(Backend::PlayStation,132,128,true)==InputActivity::Neutral);
    CHECK(ClassifyStick(Backend::PlayStation,135,128,true)==InputActivity::Active);

    const auto idle=Neutral();
    const auto drift=R(LeftX,Axis,1.f/255.f);
    const auto rightDrift=R(RightX,Axis,-1.f/255.f);
    const std::array<Record,2> pair{drift,rightDrift};
    Fixture f;
    // 8000ms from the first known continuous neutral sample (t=16).
    for(std::uint64_t t=0;t<=8000;t+=16) {f.SampleAt(idle,t);f.Batch(pair.data(),pair.size());}
    CHECK(f.Count(GateEvent::Sleep)==0 && f.out.size()==1002);
    for(std::size_t i=0;i<f.out.size();++i) CHECK(Same(f.out[i],pair[i%2]));
    f.out.clear();f.SampleAt(idle,8016);f.Batch(pair.data(),pair.size());
    CHECK(f.Count(GateEvent::Sleep)==1 && f.Count(GateEvent::Suppressing)==1);
    auto zero=drift;zero.value=0.f;auto zeroR=rightDrift;zeroR.value=0.f;
    CHECK(f.out.size()==2 && Same(f.out[0],zero) && Same(f.out[1],zeroR));
    f.out.clear();
    auto minor=idle;minor.axes[0]=132; // within dormant wake radius, outside sleep radius
    f.Idle(minor,8032,9632,R(LeftX,Axis,9.f/255.f));
    CHECK(f.out.empty() && f.Count(GateEvent::Wake)==0);
    // The full first wake batch survives, including preceding drift.
    auto motion=idle;motion.axes[2]=255;
    f.SampleAt(motion,9648);
    const std::array<Record,2> wake{drift,R(RightX,Axis,1.f)};
    f.Batch(wake.data(),wake.size());
    CHECK(f.Count(GateEvent::Wake)==1 && f.events.back().discarded==103);
    CHECK(f.out.size()==2 && Same(f.out[0],wake[0]) && Same(f.out[1],wake[1]));

    // Each activity category independently prevents or wakes dormancy.
    for(unsigned kind=0;kind<4;++kind) {
        Fixture q;q.Idle(idle,0,8016,drift);
        CHECK(q.Count(GateEvent::Sleep)==1);
        auto active=idle;
        if(kind==0) active.axes[0]=255;
        if(kind==1) active.axes[2]=0;
        if(kind==2) active.buttons=8;
        if(kind==3) active.rt=255;
        q.out.clear();q.SampleAt(active,8032);q.Batch(drift);
        CHECK(q.Count(GateEvent::Wake)==1 && q.out.size()==1 && Same(q.out[0],drift));
        q.Idle(active,8048,18048,drift);CHECK(q.Count(GateEvent::Sleep)==1);
        q.Idle(idle,18064,26080,drift);CHECK(q.Count(GateEvent::Sleep)==2);
    }

    // Ordinary START press/release (including a long hold) are untouched.
    Fixture g;g.Idle(idle,0,8016,drift);g.out.clear();
    const auto start=R(255,Press,1),release=R(255,Release);
    auto held=idle;held.buttons=8;g.SampleAt(held,8032);
    const std::array<Record,2> startBatch{drift,start};g.Batch(startBatch.data(),2);
    CHECK(g.out.size()==2 && Same(g.out[0],drift) && Same(g.out[1],start));
    for(std::uint64_t t=8048;t<=11040;t+=16) g.SampleAt(held,t);
    g.SampleAt(idle,11056);g.Batch(release);
    CHECK(Same(g.out.back(),release) && g.Count(GateEvent::Sleep)==1);

    // Contradictory emitted event wakes before the entire device batch.
    Fixture c;c.Idle(idle,0,8016,drift);c.out.clear();
    c.SampleAt(idle,8032);
    const std::array<Record,2> edge{drift,R(136,Release)};
    c.Batch(edge.data(),2);
    CHECK(c.Count(GateEvent::Wake)==1 && c.out.size()==2 && Same(c.out[0],edge[0]) && Same(c.out[1],edge[1]));
    Fixture nan;nan.Idle(idle,0,8016,drift);nan.out.clear();nan.SampleAt(idle,8032);
    auto bad=R(LeftY,Axis,std::numeric_limits<float>::quiet_NaN());
    const std::array<Record,2> malformed{drift,bad};nan.Batch(malformed.data(),2);
    CHECK(nan.Count(GateEvent::Wake)==1 && nan.out.size()==2 && Same(nan.out[1],bad));

    // Invalid acquisition, long gap, missing new sample, unrecognized
    // context and index collisions are fail-open, including residual zeros.
    for(unsigned kind=0;kind<5;++kind) {
        Fixture q;q.Idle(idle,0,8016,drift);q.out.clear();
        auto invalid=idle;invalid.valid=false;
        if(kind==0) q.SampleAt(invalid,8032);
        if(kind==1) q.SampleAt(idle,9000);
        if(kind==2) q.now=8032; // no fresh acquisition since last append
        if(kind==3) q.SampleAt(idle,8032);
        if(kind==4) {q.SampleAt(idle,8032);q.SampleAt(Neutral(257,Backend::XInput),8032);}
        auto r=kind==3?R(LeftX,Axis,1.f/255.f,257,2):drift;
        q.Batch(r);
        CHECK(q.out.size()==1 && Same(q.out[0],r) && q.Count(GateEvent::Wake)==1);
    }

    // Another device remains awake and does not wake the idle pad.
    Fixture m;auto other=Neutral(4,Backend::XInput);other.axes[0]=32767;
    const auto otherRecord=R(LeftX,Axis,1.f,4,9);
    const std::array<Record,2> mixed{drift,otherRecord};
    for(std::uint64_t t=0;t<=8016;t+=16) {
        m.SampleAt(idle,t);m.SampleAt(other,t);m.Batch(mixed.data(),2);
    }
    m.out.clear();m.SampleAt(idle,8032);m.SampleAt(other,8032);m.Batch(mixed.data(),2);
    CHECK(m.out.size()==1 && Same(m.out[0],otherRecord) && m.Count(GateEvent::Wake)==0);
    // Unclassified axis/button data is never discarded. Unknown last
    // delivered stick state is explicitly zeroed once when sleep admits it.
    auto newAxis=R(RightY,Axis,1.f/255.f);
    m.out.clear();m.SampleAt(idle,8048);m.Batch(newAxis);
    CHECK(m.out.size()==1 && m.out[0].value==0.f);
    m.out.clear();m.SampleAt(idle,8064);m.Batch(newAxis);CHECK(m.out.empty());
    auto otherZero=R(200,Axis,0.f);
    m.SampleAt(idle,8080);m.Batch(otherZero);
    CHECK(m.out.size()==1 && Same(m.out[0],otherZero));
    std::cout<<"PASS 8-second automatic gate, full wake batches, zero-once cleanup, native samples, ordinary START, held input, discontinuities, identity isolation\n";
}
