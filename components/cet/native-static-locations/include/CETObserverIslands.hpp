#pragma once
#include "CETGuardTransaction.hpp"
#include <cstring>
namespace gcet::cet_dispatch {
inline void WriteRelative(uint8_t* at,uintptr_t target,size_t trailing=0){
    const auto from=reinterpret_cast<uintptr_t>(at)+4+trailing;
    const auto distance=target>=from?target-from:from-target;
    GuardRequire(distance<=uint64_t(target>=from?INT32_MAX:2147483648ull),"observer rel32");
    const int32_t value=static_cast<int32_t>(target>=from?int64_t(distance):-int64_t(distance));
    std::memcpy(at,&value,4);
}
inline void AbsoluteTail(uint8_t* at,uintptr_t target){
    const uint8_t code[]={0xff,0x25,0,0,0,0};
    std::memcpy(at,code,sizeof(code));std::memcpy(at+6,&target,8);
}
// No frame, no register arguments or stack arguments changed. Stock path
// uses one byte comparison and two direct edges; the native scope exists
// only while a source-owned callback is being bound.
inline void EmitDiscoveryTail(uint8_t* t,uintptr_t armed,uintptr_t names,
                              uintptr_t scope,uintptr_t original){
    // 64-bit pending-name filter; collision only enters the cold exact
    // target check. RAX is not a Win64 argument register. No new frame.
    const uint8_t code[]={
        0x80,0x3d,0,0,0,0,0,
        0x0f,0x84,0,0,0,0,
        0x48,0x8b,0x01,
        0x48,0x85,0xc0,
        0x0f,0x84,0,0,0,0,
        0x48,0x8b,0x40,0x08,
        0x83,0xe0,0x3f,                 // and eax,63
        0x48,0x0f,0xa3,0x05,0,0,0,0,   // bt pending mask,rax
        0x0f,0x83,0,0,0,0               // jnc stock
    };
    static_assert(sizeof(code)==46);
    std::memcpy(t,code,sizeof(code));
    const auto stock=reinterpret_cast<uintptr_t>(t+60);
    WriteRelative(t+2,armed,1);WriteRelative(t+9,stock);
    WriteRelative(t+21,stock);WriteRelative(t+36,names);WriteRelative(t+42,stock);
    AbsoluteTail(t+46,scope);t[60]=0xe9;WriteRelative(t+61,original);
}
// Legacy size remains unchanged; CP2.5 exact replay spans are seven bytes.
inline constexpr size_t LockedClearIslandSizeFor(size_t stockSize) noexcept {
    return 30+stockSize;
}
inline constexpr size_t LockedClearIslandSize=LockedClearIslandSizeFor(5);
// Only at the proven post-acquisition Clear instruction, under CET's
// existing exclusive lock. Preserve FLAGS, registers, original instruction.
inline void EmitLockedClearSpan(uint8_t* c,uintptr_t depth,uintptr_t armed,
                            std::span<const uint8_t> stock,uintptr_t resume){
    GuardRequire(stock.size()>=5&&stock.size()<=11,"Clear replay must fit existing patch transaction");
    const uint8_t mark[]={0x48,0xc7,0x05,0,0,0,0,0xff,0xff,0xff,0xff};
    std::memcpy(c,mark,sizeof(mark));WriteRelative(c+3,depth,4);
    const uint8_t disarm[]={0xc6,0x05,0,0,0,0,0};
    std::memcpy(c+11,disarm,sizeof(disarm));WriteRelative(c+13,armed,1);
    std::memcpy(c+18,stock.data(),stock.size());
    const size_t tail=18+stock.size();
    c[tail]=0x0f;c[tail+1]=0x84;WriteRelative(c+tail+2,resume);
    c[tail+6]=0x0f;c[tail+7]=0x85;WriteRelative(c+tail+8,resume);
}
template<size_t N>
inline void EmitLockedClear(uint8_t* c,uintptr_t depth,uintptr_t armed,
                            const std::array<uint8_t,N>& stock,uintptr_t resume){
    static_assert(N>=5&&N<=11,"Clear replay must fit existing patch transaction");
    EmitLockedClearSpan(c,depth,armed,stock,resume);
}
}
