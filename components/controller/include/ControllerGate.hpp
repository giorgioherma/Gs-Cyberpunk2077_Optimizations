#pragma once
#include <array>
#include <cstddef>
#include <cmath>
#include <cstdint>
#include <type_traits>

namespace gcet::controller {
// CP2.5 controller worker's 0x48-byte input record. The original constructor
// and copy routine establish these offsets; all other payload bytes stay opaque.
struct Record {
    std::uint32_t key, action;
    float value;
    std::array<std::byte, 20> payload;
    std::uint32_t kind, padding;
    // Constructor argument 7 is the shared observer context; argument 8
    // distinguishes the backend device index/handle. Keep both in identity.
    std::uint64_t device, slot;
    std::array<std::byte, 16> tail;
};
static_assert(sizeof(Record)==0x48 && offsetof(Record,kind)==0x20 &&
              offsetof(Record,device)==0x28 && offsetof(Record,slot)==0x30 &&
              std::is_trivially_copyable_v<Record>);
inline constexpr std::uint32_t Start=140, PlayStationOptions=255;
inline constexpr std::uint32_t KeyEvent=1, Press=1, Release=2, Axis=3;
inline constexpr std::uint64_t HoldMilliseconds=2500;
inline constexpr std::uint32_t LeftX=152, LeftY=153, RightX=154, RightY=155;
inline constexpr std::uint64_t StickIdleMilliseconds=5000;
inline constexpr float StickSleepRadius=0.02f, StickWakeRadius=0.05f;

inline bool IsStickAxis(const Record& r) {
    return r.kind==KeyEvent && r.action==Axis && r.key>=LeftX && r.key<=RightY;
}

// One state per controller, shared by both sticks. No per-axis timers.
// Require observed values for all four axes before suppressing anything.
// The producer may omit neutral records, so an unobserved axis is unknown.
class StickDormancy {
    struct State {
        std::uint64_t device{}, slot{}, idleSince{}, dropped{};
        std::array<float,4> values{};
        unsigned seen{};
        bool used{}, touched{}, idle{}, sleeping{}, refused{};
    };
    std::array<State,16> states_{};
    State* Find(const Record& r, bool create=false) {
        State* vacant=nullptr;
        for(auto& s:states_) {
            if(s.used && s.device==r.device && s.slot==r.slot) return &s;
            if(!s.used && !vacant) vacant=&s;
        }
        if(!create || !vacant) return nullptr; // capacity overflow: stock path
        vacant->used=true;vacant->device=r.device;vacant->slot=r.slot;
        return vacant;
    }
    static bool Outside(const State& s,float radius) {
        const auto& a=s.values;
        const float rr=radius*radius;
        return a[0]*a[0]+a[1]*a[1]>rr || a[2]*a[2]+a[3]*a[3]>rr;
    }
public:
    void Reset() { states_={}; }
    // Decide for the entire worker batch before delivery, so an earlier axis
    // in the wake batch is not lost when a later axis crosses threshold.
    template<class Clock,class Transition>
    bool Prepare(const Record* data,std::size_t count,Clock&& clock,Transition&& transition) {
        bool clockRead=false, enteredSleep=false;
        std::uint64_t now{};
        for(auto& s:states_) s.touched=false;
        for(std::size_t i=0;i<count;++i) {
            const auto& r=data[i];
            if(!IsStickAxis(r)) continue;
            auto* s=Find(r,true);
            if(!s || s->refused) continue;
            if(!std::isfinite(r.value) || r.value < -1.001f || r.value > 1.001f) {
                s->refused=true;s->sleeping=false;s->idle=false;
                continue;
            }
            if(!clockRead) {now=clock();clockRead=true;}
            s->touched=true;
            const auto axis=r.key-LeftX;
            s->values[axis]=r.value;s->seen|=1u<<axis;
            if(Outside(*s,StickSleepRadius)) s->idle=false;
            if(s->sleeping && Outside(*s,StickWakeRadius)) {
                s->sleeping=false;s->idle=false;
                transition(true,s->slot,s->values,s->dropped);
                s->dropped=0;
            }
        }
        if(!clockRead) return false;
        for(auto& s:states_) {
            if(!s.used || !s.touched || s.refused || s.sleeping ||
               s.seen!=0xf || Outside(s,StickSleepRadius)) continue;
            if(!s.idle) {s.idle=true;s.idleSince=now;}
            else if(now-s.idleSince>=StickIdleMilliseconds) {
                s.sleeping=true;s.dropped=0;enteredSleep=true;
                transition(false,s.slot,s.values,0);
            }
        }
        return enteredSleep;
    }
    bool Suppresses(const Record& r) {
        if(!IsStickAxis(r)) return false;
        auto* s=Find(r);
        return s && s->sleeping && !s->refused;
    }
    bool Drop(const Record& r) {
        if(!IsStickAxis(r)) return false;
        auto* s=Find(r);
        if(!s || !s->sleeping || s->refused) return false;
        ++s->dropped;
        return true;
    }
};

// One worker owns a gate. No heap, no global observer, no extra polling.
// Start gestures resolve on release, so a long press cannot open the menu.
// Initial state is chosen once at game startup. The legacy always-enabled
// override bypasses the hook entirely.
class Gate {
    struct Gesture {
        std::uint64_t device{}, slot{}, began{};
        std::uint32_t key{};
        bool down{}, beganEnabled{};
        Record press{};
    };
    std::array<Gesture,16> gestures_{};
    std::array<Record,128> active_{};
    StickDormancy sticks_{};
    std::size_t activeCount_{};
    bool enabled_{}, trackingComplete_{true};
    static bool IsStart(const Record& r) {
        return r.kind==KeyEvent && (r.key==Start || r.key==PlayStationOptions);
    }
    std::size_t Find(const Record& r) const {
        for(std::size_t i=0;i<activeCount_;++i)
            if(active_[i].device==r.device && active_[i].slot==r.slot && active_[i].key==r.key) return i;
        return activeCount_;
    }
    void Remove(std::size_t i) {
        active_[i]=active_[--activeCount_];
        active_[activeCount_]={};
    }
    Gesture* GestureFor(const Record& r, bool create) {
        Gesture* vacant=nullptr;
        for(auto& g:gestures_) {
            if(g.down && g.device==r.device && g.slot==r.slot && g.key==r.key) return &g;
            if(!g.down && !vacant) vacant=&g;
        }
        return create?vacant:nullptr;
    }
public:
    explicit Gate(bool initiallyEnabled=false) : enabled_(initiallyEnabled) {}
    bool Enabled() const { return enabled_; }
    bool TrackingComplete() const { return trackingComplete_; }

    // Preserve START ordering by splitting only at its edges. No new
    // polling, no heap allocations, no per-event Lua calls. Evaluate stick
    // dormancy only while the normal controller gate is enabled.
    template<class Clock,class Forward,class Copy,class Transition,class StickTransition>
    void ProcessBatch(const Record* data,std::size_t count,Clock&& clock,Forward&& forward,Copy&& copy,
                      Transition&& transition,StickTransition&& stickTransition) {
        std::size_t begin=0;
        while(begin<count) {
            if(IsStart(data[begin]) &&
               (data[begin].action==Press || data[begin].action==Release)) {
                Process(data[begin++],clock,forward,copy,transition);
                continue;
            }
            std::size_t end=begin+1;
            while(end<count && !(IsStart(data[end]) &&
                  (data[end].action==Press || data[end].action==Release))) ++end;
            if(!enabled_) {begin=end;continue;}
            if(trackingComplete_) {
                if(sticks_.Prepare(data+begin,end-begin,clock,stickTransition)) {
                    // Neutralize only previously delivered nonzero stick
                    // records, then remove them from the held-state ledger.
                    for(std::size_t i=0;i<activeCount_;) {
                        if(sticks_.Suppresses(active_[i])) {
                            auto neutral=active_[i];neutral.value=0.0f;
                            copy(neutral);Remove(i);
                        } else ++i;
                    }
                }
            } else sticks_.Reset();
            for(std::size_t i=begin;i<end;++i) {
                if(trackingComplete_ && sticks_.Drop(data[i])) continue;
                Process(data[i],clock,forward,copy,transition);
            }
            begin=end;
        }
    }

    // forward passes a borrowed record; copy emits a standalone record now.
    // transition is cold-path notification only. Clock is queried for START
    // edges, never for ordinary controller records.
    template<class Clock,class Forward,class Copy,class Transition>
    void Process(const Record& r,Clock&& clock,Forward&& forward,Copy&& copy,Transition&& transition) {
        if(IsStart(r) && (r.action==Press || r.action==Release)) {
            if(r.action==Press) {
                auto* g=GestureFor(r,true);
                if(!g) return;
                if(!g->down) {
                    g->device=r.device;g->slot=r.slot;g->key=r.key;g->began=clock();
                    g->down=true;g->beganEnabled=enabled_;
                    if(enabled_) g->press=r;
                }
                return;
            }
            auto* g=GestureFor(r,false);
            if(!g) return;
            const auto elapsed=clock()-g->began;
            const bool longHold=elapsed>=HoldMilliseconds;
            if(longHold) {
                // Refuse disabling rather than strand controls if the
                // bounded cleanup ledger could not represent enabled input.
                if(enabled_ && !trackingComplete_) {
                    if(g->beganEnabled) {copy(g->press);forward(r);}
                    *g={};
                    return;
                }
                if(enabled_) {
                    for(std::size_t i=0;i<activeCount_;++i) {
                        auto neutral=active_[i];
                        if(neutral.action==Press) neutral.action=Release;
                        neutral.value=0.0f;
                        copy(neutral);
                        active_[i]={};
                    }
                    activeCount_=0;
                }
                enabled_=!enabled_;
                sticks_.Reset();
                for(auto& other:gestures_) other={};
                transition(enabled_);
            } else {
                if(enabled_ && g->beganEnabled) {copy(g->press);forward(r);}
                *g={};
            }
            return;
        }
        if(!enabled_) return;
        if(r.kind==KeyEvent && (r.action==Press || r.action==Release || r.action==Axis)) {
            const auto i=Find(r);
            const bool nonzero=r.action==Press || (r.action==Axis && r.value!=0.0f);
            if(nonzero) {
                if(i<activeCount_) active_[i]=r;
                else if(activeCount_<active_.size()) active_[activeCount_++]=r;
                else trackingComplete_=false;
            } else {
                // Do not deliver a release for a button pressed while OFF.
                // Axis zero is harmless and remains stock while enabled.
                if(i<activeCount_) Remove(i);
                else if(r.action==Release && trackingComplete_) return;
            }
        }
        forward(r);
    }
};
}
