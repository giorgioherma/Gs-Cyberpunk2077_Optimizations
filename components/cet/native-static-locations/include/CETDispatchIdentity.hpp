#pragma once
// Read-only identity gate for official CET 1.37.1. Verified image/PDB in
// run 45589763013. A successful probe is NOT permission to install a hook.
#include <cstdint>
#include <array>
#include <filesystem>

namespace gcet::cet_dispatch {
enum class Identity : int32_t {
    Unavailable = 0,
    ExactImage = 1,
    UnsupportedFile = -1,
    LoadedCodeMismatch = -2,
    ReadFailure = -3
};

// Exact official CET 1.37.1 owner data, independently derived from the
// matched PDB. A coherent snapshot is NOT an owner-lifetime/attachment lease.
struct OwnerLayout {
    static constexpr uint32_t RootSlot = 0x6dd8f0;
    static constexpr uint32_t OverrideSlot = 0x6dd930;
    static constexpr uint32_t CETSize = 13272;
    static constexpr uint32_t ScriptingOffset = 11232;
    static constexpr uint32_t OverrideOffset = 11928;
    static constexpr uint32_t MutexOffset = 12184;
    static constexpr uint32_t ScriptingBackPointer = 248;
    static constexpr uint32_t StartupMarker = 12216;
};
// Two independently matched PE/PDB images, one external gate. Native
// image identity is separate from mod-source eligibility.
enum class ImageKind : uint8_t { Unknown, Official, PinnedProfiler104, Cp25Official, Cp25Profiler };
// CET swaps the actual SDK function descriptor into CallChain::Trampoline.
// CP2.5 grows CBaseFunction by 0x40; CClassFunction::parent moves with it.
// Keep this cold-path read tied to exact image identity, never to a guessed
// runtime layout or the previous game's offsets.
inline constexpr uint32_t TrampolineParentOffset(ImageKind kind) noexcept {
    switch(kind){
    case ImageKind::Official:case ImageKind::PinnedProfiler104:return 0xb0;
    case ImageKind::Cp25Official:case ImageKind::Cp25Profiler:return 0xf0;
    default:return 0;
    }
}
template<class Read>
bool ReadTrampolineTarget(ImageKind kind,uintptr_t trampoline,uintptr_t& parent,uint64_t& name,Read&& read) noexcept {
    parent=0;name=0;
    const auto offset=TrampolineParentOffset(kind);
    if(!offset||!trampoline||(trampoline&7)||trampoline>UINTPTR_MAX-offset-sizeof(uintptr_t))return false;
    uint32_t flags=0;
    // CET uses a CGlobalFunction for a non-native static descriptor; that
    // object has regIndex, not a parent, at the derived-class offset.
    // Flags remain at 0xa8 in both SDKs; bit0 native, bit1 static.
    if(!read(trampoline+0xa8,flags)||(flags&3u)==2u)return false;
    uint64_t actualName=0;uintptr_t actualParent=0;
    if(!read(trampoline+8,actualName)||!read(trampoline+offset,actualParent)||
       !actualName||!actualParent||(actualParent&7))return false;
    parent=actualParent;name=actualName;return true;
}
enum class PreMarshallingShape : uint8_t {
    R14Chain, R15Chain, RbxNodeRbpMinus28, RbxNodeRbpZero, RbxNodeRbpMinus18
};
enum class IndividualFrameShape : uint8_t { LegacyRspRsi, Cp25RbpR14, Cp25RspR14Getter, Cp25RspR12Getter };
struct DispatchSite {
    uint32_t guard,active,empty,start,end,unwind;
    bool r15;
    std::array<uint8_t,11> bytes;
    PreMarshallingShape shape=r15?PreMarshallingShape::R15Chain:PreMarshallingShape::R14Chain;
    uint8_t length=11;
    uint32_t executeCall=0;
};
struct OwnerOffsets {
    uint32_t size=OwnerLayout::CETSize;
    uint32_t scripting=OwnerLayout::ScriptingOffset;
    uint32_t overrideOwner=OwnerLayout::OverrideOffset;
    uint32_t mutex=OwnerLayout::MutexOffset;
    uint32_t scriptingBackPointer=OwnerLayout::ScriptingBackPointer;
    uint32_t startup=OwnerLayout::StartupMarker;
    constexpr bool Valid() const noexcept {
        return size>=8&&scripting<size&&overrideOwner<size&&mutex<=size-8&&
            !(scripting&7)&&!(overrideOwner&7)&&!(mutex&7)&&!(scriptingBackPointer&7)&&
            overrideOwner<=size-8&&scriptingBackPointer<=size-8-overrideOwner&&
            startup<size&&scripting<=overrideOwner&&overrideOwner<=mutex;
    }
};
inline constexpr OwnerOffsets Cp25OfficialOwnerOffsets{13384,11232,11928,12184,248,12328};
static_assert(Cp25OfficialOwnerOffsets.Valid());
struct ClearSite {
    uint32_t guard=0,start=0,end=0,unwind=0,handler=0;
    uint8_t length=0;
    std::array<uint8_t,11> stock{};
};
struct DispatchImageLayout {
    ImageKind kind;
    const char* sha256;
    uint32_t imageSize,rootSlot,overrideSlot,execute,clear,clearStart,clearUnwind,clearHandler,personality;
    std::array<uint8_t,11> clearStock;
    std::array<DispatchSite,2> sites;
    OwnerOffsets owner{};
    uint8_t clearLength=5;
    ClearSite secondClear{};
    uint32_t clearEnd=0;
    constexpr ClearSite ClearAt(size_t i) const noexcept {
        return i==0?ClearSite{clear,clearStart,clearEnd,clearUnwind,clearHandler,clearLength,clearStock}:
            i==1?secondClear:ClearSite{};
    }
    constexpr size_t ClearCount() const noexcept {return secondClear.guard?2:1;}
};
inline constexpr DispatchImageLayout OfficialImage{
    ImageKind::Official,"43a7b94698979703f9dfa2b0950607c9a88f53b84bbf09a8e593c7e218d41059",
    7536640,OwnerLayout::RootSlot,OwnerLayout::OverrideSlot,0x1092d0,0x107f0c,0x107ee0,0x6751c4,0,0x564a28,
    {0x49,0x8b,0x5c,0x24,0x30},
    {{
        {0x10834f,0x10835a,0x1087e9,0x1080b0,0x108882,0x675204,true,
         {0x41,0x80,0x7f,0x70,0,0x0f,0x85,0x8f,0x04,0,0}},
        {0x108b41,0x108b4c,0x109200,0x108890,0x1092c8,0x6752c4,false,
         {0x41,0x80,0x7e,0x70,0,0x0f,0x85,0xb4,0x06,0,0}}
    }}
};
// Existing pinned profiler #104, matched PE/PDB proof #33.
// Identical chain/owner members, but distinct code addresses and Clear FH4.
inline constexpr DispatchImageLayout PinnedProfilerImage{
    ImageKind::PinnedProfiler104,"9408a598fc5d3bc4f38f6a6cb78e0639eb829291aeb93d16dedcbe118b241045",
    21094400,0x13bdab0,0x13bdaf0,0x1147e0,0x1131a2,0x113160,0x6ce230,0x5b5736,0x5b51d0,
    {0x90,0x49,0x8b,0x5e,0x30},
    {{
        {0x11361f,0x11362a,0x113bb9,0x113380,0x113c52,0x6ce270,true,
         {0x41,0x80,0x7f,0x70,0,0x0f,0x85,0x8f,0x05,0,0}},
        {0x113f14,0x113f1f,0x114709,0x113c60,0x1147d1,0x6ce340,false,
         {0x41,0x80,0x7e,0x70,0,0x0f,0x85,0xea,0x07,0,0}}
    }}
};
// Candidate coordinates from the independently matched CP2.5 PE/PDB
// evidence and Windows replay. These are preparation data, NOT admission.
// Corrected profiler owner fields independently recovered from its exact
// constructor and publication instructions; candidate only, not live admission.
inline constexpr DispatchImageLayout Cp25OfficialCandidate{
    ImageKind::Cp25Official,"f0acdad154bd0033583e0f6e675ea18b4bdb60cda28133d792a4674e6d7f228a",
    7811072,0x7105c8,0x710600,0x11dc30,0x153034,0x152e60,0x6b6244,0x5bf320,0x5bf320,
    {0x49,0x8b,0x9d,0x70,0x04,0,0},
    {{
        {0x11c97d,0x11c987,0x11ce9b,0x11c7c0,0x11cfac,0x6b0a00,false,
         {0x80,0x7b,0x78,0,0x0f,0x85,0x14,0x05,0,0},PreMarshallingShape::RbxNodeRbpMinus28,10,0x11ce16},
        {0x11d238,0x11d242,0x11daed,0x11cfb0,0x11dc2a,0x6b0ad0,false,
         {0x80,0x7b,0x78,0,0x0f,0x85,0xab,0x08,0,0},PreMarshallingShape::RbxNodeRbpZero,10,0x11da79}
    }},
    Cp25OfficialOwnerOffsets,7,
    {0x152c4f,0x152b80,0x152c7e,0x6b6200,0,7,{0x49,0x8b,0x9e,0xe8,0x02,0,0}},0x1538e5
};
inline constexpr OwnerOffsets Cp25ProfilerOwnerOffsets{13384,11232,11928,12184,248,12328};
static_assert(Cp25ProfilerOwnerOffsets.Valid());
inline constexpr DispatchImageLayout Cp25ProfilerCandidate{
    ImageKind::Cp25Profiler,"ed5a33c84d7747c37b926d669c1cdce7eb30abcb8293c7609e7aa3999a950e7d",
    21323776,0x764508,0x764548,0x123410,0x15e3da,0x15e200,0x704c64,0x605a40,0x605a40,
    {0x90,0x4d,0x8b,0xbd,0x70,0x04,0,0},
    {{
        {0x122037,0x122041,0x12263b,0x121e80,0x122753,0x6fe854,false,
         {0x80,0x7b,0x78,0,0x0f,0x85,0xfa,0x05,0,0},PreMarshallingShape::RbxNodeRbpMinus18,10,0x1225b2},
        {0x122916,0x122920,0x1232f5,0x122760,0x123402,0x6fe92c,false,
         {0x80,0x7b,0x78,0,0x0f,0x85,0xd5,0x09,0,0},PreMarshallingShape::RbxNodeRbpZero,10,0x123279}
    }},
    Cp25ProfilerOwnerOffsets,8,
    {0x15dfc0,0x15df00,0x15e1c7,0x704c28,0x6058fa,8,{0x90,0x4c,0x8b,0xb5,0xe8,0x02,0,0}},0x15ecca
};
inline constexpr const DispatchImageLayout* CandidateImageLayout(ImageKind kind) noexcept {
    return kind==ImageKind::Cp25Official?&Cp25OfficialCandidate:
           kind==ImageKind::Cp25Profiler?&Cp25ProfilerCandidate:nullptr;
}
// Matched ExecuteChain frame and actual protected Lua invocation return
// sites. These are admission data for cold stack discovery, not skip edges.
enum class InvocationFrameShape : uint8_t { LegacyRspRsi, RbpMinusR14, RspR14, RspR12 };
struct BeforeInvocationFrame {
    uint32_t start,end,unwind,chainStackOffset;
    std::array<uint32_t,2> returns;
    // Offset is a positive magnitude: RSP+offset for legacy, RBP-offset
    // for the independently matched CP2.5 candidate. Defaults preserve
    // all existing aggregate initialization and legacy descriptors.
    InvocationFrameShape shape=InvocationFrameShape::LegacyRspRsi;
};
inline constexpr BeforeInvocationFrame OfficialBeforeFrame{
    0x1092d0,0x109fab,0x675380,0x68,{0x109462,0x1094ec}
};
inline constexpr BeforeInvocationFrame PinnedProfilerBeforeFrame{
    0x1147e0,0x11545a,0x6ce410,0x58,{0x114909,0x11494a}
};
// Actual After invocation returns independently verified in dispatch #44.
inline constexpr BeforeInvocationFrame OfficialAfterFrame{
    0x1092d0,0x109fab,0x675380,0x68,{0x109bf3,0x109cd2}
};
inline constexpr BeforeInvocationFrame PinnedProfilerAfterFrame{
    0x1147e0,0x11545a,0x6ce410,0x58,{0x1150bf,0x115162}
};
inline constexpr BeforeInvocationFrame Cp25OfficialBeforeFrame{
    0x11dc30,0x11e76d,0x6b0bb0,0x68,{0x11dd45,0x11dd45},InvocationFrameShape::RbpMinusR14
};
inline constexpr BeforeInvocationFrame Cp25OfficialAfterFrame{
    0x11dc30,0x11e76d,0x6b0bb0,0x68,{0x11e48c,0x11e48c},InvocationFrameShape::RbpMinusR14
};
inline constexpr BeforeInvocationFrame Cp25ProfilerBeforeFrame{
    0x123410,0x12433a,0x6fea18,0x68,{0x12353e,0x123685},InvocationFrameShape::RspR12
};
inline constexpr BeforeInvocationFrame Cp25ProfilerAfterFrame{
    0x123410,0x12433a,0x6fea18,0x68,{0x123ebe,0x12400d},InvocationFrameShape::RspR12
};
inline constexpr const BeforeInvocationFrame* AfterFrame(ImageKind kind)noexcept{
    return kind==ImageKind::Official?&OfficialAfterFrame:
           kind==ImageKind::PinnedProfiler104?&PinnedProfilerAfterFrame:
           kind==ImageKind::Cp25Official?&Cp25OfficialAfterFrame:
           kind==ImageKind::Cp25Profiler?&Cp25ProfilerAfterFrame:nullptr;
}
inline constexpr const BeforeInvocationFrame* BeforeFrame(ImageKind kind)noexcept{
    return kind==ImageKind::Official?&OfficialBeforeFrame:
           kind==ImageKind::PinnedProfiler104?&PinnedProfilerBeforeFrame:
           kind==ImageKind::Cp25Official?&Cp25OfficialBeforeFrame:
           kind==ImageKind::Cp25Profiler?&Cp25ProfilerBeforeFrame:nullptr;
}
// Exact compiled Before loop entry and original iterator-advance edge.
struct IndividualBeforeSite {
    uint32_t guard,active,next,getter;
    uint8_t length;
    std::array<uint8_t,11> stock;
    IndividualFrameShape shape=IndividualFrameShape::LegacyRspRsi;
};
inline constexpr IndividualBeforeSite OfficialIndividualBefore{
    0x1093e0,0x1093e6,0x10961c,0,6,{0x48,0x8b,0x3e,0x8b,0x47,0x10}
};
inline constexpr IndividualBeforeSite PinnedProfilerIndividualBefore{
    0x1148e0,0x1148e5,0x114a96,0xa36f0,5,{0xe8,0x0b,0xee,0xf8,0xff,0}
};
inline constexpr IndividualBeforeSite OfficialIndividualAfter{
    0x109b70,0x109b76,0x109e1a,0,6,{0x48,0x8b,0x3e,0x8b,0x47,0x10}
};
inline constexpr IndividualBeforeSite PinnedProfilerIndividualAfter{
    0x115090,0x115095,0x1152a5,0xa36f0,5,{0xe8,0x5b,0xe6,0xf8,0xff,0}
};
inline constexpr IndividualBeforeSite Cp25OfficialIndividualBefore{
    0x11dd30,0x11dd38,0x11de5f,0,8,{0x4c,0x89,0x6d,0xa8,0x4c,0x8d,0x45,0xa8},
    IndividualFrameShape::Cp25RbpR14
};
inline constexpr IndividualBeforeSite Cp25OfficialIndividualAfter{
    0x11e470,0x11e475,0x11e596,0,5,{0x48,0x8b,0x44,0x24,0x50},IndividualFrameShape::Cp25RbpR14
};
inline constexpr IndividualBeforeSite Cp25ProfilerIndividualBefore{
    0x123518,0x12351d,0x1237e9,0xaeaa0,5,{0xe8,0x83,0xb5,0xf8,0xff},IndividualFrameShape::Cp25RspR12Getter
};
inline constexpr IndividualBeforeSite Cp25ProfilerIndividualAfter{
    0x123e91,0x123e96,0x124163,0xaeaa0,5,{0xe8,0x0a,0xac,0xf8,0xff},IndividualFrameShape::Cp25RspR12Getter
};
inline constexpr const IndividualBeforeSite* IndividualAfter(ImageKind kind)noexcept{
    return kind==ImageKind::Official?&OfficialIndividualAfter:
           kind==ImageKind::PinnedProfiler104?&PinnedProfilerIndividualAfter:
           kind==ImageKind::Cp25Official?&Cp25OfficialIndividualAfter:
           kind==ImageKind::Cp25Profiler?&Cp25ProfilerIndividualAfter:nullptr;
}
inline constexpr const IndividualBeforeSite* IndividualBefore(ImageKind kind)noexcept{
    return kind==ImageKind::Official?&OfficialIndividualBefore:
           kind==ImageKind::PinnedProfiler104?&PinnedProfilerIndividualBefore:
           kind==ImageKind::Cp25Official?&Cp25OfficialIndividualBefore:
           kind==ImageKind::Cp25Profiler?&Cp25ProfilerIndividualBefore:nullptr;
}
inline constexpr const DispatchImageLayout* ImageLayout(ImageKind kind) noexcept {
    return kind==ImageKind::Official?&OfficialImage:
           kind==ImageKind::PinnedProfiler104?&PinnedProfilerImage:nullptr;
}
static_assert(!ImageLayout(ImageKind::Cp25Official)&&!ImageLayout(ImageKind::Cp25Profiler),
              "Candidate descriptors do not authorize a live attachment");
// This CP2.5-only plugin must not admit the legacy 2.31 images, even
// if their exact PE identities are verified by the offline research path.
inline constexpr const DispatchImageLayout* LiveImageLayout(ImageKind kind) noexcept {
    // Exact official and corrected profiler CP2.5 identities; both
    // independently verified by the same transaction/unwind contracts.
    return kind==ImageKind::Cp25Official?&Cp25OfficialCandidate:
           kind==ImageKind::Cp25Profiler?&Cp25ProfilerCandidate:nullptr;
}
enum class DispatchStage : uint8_t { Discovery, Individual, Full };
inline constexpr DispatchStage LiveDispatchStage(ImageKind kind) noexcept {
    return LiveImageLayout(kind)?DispatchStage::Full:DispatchStage::Discovery;
}
inline constexpr bool UsesSoleBinding(DispatchStage stage,bool sole) noexcept {
    return sole&&stage!=DispatchStage::Individual;
}
inline constexpr bool AllowsSleep(DispatchStage stage,bool individual) noexcept {
    return stage==DispatchStage::Full||(stage==DispatchStage::Individual&&individual);
}
static_assert(!LiveImageLayout(ImageKind::Official)&&!LiveImageLayout(ImageKind::PinnedProfiler104)&&
              LiveImageLayout(ImageKind::Cp25Official)==&Cp25OfficialCandidate&&
              LiveDispatchStage(ImageKind::Cp25Official)==DispatchStage::Full&&
              LiveImageLayout(ImageKind::Cp25Profiler)==&Cp25ProfilerCandidate&&
              LiveDispatchStage(ImageKind::Cp25Profiler)==DispatchStage::Full,
              "Only two exact CP2.5 full dispatch images are eligible");
enum class OwnerStatus : int32_t {
    AbsentModule = 0, ReadySnapshot = 1, NotInitialized = 2,
    UnsupportedImage = -1, ReadFailure = -2, Inconsistent = -3
};
// A read-only snapshot under a temporary module reference, never acquire
// the dispatcher lock or save a live pointer across the call.
OwnerStatus CheckLoadedOwner() noexcept;
// Inspect exact-layout owner storage. The caller must separately prove
// image identity; this helper alone neither admits a module nor grants a lock.
OwnerStatus InspectOwnerSnapshot(const void* verifiedImage, ImageKind kind=ImageKind::Official) noexcept;
// Read-only candidate/fixture helper; cannot admit or attach any image.
OwnerStatus InspectOwnerSnapshot(const void* verifiedImage,const DispatchImageLayout& layout) noexcept;

// Explicit developer probe. No module load, no writes, no recurring work.
Identity CheckLoadedCET() noexcept;
// Same read-only gate used for official image mapping tests.
struct ProbeDetail {
    ImageKind kind=ImageKind::Unknown;
    const char* stage = "not started";
    uint32_t rva = 0;
    uint32_t offset = 0;
    uint32_t error = 0;
    uint8_t expected = 0, actual = 0;
    uint32_t imageBaseOffset = 0;
    uint64_t diskImageBase = 0, mappedImageBase = 0;
};
Identity CheckImage(const std::filesystem::path& file, const void* mappedImage,
                    ProbeDetail* detail = nullptr) noexcept;
Identity CheckLiveImage(const std::filesystem::path& file, const void* mappedImage,
                        ProbeDetail* detail = nullptr) noexcept;
#ifdef GCET_DISPATCH_RESEARCH
// Exact raw-byte private PE copy only. Not a loaded-image admission path.
Identity CheckPrivateCandidateCopy(const std::filesystem::path&,const void*,ImageKind,ProbeDetail* =nullptr) noexcept;
#endif
}
