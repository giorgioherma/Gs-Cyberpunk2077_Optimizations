#pragma once
#include "ControllerSamples.hpp"
#include <array>
#include <cstddef>
#include <cmath>
#include <cstdint>
#include <type_traits>

namespace gcet::controller {
// CP2.31 controller worker's 0x40-byte input record. The original constructor
// and copy routine establish these offsets; all other payload bytes stay opaque.
struct Record {
    std::uint32_t key, action;
    float value;
    std::array<std::byte, 12> payload;
    std::uint32_t kind, padding;
    // Constructor argument 7 is the shared observer context; argument 8
    // distinguishes the backend device index/handle. Keep both in identity.
    std::uint64_t device, slot;
    std::array<std::byte, 16> tail;
};
static_assert(sizeof(Record)==0x40 && offsetof(Record,kind)==0x18 &&
              offsetof(Record,device)==0x20 && offsetof(Record,slot)==0x28 &&
              std::is_trivially_copyable_v<Record>);
inline constexpr std::uint32_t KeyEvent=1, Press=1, Release=2, Axis=3;
inline constexpr std::uint32_t LeftX=152, LeftY=153, RightX=154, RightY=155;
inline bool IsStickAxis(const Record& r) noexcept {
    return r.kind==KeyEvent && r.action==Axis && r.key>=LeftX && r.key<=RightY;
}
inline bool IsNeutralStickRecord(const Record& r) noexcept {
    return IsStickAxis(r) && std::isfinite(r.value) && std::abs(r.value)<=StickWakeRadius;
}
inline bool ContradictsNeutral(const Record& r) noexcept {
    // All non-axis records, unknown actions and genuine non-stick input
    // are stock events, not candidates for suppression.
    return r.kind!=KeyEvent || r.action!=Axis || !std::isfinite(r.value) ||
           (IsStickAxis(r)?!IsNeutralStickRecord(r):r.value!=0.f);
}

enum class GateEvent : std::uint8_t { Sleep, Wake, Suppressing };
struct GateNotice {
    GateEvent event;
    Backend backend;
    std::uint32_t slot;
    std::uint64_t discarded;
    const char* reason;
};

// Owned by the existing controller worker. The only delivered-state ledger
// is four stick records per native slot, needed for one-time zero delivery.
// No gesture handling, button buffering, timer service or menu dependency.
class Gate {
    struct Slot {
        Backend backend{};
        std::uint32_t index{};
        SampleTracker tracker{};
        bool fresh{}, bound{}, inBatch{}, announced{};
        std::uint64_t device{}, discarded{};
        unsigned known{};
        std::array<Record,4> last{};
    };
    std::array<Slot,16> slots_{};
    std::size_t used_{};

    template<class Notice>
    static void Transition(Slot& s,DormancyTransition t,const char* why,Notice& notice) {
        if(t==DormancyTransition::None) return;
        notice(GateNotice{t==DormancyTransition::Sleep?GateEvent::Sleep:GateEvent::Wake,
                          s.backend,s.index,s.discarded,why});
        s.discarded=0;s.announced=false;
    }
    template<class Notice>
    static void Wake(Slot& s,const char* why,Notice& notice) {
        Transition(s,s.tracker.trigger.Invalidate(),why,notice);
    }
    Slot* Find(std::uint64_t index) noexcept {
        Slot* found=nullptr;
        for(std::size_t i=0;i<used_;++i) if(slots_[i].index==index) {
            // Equal raw index from two backends is ambiguous, even if one
            // has gone stale. Fail open rather than guess ownership.
            if(found) return nullptr;
            found=&slots_[i];
        }
        return found;
    }
    static bool Fresh(const Slot& s,std::uint64_t now) noexcept {
        return s.fresh && s.tracker.priorValid && now>=s.tracker.priorTime &&
               now-s.tracker.priorTime<=MaxSampleGap;
    }
    template<class Notice>
    void ForgetIndex(std::uint64_t index,Notice& notice) {
        for(std::size_t i=0;i<used_;++i) if(slots_[i].index==index) {
            auto& s=slots_[i];Wake(s,"unmatched-or-stale-record",notice);
            s.known=0;s.bound=false;s.inBatch=false;
        }
    }
    static void Remember(Slot& s,const Record& r) noexcept {
        const auto axis=r.key-LeftX;
        s.last[axis]=r;s.known|=1u<<axis;
    }
public:
    template<class Notice>
    void Observe(const Sample& sample,std::uint64_t now,Notice&& notice) {
        Slot* found=nullptr;
        for(std::size_t i=0;i<used_;++i)
            if(slots_[i].backend==sample.backend && slots_[i].index==sample.slot) {
                found=&slots_[i];break;
            }
        if(!found) {
            if(used_==slots_.size()) return; // new/untracked device stays stock
            found=&slots_[used_++];found->backend=sample.backend;found->index=sample.slot;
        }
        auto& s=*found;
        const auto activity=s.tracker.Classify(sample,now);
        s.fresh=sample.valid;
        const auto t=s.tracker.trigger.Observe(activity,now);
        // Keep the last actually delivered stick values across a brief
        // sampling gap; invalidate the admission, not delivered game state.
        Transition(s,t,activity.AllNeutral()?"idle":"input-or-discontinuity",notice);
    }

    template<class Forward,class Copy,class Notice>
    void ProcessBatch(const Record* data,std::size_t count,std::uint64_t now,
                      Forward&& forward,Copy&& copy,Notice&& notice) {
        // Resolve every record before suppressing ANY part of its device's
        // wake batch. A contradictory button/axis or context change opens
        // the gate for the entire batch, including preceding neutral axes.
        for(std::size_t i=0;i<count;++i) {
            const auto& r=data[i];auto* s=Find(r.slot);
            if(!s || !Fresh(*s,now)) {ForgetIndex(r.slot,notice);continue;}
            if(s->bound && s->device!=r.device) {
                Wake(*s,"record-context-changed",notice);
                s->known=0;s->bound=false;
            }
            if(!s->bound) {s->bound=true;s->device=r.device;}
            s->inBatch=true;
            if(ContradictsNeutral(r)) Wake(*s,"emitted-input",notice);
        }

        // Send a zero for each previously delivered nonzero stick, once,
        // before omitting any new neutral event for that device.
        for(std::size_t i=0;i<used_;++i) {
            auto& s=slots_[i];
            if(!s.inBatch || !s.tracker.trigger.IsDormant() || !Fresh(s,now)) continue;
            for(unsigned axis=0;axis<4;++axis) if((s.known&(1u<<axis)) && s.last[axis].value!=0.f) {
                auto zero=s.last[axis];zero.value=0.f;
                copy(zero);s.last[axis]=zero;
            }
        }

        for(std::size_t i=0;i<count;++i) {
            const auto& r=data[i];auto* s=Find(r.slot);
            if(!s || !Fresh(*s,now) || !s->bound || s->device!=r.device) {forward(r);continue;}
            if(!IsStickAxis(r)) {forward(r);continue;}
            const auto axis=r.key-LeftX;
            if(s->tracker.trigger.IsDormant() && IsNeutralStickRecord(r)) {
                if(!(s->known&(1u<<axis))) {
                    // Unknown delivered state: establish zero, never assume
                    // that a prior stock event was already neutral.
                    auto zero=r;zero.value=0.f;copy(zero);Remember(*s,zero);
                } else {
                    ++s->discarded;
                    if(!s->announced) {
                        s->announced=true;
                        notice(GateNotice{GateEvent::Suppressing,s->backend,s->index,s->discarded,"neutral-record"});
                    }
                }
            } else {
                forward(r);Remember(*s,r);
            }
        }
        // A sample must be newer than the previous nonempty worker batch.
        for(std::size_t i=0;i<used_;++i) {slots_[i].fresh=false;slots_[i].inBatch=false;}
    }
};
}
