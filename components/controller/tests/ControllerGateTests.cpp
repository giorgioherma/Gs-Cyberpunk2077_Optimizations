#include "ControllerGate.hpp"
#include <cstdlib>
#include <iostream>
#include <vector>
using namespace gcet::controller;
#define CHECK(x) do { if(!(x)) { std::cerr<<"FAIL line "<<__LINE__<<": " #x "\n";std::exit(1); } } while(false)
Record R(unsigned key,unsigned action,float value=0,std::uint64_t device=1) {
    Record r{};r.kind=KeyEvent;r.key=key;r.action=action;r.value=value;r.device=device;return r;
}
int main() {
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
    std::cout<<"PASS 30k disabled records; both startup states; START/OPTIONS 2500ms; short tap; release/axis cleanup; no replay; device isolation; overflow refusal\n";
}
