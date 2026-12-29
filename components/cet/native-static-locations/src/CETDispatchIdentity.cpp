#define NOMINMAX
#include "CETDispatchIdentity.hpp"
#include <windows.h>
#include <bcrypt.h>
#include <array>
#include <cstring>
#include <cstddef>
#include <fstream>
#include <vector>
#include <stdexcept>
#include <iterator>
#include <span>

namespace gcet::cet_dispatch {
namespace {
// Verified image identities and attachment coordinates are defined together.
struct Range { uint32_t begin, end; bool executable=true; };
constexpr Range kOfficialRanges[] = {
    {0x1080b0, 0x108882}, // complete pure-script dispatch body
    {0x108890, 0x1092c8}, // complete native-stack dispatch body
    {0x1092d0, 0x109fab}, // complete ExecuteChain, including individual Before edge
    {0x10adf0, 0x10ae00}, // Override entry
    {0x107ee0, 0x107f11}, // Clear prologue, acquisition and locked invalidation site
    {0x564a28, 0x564a8c}, // original GS/FH4 personality
    {0x6751c4, 0x6751e0, false}, // Clear unwind header/slots
    {0x675204, 0x675234, false}, // pure dispatch unwind/handler data
    {0x6752c4, 0x6752f0, false}, // native dispatch unwind/handler data
    {0x675380, 0x6753a0, false}, // ExecuteChain completed frame and FH4 data
    {0x15f590, 0x15f5a0}  // ToLua entry
};
constexpr Range kProfilerRanges[] = {
    {0x113380,0x113c52},{0x113c60,0x1147d1},
    {0x1147e0,0x11545a},{0xa36f0,0xa3762},{0x116480,0x116490},
    {0x113160,0x1131a7},{0x5b51d0,0x5b5234},{0x5b5736,0x5b573c},
    {0x6ce230,0x6ce258,false},{0x6ce270,0x6ce2a0,false},
    {0x6ce340,0x6ce370,false},{0x6ce410,0x6ce434,false},{0x186b50,0x186b60}
};
// Exact official CP2.5 normal dispatch and locked Clear extents from
// matched PE/PDB, 47252613625/47253623331. Compare mapped code and
// associated frame metadata before any attachment, not just patch bytes.
constexpr Range kCp25OfficialRanges[] = {
    {0x11c7c0,0x11cfac},{0x11cfb0,0x11dc2a},{0x11dc30,0x11e76d},
    {0x152e60,0x1538e5},{0x152b80,0x152c7e},{0x5bf320,0x5bf384},
    {0x6b0a00,0x6b0be0,false},{0x6b6200,0x6b6280,false}
};
// Independently matched corrected CP2.5 profiler PE/PDB, native producer run 52611782345.
 // These file-backed spans contain no image base relocations. Verify the
 // actual dispatch, getter, Clear, personalities and their unwind records
 // before permitting the same native guard transaction.
constexpr Range kCp25ProfilerRanges[] = {
    {0x121d20,0x1225f3},{0x122600,0x1232a2},{0x1232b0,0x1241da},
    {0x15e2a0,0x15e567},{0x15e5a0,0x15f06a},
    {0xaeaa0,0xafa6c},{0x60602a,0x606030},{0x606170,0x6061d8},
    {0x6ff7d8,0x6ffaf8,false},{0x705d74,0x705e68,false},
    {0x6f528c,0x6f5368,false},{0x6e78b4,0x6e78d0,false},
    {0x141940c,0x1419418,false},{0x141d120,0x141d144,false},
    {0x141f484,0x141f49c,false},{0x144bd94,0x144bda0,false}
};
struct ModuleRef {
    HMODULE value = nullptr;
    ~ModuleRef(){ if(value) FreeLibrary(value); }
};
struct Algorithm {
    BCRYPT_ALG_HANDLE value = nullptr;
    ~Algorithm(){ if(value) BCryptCloseAlgorithmProvider(value,0); }
};
const DispatchImageLayout* IdentifyFile(std::vector<unsigned char>& bytes,const DispatchImageLayout* privateCandidate=nullptr,bool live=false) {
    Algorithm alg;
    if(BCryptOpenAlgorithmProvider(&alg.value,BCRYPT_SHA256_ALGORITHM,nullptr,0)!=0)
        throw std::runtime_error("SHA256 provider unavailable");
    std::array<unsigned char,32> digest{};
    if(BCryptHash(alg.value,nullptr,0,bytes.data(),
        static_cast<ULONG>(bytes.size()),digest.data(),static_cast<ULONG>(digest.size()))!=0)
        throw std::runtime_error("SHA256 failed");
    constexpr char digits[]="0123456789abcdef";
    const std::array<const DispatchImageLayout*,2> legacy{&OfficialImage,&PinnedProfilerImage};
    const std::array<const DispatchImageLayout*,2> discovery{LiveImageLayout(ImageKind::Cp25Official),
        LiveImageLayout(ImageKind::Cp25Profiler)};
    const std::span<const DispatchImageLayout* const> accepted=privateCandidate?
        std::span<const DispatchImageLayout* const>(&privateCandidate,1):
        live?std::span<const DispatchImageLayout* const>(discovery):
             std::span<const DispatchImageLayout* const>(legacy);
    for(auto* layout:accepted){
        if(!layout)continue;
        bool same=true;
        for(size_t i=0;i<digest.size();++i)
            if(layout->sha256[i*2]!=digits[digest[i]>>4]||layout->sha256[i*2+1]!=digits[digest[i]&15]){
                same=false;break;
            }
        if(same)return layout;
    }
    return nullptr;
}
template<class T> bool ReadAt(const std::vector<unsigned char>& bytes,size_t offset,T& value) {
    if(offset>bytes.size()||sizeof(T)>bytes.size()-offset)return false;
    std::memcpy(&value,bytes.data()+offset,sizeof(T));return true;
}
bool EqualMapped(const void* mapped,uint32_t imageSize,uint32_t rva,const unsigned char* expected,size_t count,
                 ProbeDetail* detail) {
    if(detail)detail->rva=rva;
    auto address=reinterpret_cast<uintptr_t>(mapped);
    if(!address||rva>imageSize||count>imageSize-rva||address>UINTPTR_MAX-rva)return false;
    std::vector<unsigned char> live(count);
    SIZE_T read=0;
    if(!ReadProcessMemory(GetCurrentProcess(),reinterpret_cast<const void*>(address+rva),
        live.data(),count,&read)||read!=count){
        if(detail)detail->error=GetLastError();
        return false;
    }
    for(size_t i=0;i<count;++i){
        if(live[i]==expected[i])continue;
        if(detail){detail->offset=static_cast<uint32_t>(i);detail->expected=expected[i];detail->actual=live[i];}
        return false;
    }
    return true;
}
template<class T> bool ReadProcessValue(uintptr_t address,T& value) noexcept {
    if(!address||address>UINTPTR_MAX-sizeof(T))return false;
    SIZE_T read=0;
    return ReadProcessMemory(GetCurrentProcess(),reinterpret_cast<const void*>(address),
                             &value,sizeof(T),&read)!=FALSE&&read==sizeof(T);
}
bool WritableOwnerRange(uintptr_t address,size_t size) noexcept {
    if(!address||address>UINTPTR_MAX-size)return false;
    MEMORY_BASIC_INFORMATION mbi{};
    if(VirtualQuery(reinterpret_cast<const void*>(address),&mbi,sizeof(mbi))!=sizeof(mbi))return false;
    const auto start=reinterpret_cast<uintptr_t>(mbi.BaseAddress);
    return mbi.State==MEM_COMMIT&&mbi.Type==MEM_PRIVATE&&mbi.Protect==PAGE_READWRITE&&
           address>=start&&address-start<=mbi.RegionSize&&size<=mbi.RegionSize-(address-start);
}
}

OwnerStatus InspectOwnerSnapshot(const void* verifiedImage,ImageKind kind) noexcept {
    const auto* layout=LiveImageLayout(kind);
    if(!layout)layout=ImageLayout(kind); // retained offline legacy owner contract
    if(!layout)return OwnerStatus::UnsupportedImage;
    return InspectOwnerSnapshot(verifiedImage,*layout);
}
OwnerStatus InspectOwnerSnapshot(const void* verifiedImage,const DispatchImageLayout& layout) noexcept {
    const auto& offsets=layout.owner;
    if(!offsets.Valid()||!layout.rootSlot||!layout.overrideSlot||layout.imageSize<sizeof(uintptr_t)||
       layout.rootSlot>layout.imageSize-sizeof(uintptr_t)||
       layout.overrideSlot>layout.imageSize-sizeof(uintptr_t)||
       (layout.rootSlot&7)||(layout.overrideSlot&7)||layout.rootSlot==layout.overrideSlot)
        return OwnerStatus::UnsupportedImage;
    const auto base=reinterpret_cast<uintptr_t>(verifiedImage);
    if(!base||base>UINTPTR_MAX-layout.imageSize)return OwnerStatus::ReadFailure;
    uintptr_t root=0,overrideOwner=0;
    if(!ReadProcessValue(base+layout.rootSlot,root)||
       !ReadProcessValue(base+layout.overrideSlot,overrideOwner))return OwnerStatus::ReadFailure;
    if(!root||!overrideOwner)return OwnerStatus::NotInitialized;
    if((root&7)||root>UINTPTR_MAX-offsets.size||
       overrideOwner!=root+offsets.overrideOwner)return OwnerStatus::Inconsistent;
    if(!WritableOwnerRange(root,offsets.size))return OwnerStatus::ReadFailure;
    uintptr_t scripting=0,rootAgain=0,overrideAgain=0;
    uint8_t initialized=0,initializedAgain=0;
    if(!ReadProcessValue(overrideOwner+offsets.scriptingBackPointer,scripting)||
       !ReadProcessValue(root+offsets.startup,initialized)||
       !ReadProcessValue(base+layout.rootSlot,rootAgain)||
       !ReadProcessValue(base+layout.overrideSlot,overrideAgain)||
       !ReadProcessValue(root+offsets.startup,initializedAgain))return OwnerStatus::ReadFailure;
    if(root!=rootAgain||overrideOwner!=overrideAgain||initialized!=initializedAgain||
       scripting!=root+offsets.scripting||initialized>1)return OwnerStatus::Inconsistent;
    return initialized==1?OwnerStatus::ReadySnapshot:OwnerStatus::NotInitialized;
}

static Identity CheckImageImpl(const std::filesystem::path& file,const void* mappedImage,ProbeDetail* detail,
                               const DispatchImageLayout* privateCandidate=nullptr,bool live=false) noexcept {
    if(detail)*detail={};
    auto stage=[detail](const char* name){if(detail)detail->stage=name;};
    try {
        stage("open");
        std::ifstream in(file,std::ios::binary|std::ios::ate);
        if(!in)return Identity::ReadFailure;
        stage("size");
        auto length=in.tellg();
        if(length<=0||length>32*1024*1024)return Identity::UnsupportedFile;
        std::vector<unsigned char> bytes(static_cast<size_t>(length));
        stage("read");
        in.seekg(0);
        if(!in.read(reinterpret_cast<char*>(bytes.data()),static_cast<std::streamsize>(bytes.size())))
            return Identity::ReadFailure;
        stage("sha256");
        const auto* layout=IdentifyFile(bytes,privateCandidate,live);
        if(!layout||(live&&!LiveImageLayout(layout->kind)))return Identity::UnsupportedFile;
        stage("PE header");
        IMAGE_DOS_HEADER dos{};
        IMAGE_NT_HEADERS64 nt{};
        if(!ReadAt(bytes,0,dos)||dos.e_magic!=IMAGE_DOS_SIGNATURE||dos.e_lfanew<0||
            !ReadAt(bytes,static_cast<size_t>(dos.e_lfanew),nt)||
            nt.Signature!=IMAGE_NT_SIGNATURE||nt.FileHeader.Machine!=IMAGE_FILE_MACHINE_AMD64||
            nt.OptionalHeader.Magic!=IMAGE_NT_OPTIONAL_HDR64_MAGIC||
            nt.OptionalHeader.SizeOfImage!=layout->imageSize)
            return Identity::UnsupportedFile;
        if(live){
            stage("loaded image allocation");
            MEMORY_BASIC_INFORMATION mbi{};
            if(!mappedImage||VirtualQuery(mappedImage,&mbi,sizeof(mbi))!=sizeof(mbi)||
               mbi.Type!=MEM_IMAGE||mbi.AllocationBase!=mappedImage)
                return Identity::LoadedCodeMismatch;
        }
        stage("mapped headers");
        auto headers=nt.OptionalHeader.SizeOfHeaders;
        if(!headers||headers>bytes.size()||!mappedImage)return Identity::LoadedCodeMismatch;
        // Windows' image-section mapper can rewrite the preferred ImageBase
        // for ASLR. It is an address, not image identity. Prove the precise
        // PE field and normalize ONLY that aligned nonzero 64-bit address.
        // Every other header byte, exact on-disk SHA and code range stay strict.
        const size_t baseOffset=static_cast<size_t>(dos.e_lfanew)+
            offsetof(IMAGE_NT_HEADERS64,OptionalHeader)+offsetof(IMAGE_OPTIONAL_HEADER64,ImageBase);
        if(baseOffset>headers||sizeof(uint64_t)>headers-baseOffset)
            return Identity::UnsupportedFile;
        uint64_t liveBase=0;
        SIZE_T read=0;
        if(detail){
            detail->imageBaseOffset=static_cast<uint32_t>(baseOffset);
            detail->diskImageBase=nt.OptionalHeader.ImageBase;
        }
        auto address=reinterpret_cast<uintptr_t>(mappedImage);
        if(address>UINTPTR_MAX-baseOffset||
            !ReadProcessMemory(GetCurrentProcess(),reinterpret_cast<const void*>(address+baseOffset),
                               &liveBase,sizeof(liveBase),&read)||read!=sizeof(liveBase)){
            if(detail)detail->error=GetLastError();
            return Identity::LoadedCodeMismatch;
        }
        if(detail)detail->mappedImageBase=liveBase;
        if(!liveBase||(liveBase&0xffff)!=0)return Identity::LoadedCodeMismatch;
        std::vector<unsigned char> expectedHeader(bytes.begin(),bytes.begin()+headers);
        std::memcpy(expectedHeader.data()+baseOffset,&liveBase,sizeof(liveBase));
        if(!EqualMapped(mappedImage,layout->imageSize,0,expectedHeader.data(),headers,detail))
            return Identity::LoadedCodeMismatch;
        size_t sectionStart=static_cast<size_t>(dos.e_lfanew)+sizeof(DWORD)+
            sizeof(IMAGE_FILE_HEADER)+nt.FileHeader.SizeOfOptionalHeader;
#ifdef GCET_DISPATCH_RESEARCH
        if(privateCandidate){
            // Inert raw PE copy, no loader fixups or relocation allowance.
            // Compare every file-backed section, including original .pdata
            // and .xdata, not just the candidate patch bytes.
            stage("private candidate sections");
            MEMORY_BASIC_INFORMATION mbi{};
            if(VirtualQuery(mappedImage,&mbi,sizeof(mbi))!=sizeof(mbi)||
               mbi.Type!=MEM_PRIVATE||mbi.AllocationBase!=mappedImage)return Identity::LoadedCodeMismatch;
            for(uint16_t i=0;i<nt.FileHeader.NumberOfSections;++i){
                IMAGE_SECTION_HEADER section{};
                if(!ReadAt(bytes,sectionStart+i*sizeof(section),section))return Identity::UnsupportedFile;
                const size_t raw=section.PointerToRawData,count=section.SizeOfRawData;
                if(!count)continue;
                if(raw>bytes.size()||count>bytes.size()-raw)return Identity::UnsupportedFile;
                if(!EqualMapped(mappedImage,layout->imageSize,section.VirtualAddress,bytes.data()+raw,count,detail))
                    return Identity::LoadedCodeMismatch;
            }
            if(detail)detail->kind=layout->kind;
            stage("verified private candidate");return Identity::ExactImage;
        }
#endif
        stage("mapped dispatch code");
        const std::span<const Range> ranges=layout->kind==ImageKind::Cp25Official?
            std::span<const Range>(kCp25OfficialRanges):layout->kind==ImageKind::Cp25Profiler?
            std::span<const Range>(kCp25ProfilerRanges):layout->kind==ImageKind::Official?
            std::span<const Range>(kOfficialRanges):std::span<const Range>(kProfilerRanges);
        for(auto range:ranges){
            bool found=false;
            for(uint16_t i=0;i<nt.FileHeader.NumberOfSections;++i){
                IMAGE_SECTION_HEADER section{};
                if(!ReadAt(bytes,sectionStart+i*sizeof(section),section))
                    return Identity::UnsupportedFile;
                if((range.executable&&!(section.Characteristics&IMAGE_SCN_MEM_EXECUTE))||range.begin<section.VirtualAddress)
                    continue;
                uint32_t offset=range.begin-section.VirtualAddress;
                size_t count=range.end-range.begin;
                if(offset>section.SizeOfRawData||count>section.SizeOfRawData-offset)continue;
                size_t raw=static_cast<size_t>(section.PointerToRawData)+offset;
                if(raw>bytes.size()||count>bytes.size()-raw)return Identity::UnsupportedFile;
                if(!EqualMapped(mappedImage,layout->imageSize,range.begin,bytes.data()+raw,count,detail))
                    return Identity::LoadedCodeMismatch;
                found=true;break;
            }
            if(!found)return Identity::UnsupportedFile;
        }
        if(detail)detail->kind=layout->kind;
        stage("verified");
        return Identity::ExactImage;
    }catch(...){return Identity::ReadFailure;}
}

Identity CheckImage(const std::filesystem::path& file,const void* mappedImage,ProbeDetail* detail) noexcept {
    return CheckImageImpl(file,mappedImage,detail);
}
Identity CheckLiveImage(const std::filesystem::path& file,const void* mappedImage,ProbeDetail* detail) noexcept {
    return CheckImageImpl(file,mappedImage,detail,nullptr,true);
}
#ifdef GCET_DISPATCH_RESEARCH
Identity CheckPrivateCandidateCopy(const std::filesystem::path& file,const void* mappedImage,ImageKind kind,ProbeDetail* detail) noexcept {
    const auto* candidate=CandidateImageLayout(kind);
    return candidate?CheckImageImpl(file,mappedImage,detail,candidate):Identity::UnsupportedFile;
}
#endif

OwnerStatus CheckLoadedOwner() noexcept {
    try {
        ModuleRef module;
        if(!GetModuleHandleExW(0,L"cyber_engine_tweaks.asi",&module.value))
            return OwnerStatus::AbsentModule;
        wchar_t path[32768];
        DWORD count=GetModuleFileNameW(module.value,path,static_cast<DWORD>(std::size(path)));
        if(!count||count>=std::size(path))return OwnerStatus::ReadFailure;
        ProbeDetail detail;
        const auto identity=CheckLiveImage(std::filesystem::path(std::wstring(path,count)),module.value,&detail);
        if(identity!=Identity::ExactImage)
            return identity==Identity::ReadFailure?OwnerStatus::ReadFailure:OwnerStatus::UnsupportedImage;
        return InspectOwnerSnapshot(module.value,detail.kind);
    }catch(...){return OwnerStatus::ReadFailure;}
}

Identity CheckLoadedCET() noexcept {
    try {
        // Hold a reference only for the duration of the read. This never loads
        // an absent module or executes its initializer. No cached live pointer.
        ModuleRef module;
        if(!GetModuleHandleExW(0,L"cyber_engine_tweaks.asi",&module.value))
            return Identity::Unavailable;
        wchar_t path[32768];
        DWORD count=GetModuleFileNameW(module.value,path,static_cast<DWORD>(std::size(path)));
        if(!count||count>=std::size(path))return Identity::ReadFailure;
        return CheckLiveImage(std::filesystem::path(std::wstring(path,count)),module.value);
    }catch(...){return Identity::ReadFailure;}
}
}
