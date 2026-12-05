#include "ControllerGate.hpp"
#include "ControllerSamples.hpp"
#include <cstdlib>
#include <iostream>
#include <vector>
using namespace gcet::controller;
#define CHECK(x) do { if(!(x)) { std::cerr<<"FAIL line "<<__LINE__<<": " #x "\n";std::exit(1); } } while(false)
#include "DormancyTriggerTests.hpp"
Record R(unsigned key,unsigned action,float value=0,std::uint64_t device=1) {
    Record r{};r.kind=KeyEvent;r.key=key;r.action=action;r.value=value;r.device=device;return r;
}
int main() {
    CheckDormancyTrigger();
    Gate gate;std::vector<Record> out;std::vector<bool> states;
    std::uint64_t now=0,clocks=0;
    auto feed=[&](Record r) {
        gate.Process(r,[&]{++clocks;return now;},[&](const Record& v){out.push_back(v);},
            [&](const Record& v){out.push_back(v);},[&](bool on){states.push_back(on);});
    };
    for(int i=0;i<10000;++i) {feed(R(136,Press,1));feed(R(136,Release));feed(R(152,Axis,0.2f));}
    CHECK(out.empty() && clocks==0 && !gate.Enabled());
    feed(R(Start,Press,1));now=2499;feed(R(Start,Release));CHECK(!gate.Enabled() && out.empty());
    now=3000;feed(R(PlayStationOptions,Press,1));now=5500;feed(R(PlayStationOptions,Release));
    CHECK(gate.Enabled() && out.empty() && states.size()==1);
    // Disabled-period buttons must not deliver an unmatched release after wake.
    feed(R(138,Release));CHECK(out.empty());
    feed(R(136,Press,1));feed(R(152,Axis,0.5f));CHECK(out.size()==2);
    now=6000;feed(R(Start,Press,1));now=6100;feed(R(Start,Release));
    CHECK(out.size()==4 && out[2].key==Start && out[2].action==Press && out[3].action==Release);
    now=7000;feed(R(Start,Press,1));now=8000;feed(R(Start,Press,1));now=9500;feed(R(Start,Release));
    CHECK(!gate.Enabled() && states.size()==2 && out.size()==6);
    CHECK(out[4].key==136 && out[4].action==Release && out[4].value==0);
    CHECK(out[5].key==152 && out[5].action==Axis && out[5].value==0);
    for(int i=0;i<1000;++i)feed(R(136,Press,1));
    CHECK(out.size()==6);
    now=10000;feed(R(Start,Press,1,1));now=13000;feed(R(Start,Release,0,2));
    CHECK(!gate.Enabled());feed(R(Start,Release,0,1));CHECK(gate.Enabled());
    CHECK(out.size()==6);
    for(unsigned i=0;i<129;++i) feed(R(1000+i,Press,1));
    CHECK(!gate.TrackingComplete());now=14000;feed(R(Start,Press,1));now=16500;feed(R(Start,Release));
    CHECK(gate.Enabled()); // never strand untracked held keys
    Gate enabledAtStartup{true};
    out.clear();states.clear();now=0;
    auto activeFeed=[&](Record r) {
        enabledAtStartup.Process(r,[&]{return now;},[&](const Record& v){out.push_back(v);},
            [&](const Record& v){out.push_back(v);},[&](bool on){states.push_back(on);});
    };
    CHECK(enabledAtStartup.Enabled());
    activeFeed(R(136,Press,1));
    CHECK(out.size()==1 && out[0].action==Press);
    activeFeed(R(Start,Press,1));now=2500;activeFeed(R(Start,Release));
    CHECK(!enabledAtStartup.Enabled() && states.size()==1 && !states[0]);
    CHECK(out.size()==2 && out[1].key==136 && out[1].action==Release);
    activeFeed(R(136,Press,1));activeFeed(R(136,Release));CHECK(out.size()==2);
    now=3000;activeFeed(R(Start,Press,1));now=5500;activeFeed(R(Start,Release));
    CHECK(enabledAtStartup.Enabled() && states.size()==2 && states[1]);
    CHECK(out.size()==2);
    // Native acquisition adapters classify complete packets, including PS
    // quantization, failure/invalid flags, trigger cutoffs and button edges.
    std::array<unsigned char,16> xi{};
    xi[6]=30;xi[7]=30;
    auto xs=DecodeXInput(1,xi.data(),0);
    CHECK(xs.valid && xs.slot==1 && xs.axes[0]==0);
    SampleTracker xt;
    CHECK(!xt.Classify(xs,0).AllNeutral()); // first sample edge continuity unknown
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
    CHECK(!xt.Classify(xs,1000).AllNeutral()); // gap invalidates prior sample
    std::array<unsigned char,0x78> ps{};
    ps[4]=127;ps[5]=128;ps[6]=128;ps[7]=127;ps[0x4c]=1;
    auto psSample=DecodePlayStation(257,ps.data(),0);
    CHECK(psSample.valid && psSample.slot==257);
    SampleTracker pt;
    (void)pt.Classify(psSample,0);
    CHECK(pt.Classify(psSample,16).AllNeutral());
    ps[5]=119;CHECK(pt.Classify(DecodePlayStation(257,ps.data(),0),32).leftStick==InputActivity::Active);
    ps[5]=128;ps[8]=1;CHECK(pt.Classify(DecodePlayStation(257,ps.data(),0),48).triggers==InputActivity::Active);
    ps[8]=0;ps[3]=0x80;CHECK(!DecodePlayStation(257,ps.data(),0).valid);
    ps[3]=0;ps[0x4c]=0;CHECK(!DecodePlayStation(257,ps.data(),0).valid);
    ps[0x4c]=1;CHECK(!DecodePlayStation(257,ps.data(),-1).valid);
    // Unknown menu never admits automatic suppression in this staged build.
    for(std::uint64_t tick=0;tick<10000;tick+=16)
        CHECK(pt.trigger.Observe(pt.Classify(psSample,tick),tick,MenuState::Unknown)!=DormancyTransition::Sleep);
    CHECK(!pt.trigger.IsDormant());
    Gate enabledBatch{true};out.clear();
    std::array<Record,4> records{R(LeftX,Axis,1.f/255),R(LeftY,Axis,-1.f/255),
        R(RightX,Axis,1.f/255),R(RightY,Axis,-1.f/255)};
    for(unsigned i=0;i<10000;++i) enabledBatch.ProcessBatch(records.data(),records.size(),
        [&]{return now;},[&](const Record& r){out.push_back(r);},[&](const Record& r){out.push_back(r);},
        [&](bool enabled){states.push_back(enabled);});
    CHECK(out.size()==40000); // no legacy incomplete-event gate remains
    // Drift hysteresis changes classification only, never delivered values.
    CHECK(ClassifyStick(Backend::PlayStation,130,128)==InputActivity::Neutral);
    CHECK(ClassifyStick(Backend::PlayStation,132,128)==InputActivity::Active);
    CHECK(ClassifyStick(Backend::PlayStation,132,128,true)==InputActivity::Neutral);
    CHECK(ClassifyStick(Backend::PlayStation,135,128,true)==InputActivity::Active);
    Gate automatic{true};out.clear();bool dormant=false;
    auto batch=[&](const Record* data,std::size_t count){automatic.ProcessDormantBatch(data,count,
        [&]{return now;},[&](const Record& r){out.push_back(r);},[&](const Record& r){out.push_back(r);},
        [&](bool enabled){states.push_back(enabled);dormant=false;},[&](const Record& r){return dormant && r.device==1;});};
    const auto drift=R(LeftX,Axis,0.01f);
    batch(&drift,1);CHECK(out.size()==1 && out.back().value==0.01f);
    dormant=true;batch(&drift,1);CHECK(out.size()==2 && out.back().value==0.f);
    batch(&drift,1);CHECK(out.size()==2); // zero delivered once
    auto otherDrift=R(LeftX,Axis,0.01f,2);batch(&otherDrift,1);CHECK(out.size()==3 && out.back().value==0.01f);
    dormant=false;const std::array<Record,2> wake{drift,R(RightX,Axis,0.2f)};
    batch(wake.data(),wake.size());CHECK(out.size()==5 && out[3].value==0.01f && out[4].value==0.2f);
    std::cout<<"PASS manual controller gate; complete backend packet decoding; release edges; gap and invalidation; unknown-menu fail-awake; full enabled record forwarding\\n";
}
