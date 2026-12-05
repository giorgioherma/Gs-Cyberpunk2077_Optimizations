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
inline bool IsStickAxis(const Record& r) {
    return r.kind==KeyEvent && r.action==Axis && r.key>=LeftX && r.key<=RightY;
}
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

    // The sample adapter owns dormancy. This stage preserves the original
    // manual gate and forwards all enabled native records until menu
    // continuity is verified. Never infer a sample from the event array.
    template<class Clock,class Forward,class Copy,class Transition>
    void ProcessBatch(const Record* data,std::size_t count,Clock&& clock,Forward&& forward,Copy&& copy,
                      Transition&& transition) {
        for(std::size_t i=0;i<count;++i)
            Process(data[i],clock,forward,copy,transition);
    }

    // Suppress only neutral stick records for an admitted, complete sample.
    // The owner resolves the whole batch before calling this method, so the
    // first wake record and earlier records in that batch remain untouched.
    template<class Clock,class Forward,class Copy,class Transition,class Dormant>
    void ProcessDormantBatch(const Record* data,std::size_t count,Clock&& clock,Forward&& forward,Copy&& copy,
                             Transition&& transition,Dormant&& dormant) {
        if(enabled_ && trackingComplete_) {
            for(std::size_t i=0;i<activeCount_;) {
                if(IsStickAxis(active_[i]) && dormant(active_[i])) {
                    auto zero=active_[i];zero.value=0.0f;copy(zero);Remove(i);
                } else ++i;
            }
        }
        for(std::size_t i=0;i<count;++i) {
            const auto& r=data[i];
            if(enabled_ && trackingComplete_ && IsStickAxis(r) && dormant(r)) continue;
            Process(r,clock,forward,copy,transition);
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
