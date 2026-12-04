#include "ControllerGate.hpp"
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
    // Real worker-batch contract: all four native axes share one timer.
    Gate sticks{true};
    out.clear();states.clear();now=0;
    std::vector<bool> stickStates;
    std::uint64_t discarded=0;
    auto batch=[&](std::initializer_list<Record> records) {
        sticks.ProcessBatch(records.begin(),records.size(),[&]{return now;},
            [&](const Record& r){out.push_back(r);},[&](const Record& r){out.push_back(r);},
            [&](bool enabled){states.push_back(enabled);},
            [&](bool awake,std::uint64_t,const std::array<float,4>&,std::uint64_t count){
                stickStates.push_back(awake);discarded=count;
            });
    };
    auto center=[&] {
        batch({R(LeftX,Axis,1.f/255),R(LeftY,Axis,-1.f/255),
               R(RightX,Axis,1.f/255),R(RightY,Axis,-1.f/255)});
    };
    center();now=4999;center();
    CHECK(out.size()==8 && stickStates.empty());
    now=5000;center();
    CHECK(stickStates.size()==1 && !stickStates[0] && out.size()==12);
    for(std::size_t i=8;i<12;++i) CHECK(out[i].value==0.0f);
    out.clear();
    for(int i=0;i<10000;++i) {++now;center();}
    CHECK(out.empty() && stickStates.size()==1);
    // Buttons, trigger axes and unknown keys do not wake or get filtered.
    batch({R(136,Press,1),R(150,Axis,0.7f),R(136,Release)});
    CHECK(out.size()==3 && stickStates.size()==1);
    out.clear();
    // Wake on the last axis: every record in the same batch survives,
    // including the earlier left stick and a diagonal radial crossing.
    batch({R(LeftX,Axis,0.003f),R(LeftY,Axis,0.004f),
           R(RightX,Axis,0.04f),R(RightY,Axis,0.04f)});
    CHECK(out.size()==4 && stickStates.size()==2 && stickStates[1] && discarded==40004);
    now+=10000;batch({R(RightX,Axis,0.6f),R(RightY,Axis,0.2f)});
    CHECK(stickStates.size()==2 && out.size()==6); // held movement never sleeps
    center();now+=4999;center();CHECK(stickStates.size()==2);
    ++now;center();CHECK(stickStates.size()==3 && !stickStates[2]);
    // Distinct device slot with only partial observed axes remains stock.
    auto other=R(LeftX,Axis,0.001f);other.slot=2;
    out.clear();batch({other});now+=10000;batch({other});
    CHECK(out.size()==2 && stickStates.size()==3);
    // Global START gate retains priority and forgets dormant-state history.
    batch({R(Start,Press,1)});now+=2500;batch({R(Start,Release)});
    CHECK(!sticks.Enabled());out.clear();center();CHECK(out.empty());
    batch({R(Start,Press,1)});now+=2500;batch({R(Start,Release)});
    CHECK(sticks.Enabled());out.clear();center();CHECK(out.size()==4);
    // Unknown/non-finite analog input is not suppressed.
    now+=5000;center();CHECK(stickStates.size()==4 && !stickStates.back());
    out.clear();batch({R(LeftX,Axis,2.0f),R(RightY,Axis,0.001f)});
    CHECK(out.size()==2);
    std::cout<<"PASS 30k OFF records; startup states; START toggle; shared four-axis 5s dormancy; neutral cleanup; 40k suppressed centered axes; radial wake batch; sustained input; triggers/buttons; slot isolation and unknown-value fallback\n";
}
