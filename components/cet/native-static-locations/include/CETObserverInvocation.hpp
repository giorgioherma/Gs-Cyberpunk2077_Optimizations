#pragma once
// Cold binding only. Recover the actual innermost CET invocation using
// Windows unwind metadata; never guess an observer from chain count or a
// pending Lua target. Unrecognized/JIT frames fail open to stock.
#include "CETDispatchIdentity.hpp"
#ifdef _WIN32
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>

namespace gcet::cet_dispatch {
enum class BeforeFrameStatus : uint8_t {
    Unavailable, UnsupportedFrame, WrongInvocation, WrongChain, Found
};
struct BeforeFrameResult {
    BeforeFrameStatus status=BeforeFrameStatus::Unavailable;
    uintptr_t iterator=0;
};
inline bool ObserverStackWord(uintptr_t address,uintptr_t low,uintptr_t high)noexcept{
    return high>=sizeof(uintptr_t)&&address>=low&&address<=high-sizeof(uintptr_t)&&!(address&7);
}
inline __declspec(noinline) BeforeFrameResult CaptureBeforeInvocation(
    uintptr_t image,const BeforeInvocationFrame& target,uintptr_t chain)noexcept{
    if(!image||!chain||target.start>=target.end||image>UINTPTR_MAX-target.end)
        return {};
    CONTEXT context{};
    RtlCaptureContext(&context);
    const auto* tib=reinterpret_cast<const NT_TIB*>(NtCurrentTeb());
    const auto low=reinterpret_cast<uintptr_t>(tib->StackLimit);
    const auto high=reinterpret_cast<uintptr_t>(tib->StackBase);
    // The captured stack never leaves this thread. No handlers are run.
    // Keep the SEH body POD-only, including during MSVC /EHsc compilation.
    __try{
        for(unsigned depth=0;depth<96;++depth){
            const auto pc=static_cast<uintptr_t>(context.Rip);
            const auto sp=static_cast<uintptr_t>(context.Rsp);
            if(!pc||!ObserverStackWord(sp,low,high))return {};
            DWORD64 owner=0;
            auto* entry=RtlLookupFunctionEntry(pc,&owner,nullptr);
            if(pc>=image+target.start&&pc<image+target.end){
                // Never look past an unrecognized innermost ExecuteChain
                // invocation to claim an outer or unrelated observer.
                if(!entry||owner!=image||entry->BeginAddress!=target.start||
                   entry->EndAddress!=target.end||entry->UnwindData!=target.unwind)
                    return {BeforeFrameStatus::UnsupportedFrame,0};
                const auto rva=pc-image;
                if(rva!=target.returns[0]&&rva!=target.returns[1])
                    return {BeforeFrameStatus::WrongInvocation,0};
                uintptr_t slot=0,iterator=0;
                switch(target.shape){
                case InvocationFrameShape::LegacyRspRsi:
                case InvocationFrameShape::RspR14:
                case InvocationFrameShape::RspR12:
                    if(sp>UINTPTR_MAX-target.chainStackOffset)return {};
                    slot=sp+target.chainStackOffset;
                    iterator=static_cast<uintptr_t>(target.shape==InvocationFrameShape::RspR12?context.R12:
                        target.shape==InvocationFrameShape::RspR14?context.R14:context.Rsi);
                    break;
                case InvocationFrameShape::RbpMinusR14:{
                    const auto bp=static_cast<uintptr_t>(context.Rbp);
                    if(!ObserverStackWord(bp,low,high)||bp<target.chainStackOffset)
                        return {BeforeFrameStatus::UnsupportedFrame,0};
                    slot=bp-target.chainStackOffset;
                    if(slot<sp)return {BeforeFrameStatus::UnsupportedFrame,0};
                    iterator=static_cast<uintptr_t>(context.R14);
                    break;
                }
                default:return {BeforeFrameStatus::UnsupportedFrame,0};
                }
                if(!ObserverStackWord(slot,low,high))return {};
                if(*reinterpret_cast<const uintptr_t*>(slot)!=chain)
                    return {BeforeFrameStatus::WrongChain,0};
                return {BeforeFrameStatus::Found,iterator};
            }
            if(entry){
                PVOID data=nullptr;DWORD64 establisher=0;
                RtlVirtualUnwind(UNW_FLAG_NHANDLER,owner,pc,entry,&context,&data,&establisher,nullptr);
            }else{
                // Win64 image leaf convention is admissible only within a
                // loaded PE. Do not pretend an unregistered JIT frame is a leaf.
                PVOID module=nullptr;
                if(!RtlPcToFileHeader(reinterpret_cast<void*>(pc),&module)||!module)
                    return {BeforeFrameStatus::UnsupportedFrame,0};
                context.Rip=*reinterpret_cast<const uintptr_t*>(sp);
                context.Rsp=sp+sizeof(uintptr_t);
            }
            if(context.Rsp<=sp||context.Rsp>high)return {BeforeFrameStatus::UnsupportedFrame,0};
        }
    }__except(EXCEPTION_EXECUTE_HANDLER){return {BeforeFrameStatus::UnsupportedFrame,0};}
    return {};
}
}
#endif
