#pragma once
#include "DormancyTrigger.hpp"
#include <array>
#include <cstddef>
#include <cstdint>

namespace gcet::controller {
enum class Backend : std::uint8_t { XInput, PlayStation };
struct Sample {
    Backend backend{};
    std::uint32_t slot{}, buttons{};
    std::array<int,4> axes{};
    unsigned lt{}, rt{};
    bool valid{};
};
inline unsigned U16(const unsigned char* p) noexcept {
    return unsigned(p[0]) | (unsigned(p[1]) << 8);
}
inline std::uint32_t U32(const unsigned char* p) noexcept {
    return std::uint32_t(U16(p)) | (std::uint32_t(U16(p+2)) << 16);
}
inline int S16(const unsigned char* p) noexcept {
    const auto v=U16(p);
    return v>=32768 ? int(v)-65536 : int(v);
}
// The actual XInput producer uses the complete 16-byte XINPUT_STATE;
// only a successful acquisition admits a sample.
inline Sample DecodeXInput(std::uint32_t slot,const unsigned char* p,std::uint32_t result) noexcept {
    Sample s{};s.backend=Backend::XInput;s.slot=slot;
    if(!p || result!=0) return s;
    s.buttons=U16(p+4);s.lt=p[6];s.rt=p[7];
    for(unsigned i=0;i<4;++i) s.axes[i]=S16(p+8+i*2);
    s.valid=true;return s;
}
// Exact CP2.5 PS producer: 0x78-byte packet, connected byte +0x4c,
// high bit takes the stock special path; buttons mask matches producer.
inline Sample DecodePlayStation(std::uint32_t slot,const unsigned char* p,std::int32_t result) noexcept {
    Sample s{};s.backend=Backend::PlayStation;s.slot=slot;
    if(!p || result!=0 || p[0x4c]==0 || (U32(p)&0x80000000u)) return s;
    s.buttons=U32(p)&0x7ffffcffu;s.lt=p[8];s.rt=p[9];
    for(unsigned i=0;i<4;++i) s.axes[i]=p[4+i];
    s.valid=true;return s;
}
inline constexpr float StickSleepRadius=0.02f, StickWakeRadius=0.05f;
inline float NormalizeStick(Backend b,int v) noexcept {
    return b==Backend::PlayStation? (2.f*float(v)-255.f)/255.f : float(v)/(v<0?32768.f:32767.f);
}
inline InputActivity ClassifyStick(Backend b,int x,int y,bool dormant=false) noexcept {
    const auto nx=NormalizeStick(b,x),ny=NormalizeStick(b,y);
    const auto radius=dormant?StickWakeRadius:StickSleepRadius;
    return nx*nx+ny*ny<=radius*radius?InputActivity::Neutral:InputActivity::Active;
}
struct SampleTracker {
    DormancyTrigger trigger{};
    bool priorValid{};
    std::uint32_t priorButtons{};
    std::uint64_t priorTime{};
    ControllerActivity Classify(const Sample& s,std::uint64_t now) noexcept {
        ControllerActivity a{};
        const bool continuous=priorValid && now>=priorTime && now-priorTime<=250;
        const bool edge=continuous && priorButtons!=s.buttons;
        if(!s.valid) {priorValid=false;(void)trigger.Invalidate();return a;}
        if(!continuous) (void)trigger.Invalidate();
        priorValid=true;priorButtons=s.buttons;priorTime=now;
        a.leftStick=ClassifyStick(s.backend,s.axes[0],s.axes[1],trigger.IsDormant());
        a.rightStick=ClassifyStick(s.backend,s.axes[2],s.axes[3],trigger.IsDormant());
        a.buttons=s.buttons||edge?InputActivity::Active:
            continuous?InputActivity::Neutral:InputActivity::Unknown;
        // Exact stock producer trigger cutoffs: XInput 30, PS 0.
        const unsigned cutoff=s.backend==Backend::XInput?30u:0u;
        a.triggers=s.lt>cutoff||s.rt>cutoff?InputActivity::Active:InputActivity::Neutral;
        return a;
    }
};
}
