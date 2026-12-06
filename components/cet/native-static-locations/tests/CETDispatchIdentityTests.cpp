// Actual release mapped without loading CET or executing DllMain.
#define NOMINMAX
#include "CETDispatchIdentity.hpp"
#include "CETLiveObserver.hpp"
#include "CETCompletedUnwind.hpp"
#include <windows.h>
#include <filesystem>
#include <cstring>
#include <fstream>
#include <iostream>
#include <stdexcept>
#include <vector>
using gcet::cet_dispatch::Identity;
using gcet::cet_dispatch::CheckImage;
using gcet::cet_dispatch::CheckLoadedCET;
static void Check(bool value,const char* reason){if(!value)throw std::runtime_error(reason);}
struct File {
    HANDLE value=INVALID_HANDLE_VALUE;
    ~File(){if(value!=INVALID_HANDLE_VALUE)CloseHandle(value);}
};
struct Mapping {
    HANDLE value=nullptr;
    ~Mapping(){if(value)CloseHandle(value);}
};
struct View {
    void* value=nullptr;
    ~View(){if(value)UnmapViewOfFile(value);}
};
static void CheckOwnerContract(){
    using namespace gcet::cet_dispatch;
    struct Allocation {
        void* p=nullptr;
        ~Allocation(){if(p)VirtualFree(p,0,MEM_RELEASE);}
    } image{VirtualAlloc(nullptr,0x6de000,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE)},
      owner{VirtualAlloc(nullptr,OwnerLayout::CETSize,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE)};
    Check(image.p&&owner.p,"owner snapshot fixture allocation");
    auto* bytes=static_cast<uint8_t*>(image.p);
    auto* data=static_cast<uint8_t*>(owner.p);
    const auto root=reinterpret_cast<uintptr_t>(data);
    auto word=[](uint8_t* at,uintptr_t v){std::memcpy(at,&v,sizeof(v));};
    for(auto kind:{ImageKind::Unknown,ImageKind::Official,ImageKind::PinnedProfiler104,
                   ImageKind::Cp25Official,ImageKind::Cp25Profiler})
        Check((LiveImageLayout(kind)!=nullptr)==(kind==ImageKind::Cp25Official||kind==ImageKind::Cp25Profiler),
              "only exact CP2.5 official and corrected profiler may be admitted");
    Check(LiveDispatchStage(ImageKind::Cp25Official)==DispatchStage::Full&&
          LiveDispatchStage(ImageKind::Cp25Profiler)==DispatchStage::Full&&
          LiveDispatchStage(ImageKind::Official)==DispatchStage::Discovery&&
          LiveDispatchStage(ImageKind::PinnedProfiler104)==DispatchStage::Discovery,
          "only exact CP2.5 layouts may admit full dispatch");
    Check(!AllowsSleep(DispatchStage::Discovery,false)&&!AllowsSleep(DispatchStage::Discovery,true)&&
          !AllowsSleep(DispatchStage::Individual,false)&&AllowsSleep(DispatchStage::Individual,true)&&
          AllowsSleep(DispatchStage::Full,false)&&AllowsSleep(DispatchStage::Full,true),
          "sleep authorization must match physically admitted edges");
    Check(!UsesSoleBinding(DispatchStage::Individual,true)&&
          !UsesSoleBinding(DispatchStage::Individual,false)&&
          UsesSoleBinding(DispatchStage::Full,true)&&!UsesSoleBinding(DispatchStage::Full,false),
          "sole chain must use individual Context while aggregate remains stock");
    Check(InspectOwnerSnapshot(nullptr)==OwnerStatus::ReadFailure,"null owner image");
    Check(InspectOwnerSnapshot(bytes)==OwnerStatus::NotInitialized,"empty owner slots");
    word(bytes+OwnerLayout::RootSlot,root);
    Check(InspectOwnerSnapshot(bytes)==OwnerStatus::NotInitialized,"partially published owner");
    word(bytes+OwnerLayout::OverrideSlot,root+OwnerLayout::OverrideOffset);
    word(data+OwnerLayout::OverrideOffset+OwnerLayout::ScriptingBackPointer,root+OwnerLayout::ScriptingOffset);
    Check(InspectOwnerSnapshot(bytes)==OwnerStatus::NotInitialized,"startup incomplete");
    data[OwnerLayout::StartupMarker]=1;
    Check(InspectOwnerSnapshot(bytes)==OwnerStatus::ReadySnapshot,"coherent compiled layout");
    data[OwnerLayout::StartupMarker]=2;
    Check(InspectOwnerSnapshot(bytes)==OwnerStatus::Inconsistent,"invalid startup bool");
    data[OwnerLayout::StartupMarker]=1;
    word(bytes+OwnerLayout::OverrideSlot,root+OwnerLayout::OverrideOffset+8);
    Check(InspectOwnerSnapshot(bytes)==OwnerStatus::Inconsistent,"foreign override owner");
    word(bytes+OwnerLayout::OverrideSlot,root+OwnerLayout::OverrideOffset);
    word(data+OwnerLayout::OverrideOffset+OwnerLayout::ScriptingBackPointer,root);
    Check(InspectOwnerSnapshot(bytes)==OwnerStatus::Inconsistent,"foreign scripting back pointer");
    word(data+OwnerLayout::OverrideOffset+OwnerLayout::ScriptingBackPointer,root+OwnerLayout::ScriptingOffset);
    DWORD old=0,unused=0;
    Check(VirtualProtect(data,OwnerLayout::CETSize,PAGE_NOACCESS,&old)!=FALSE,"inaccessible owner fixture");
    Check(InspectOwnerSnapshot(bytes)==OwnerStatus::ReadFailure,"inaccessible owner accepted");
    Check(VirtualProtect(data,OwnerLayout::CETSize,old,&unused)!=FALSE,"restore owner fixture");
    Check(InspectOwnerSnapshot(bytes)==OwnerStatus::ReadySnapshot,"restored owner rejected");
    std::cout<<"Owner snapshot absent/partial/startup/inconsistent/unreadable/coherent PASS\n";
    // Independently matched official CP2.5 offsets; owner snapshot alone
    // is never a live attachment authorization.
    auto candidate=Cp25OfficialCandidate;
    Allocation image25{VirtualAlloc(nullptr,candidate.imageSize,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE)},
      owner25{VirtualAlloc(nullptr,candidate.owner.size,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE)};
    Check(image25.p&&owner25.p,"CP2.5 candidate owner fixture");
    auto* b25=static_cast<uint8_t*>(image25.p);auto* d25=static_cast<uint8_t*>(owner25.p);
    const auto root25=reinterpret_cast<uintptr_t>(d25);
    word(b25+candidate.rootSlot,root25);
    word(b25+candidate.overrideSlot,root25+candidate.owner.overrideOwner);
    word(d25+candidate.owner.overrideOwner+candidate.owner.scriptingBackPointer,root25+candidate.owner.scripting);
    d25[OwnerLayout::StartupMarker]=1;
    Check(InspectOwnerSnapshot(b25,candidate)==OwnerStatus::NotInitialized,"legacy startup marker must not admit CP2.5");
    d25[candidate.owner.startup]=1;
    Check(InspectOwnerSnapshot(b25,candidate)==OwnerStatus::ReadySnapshot,"CP2.5 candidate offsets");
    Check(InspectOwnerSnapshot(b25,ImageKind::Unknown)==OwnerStatus::UnsupportedImage&&
          InspectOwnerSnapshot(b25,ImageKind::Cp25Official)==OwnerStatus::ReadySnapshot&&
          !ImageLayout(ImageKind::Cp25Profiler),
          "CP2.5 does not change legacy offline admission");
    const auto& profiler=Cp25ProfilerCandidate;
    Allocation imageP{VirtualAlloc(nullptr,profiler.imageSize,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE)},
      ownerP{VirtualAlloc(nullptr,profiler.owner.size,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE)};
    Check(imageP.p&&ownerP.p,"corrected profiler owner fixture");
    auto* bp=static_cast<uint8_t*>(imageP.p);auto* dp=static_cast<uint8_t*>(ownerP.p);
    const auto rp=reinterpret_cast<uintptr_t>(dp);
    word(bp+profiler.rootSlot,rp);
    word(bp+profiler.overrideSlot,rp+profiler.owner.overrideOwner);
    word(dp+profiler.owner.overrideOwner+profiler.owner.scriptingBackPointer,rp+profiler.owner.scripting);
    Check(InspectOwnerSnapshot(bp,profiler)==OwnerStatus::NotInitialized,"corrected profiler startup incomplete");
    dp[profiler.owner.startup]=1;
    Check(InspectOwnerSnapshot(bp,profiler)==OwnerStatus::ReadySnapshot,"corrected profiler owner offsets");
    word(bp+profiler.overrideSlot,rp+profiler.owner.overrideOwner+8);
    Check(InspectOwnerSnapshot(bp,profiler)==OwnerStatus::Inconsistent,"corrected profiler foreign owner refused");
    auto bad=candidate;bad.owner.startup=bad.owner.size;
    Check(InspectOwnerSnapshot(b25,bad)==OwnerStatus::UnsupportedImage,"invalid owner offsets refused");
    bad=candidate;bad.owner.scriptingBackPointer=UINT32_MAX;
    Check(InspectOwnerSnapshot(b25,bad)==OwnerStatus::UnsupportedImage,"overflow owner back pointer refused");
    bad=candidate;bad.overrideSlot=bad.imageSize;
    Check(InspectOwnerSnapshot(b25,bad)==OwnerStatus::UnsupportedImage,"invalid singleton slot refused");
    d25[candidate.owner.startup]=2;
    Check(InspectOwnerSnapshot(b25,candidate)==OwnerStatus::Inconsistent,"CP2.5 invalid startup flag");
    std::cout<<"CP2.5 read-only owner layout and legacy marker refusal PASS\n";
}
#ifdef GCET_DISPATCH_RESEARCH
static void CheckPrivateTransaction(const std::filesystem::path& path,gcet::cet_dispatch::ImageKind kind){
    using namespace gcet::cet_dispatch;
    const auto* layout=CandidateImageLayout(kind);
    Check(layout&&!ImageLayout(kind),"candidate identity remains closed");
    std::ifstream in(path,std::ios::binary|std::ios::ate);
    Check(bool(in),"open private candidate source");
    const auto size=in.tellg();
    Check(size>0&&size<32*1024*1024,"bounded candidate file");
    std::vector<uint8_t> disk(static_cast<size_t>(size));in.seekg(0);
    Check(bool(in.read(reinterpret_cast<char*>(disk.data()),disk.size())),"read exact candidate file");
    Check(disk.size()>=sizeof(IMAGE_DOS_HEADER),"candidate DOS header");
    const auto* dos=reinterpret_cast<const IMAGE_DOS_HEADER*>(disk.data());
    Check(dos->e_magic==IMAGE_DOS_SIGNATURE&&dos->e_lfanew>=0&&
          size_t(dos->e_lfanew)+sizeof(IMAGE_NT_HEADERS64)<=disk.size(),"candidate DOS identity");
    const auto* nt=reinterpret_cast<const IMAGE_NT_HEADERS64*>(disk.data()+dos->e_lfanew);
    Check(nt->Signature==IMAGE_NT_SIGNATURE&&nt->OptionalHeader.SizeOfImage==layout->imageSize&&
          nt->OptionalHeader.SizeOfHeaders<=disk.size()&&nt->OptionalHeader.SizeOfHeaders<=layout->imageSize,
          "candidate PE layout");
    struct Allocation{uint8_t* p;~Allocation(){if(p)VirtualFree(p,0,MEM_RELEASE);}} image{
        static_cast<uint8_t*>(VirtualAlloc(nullptr,layout->imageSize,MEM_RESERVE|MEM_COMMIT,PAGE_READWRITE))};
    Check(image.p,"private candidate allocation");
    std::memcpy(image.p,disk.data(),nt->OptionalHeader.SizeOfHeaders);
    const auto* sections=IMAGE_FIRST_SECTION(nt);
    Check(reinterpret_cast<const uint8_t*>(sections+nt->FileHeader.NumberOfSections)<=disk.data()+disk.size(),
          "candidate section headers");
    for(unsigned i=0;i<nt->FileHeader.NumberOfSections;++i){
        const auto& s=sections[i];
        Check(s.VirtualAddress<=layout->imageSize&&s.SizeOfRawData<=layout->imageSize-s.VirtualAddress&&
              s.PointerToRawData<=disk.size()&&s.SizeOfRawData<=disk.size()-s.PointerToRawData,"candidate section bounds");
        if(s.SizeOfRawData)std::memcpy(image.p+s.VirtualAddress,disk.data()+s.PointerToRawData,s.SizeOfRawData);
    }
    Check(CheckPrivateCandidateCopy(path,image.p,kind)==Identity::ExactImage,"private exact identity");
    Check(CheckLiveImage(path,image.p)==Identity::LoadedCodeMismatch,"private allocation passed live gate");
    // Mutate one byte at each required guard, discovery call, Clear and
    // individual site. All must refuse before preparing anything.
    std::array<uint32_t,8> sites{layout->sites[0].guard,layout->sites[1].guard,
        layout->sites[0].executeCall,layout->sites[1].executeCall,layout->clear,
        IndividualBefore(kind)->guard,IndividualAfter(kind)->guard,layout->secondClear.guard};
    for(auto rva:sites){
        image.p[rva]^=1;
        Check(CheckPrivateCandidateCopy(path,image.p,kind)==Identity::LoadedCodeMismatch,"changed candidate patch byte");
        image.p[rva]^=1;
    }
    for(unsigned i=0;i<nt->FileHeader.NumberOfSections;++i){
        const auto& s=sections[i];
        if(!(s.Characteristics&IMAGE_SCN_MEM_EXECUTE)||!s.SizeOfRawData)continue;
        DWORD old=0;
        Check(VirtualProtect(image.p+s.VirtualAddress,s.SizeOfRawData,PAGE_EXECUTE_READ,&old)!=0,"private candidate code RX");
    }
    if(kind==ImageKind::Cp25Official){
        ExercisePrivateCandidateTransaction(path,image.p,kind,DispatchStage::Discovery);
        ExercisePrivateCandidateTransaction(path,image.p,kind,DispatchStage::Individual);
    }
    ExercisePrivateCandidateTransaction(path,image.p,kind);
}
#endif
int wmain(int argc,wchar_t** argv){
    try {
        Check(CheckLoadedCET()==Identity::Unavailable,"probe must not load missing CET");
        Check(!gcet::cet_dispatch::PrepareObserver(0x1000,0x1234)&&
              std::strcmp(gcet::cet_dispatch::ObserverLastStatus(),"CET-module-absent")==0,
              "cold prepare refusal must identify absent module");
        Check(gcet::cet_dispatch::BindObserver()==0&&
              std::strcmp(gcet::cet_dispatch::ObserverLastStatus(),"bind-no-live-owner-session")==0,
              "cold bind refusal must identify missing session");
        Check(!gcet::cet_dispatch::PrepareObserver(0x1000,0x1234)&&
              gcet::cet_dispatch::BindObserver()==0&&
              !gcet::cet_dispatch::SetObserverDemand(1,false)&&
              !gcet::cet_dispatch::ReleaseObserver(1),
              "absent CET must not publish native attachment");
        Check(gcet::cet_dispatch::CheckLoadedOwner()==gcet::cet_dispatch::OwnerStatus::AbsentModule,"owner probe must not load CET");
        CheckOwnerContract();
        if(argc==1){std::cout<<"Absent-module probe PASS\n";return 0;}
        Check(argc==2||argc==3,"expected exact official ASI or pinned profiler path");
        using namespace gcet::cet_dispatch;
#ifdef GCET_DISPATCH_RESEARCH
        if(argc==3&&(std::wstring(argv[2])==L"cp25-official"||std::wstring(argv[2])==L"cp25-profiler")){
            CheckPrivateTransaction(std::filesystem::path(argv[1]),std::wstring(argv[2])==L"cp25-official"?
                                    ImageKind::Cp25Official:ImageKind::Cp25Profiler);
            return 0;
        }
#endif
        if(argc==3&&(std::wstring(argv[2])==L"cp25-official-live"||std::wstring(argv[2])==L"cp25-profiler-live")){
            const auto expected=std::wstring(argv[2])==L"cp25-official-live"?ImageKind::Cp25Official:ImageKind::Cp25Profiler;
            const std::filesystem::path path(argv[1]);
            File file{CreateFileW(path.c_str(),GENERIC_READ,FILE_SHARE_READ,nullptr,OPEN_EXISTING,0,nullptr)};
            Check(file.value!=INVALID_HANDLE_VALUE,"open exact CP2.5 official ASI");
            Mapping mapping{CreateFileMappingW(file.value,nullptr,PAGE_READONLY|SEC_IMAGE_NO_EXECUTE,0,0,nullptr)};
            Check(mapping.value!=nullptr,"create official non-executable PE mapping");
            View view{MapViewOfFile(mapping.value,FILE_MAP_READ,0,0,0)};
            Check(view.value!=nullptr,"map official ASI");
            ProbeDetail detail;
            const auto admitted=CheckLiveImage(path,view.value,&detail);
            if(admitted!=Identity::ExactImage)
                std::cerr<<"Official discovery identity "<<static_cast<int>(admitted)<<" stage="<<detail.stage
                         <<" rva=0x"<<std::hex<<detail.rva<<" offset=0x"<<detail.offset
                         <<" expected="<<unsigned(detail.expected)<<" actual="<<unsigned(detail.actual)
                         <<" error="<<std::dec<<detail.error<<"\n";
            Check(admitted==Identity::ExactImage&&detail.kind==expected,
                  "exact CP2.5 mapped identity");
            Check(InspectOwnerSnapshot(view.value,detail.kind)==OwnerStatus::NotInitialized,
                  "inert official owner must not be ready");
            Check(CheckImage(path,view.value)==Identity::UnsupportedFile,"offline legacy identity unexpectedly changed");
            Check(CheckLiveImage(path,nullptr)==Identity::LoadedCodeMismatch,"null live image accepted");
            auto foreign=path.parent_path()/L"gcet-discovery-test-foreign.bin";
            {std::ofstream out(foreign,std::ios::binary);out<<"foreign CET";}
            const auto refused=CheckLiveImage(foreign,view.value);
            std::filesystem::remove(foreign);
            Check(refused==Identity::UnsupportedFile,"foreign identity accepted");
            std::cout<<"Exact "<<(expected==ImageKind::Cp25Profiler?"corrected profiler":"official")
                     <<" CP2.5 mapped identity; inert owner and foreign refusal PASS\n";
            return 0;
        }
        const auto expected=argc==3?ImageKind::PinnedProfiler104:ImageKind::Official;
        Check(argc!=3||std::wstring(argv[2])==L"profiler","unknown expected image kind");
        const auto* layout=ImageLayout(expected);
        std::filesystem::path path(argv[1]);
        File file{CreateFileW(path.c_str(),GENERIC_READ,FILE_SHARE_READ,nullptr,OPEN_EXISTING,0,nullptr)};
        Check(file.value!=INVALID_HANDLE_VALUE,"open release ASI");
        Mapping mapping{CreateFileMappingW(file.value,nullptr,PAGE_READONLY|SEC_IMAGE_NO_EXECUTE,0,0,nullptr)};
        Check(mapping.value!=nullptr,"create non-executable PE mapping");
        View view{MapViewOfFile(mapping.value,FILE_MAP_READ,0,0,0)};
        Check(view.value!=nullptr,"map release ASI");
        gcet::cet_dispatch::ProbeDetail detail;
        auto official=CheckImage(path,view.value,&detail);
        if(official!=Identity::ExactImage){
            std::cerr<<"Identity "<<static_cast<int>(official)<<" stage="<<detail.stage
                <<" rva=0x"<<std::hex<<detail.rva<<" offset=0x"<<detail.offset
                <<" expected=0x"<<unsigned(detail.expected)<<" actual=0x"<<unsigned(detail.actual)
                <<" error="<<std::dec<<detail.error<<"\n";
        }
        std::cout<<"PE ImageBase field offset=0x"<<std::hex<<detail.imageBaseOffset
            <<" disk=0x"<<detail.diskImageBase<<" mapped=0x"<<detail.mappedImageBase
            <<" view=0x"<<reinterpret_cast<uintptr_t>(view.value)<<std::dec<<"\n";
        Check(official==Identity::ExactImage&&detail.kind==expected,"mapped CET image identity rejected");
        Check(CheckLiveImage(path,view.value)==Identity::UnsupportedFile,
              "CP2.5 live gate accepted exact legacy CET image");
        Check(gcet::cet_dispatch::InspectOwnerSnapshot(view.value,expected)==gcet::cet_dispatch::OwnerStatus::NotInitialized,
              "uninitialized official image falsely ready");
        Check(CheckImage(path,nullptr)==Identity::LoadedCodeMismatch,"invalid loaded image accepted");
        // Independent scratch copy of the image header and all inspected code.
        // Deliberately do not write to the release mapping or a loaded module.
        std::vector<unsigned char> scratch(layout->imageSize);
        auto* image=static_cast<const unsigned char*>(view.value);
        const auto* dos=reinterpret_cast<const IMAGE_DOS_HEADER*>(image);
        const auto* nt=reinterpret_cast<const IMAGE_NT_HEADERS64*>(image+dos->e_lfanew);
        std::memcpy(scratch.data(),image,nt->OptionalHeader.SizeOfHeaders);
        const auto* sections=IMAGE_FIRST_SECTION(nt);
        for(unsigned i=0;i<nt->FileHeader.NumberOfSections;++i){
            const auto& s=sections[i];
            Check(s.VirtualAddress<=scratch.size()&&s.SizeOfRawData<=scratch.size()-s.VirtualAddress,
                  "mapped section outside image extent");
            if(s.SizeOfRawData)
                std::memcpy(scratch.data()+s.VirtualAddress,image+s.VirtualAddress,s.SizeOfRawData);
        }
        Check(CheckImage(path,scratch.data())==Identity::ExactImage,"scratch identity baseline");
        scratch[0]^=1;
        Check(CheckImage(path,scratch.data())==Identity::LoadedCodeMismatch,"unrelated header change accepted");
        scratch[0]^=1;
        scratch[detail.imageBaseOffset]^=1;
        Check(CheckImage(path,scratch.data())==Identity::LoadedCodeMismatch,"invalid unaligned ImageBase accepted");
        scratch[detail.imageBaseOffset]^=1;
        for(size_t guard:{size_t{layout->sites[0].guard},size_t{layout->sites[1].guard},size_t{layout->clear},size_t{layout->clearUnwind}}){
            scratch[guard]^=1;
            Check(CheckImage(path,scratch.data())==Identity::LoadedCodeMismatch,"changed dispatcher accepted");
            scratch[guard]^=1;
        }
        // Consume real mapped unwind metadata and the selected Clear bytes.
        // No execution or loading of the game module in CI.
        Check(std::memcmp(image+layout->clear,layout->clearStock.data(),5)==0,
              "Clear exact locked span differs");
        const auto* info=image+layout->clearUnwind;
        const size_t end=4+2*((info[2]+1)&~1u);
        uint32_t originalHandler=0;
        if(layout->clearHandler)std::memcpy(&originalHandler,info+end,4);
        Check(originalHandler==layout->clearHandler,"Clear original handler mismatch");
        Check(info[0]==(layout->clearHandler?0x11:0x01),"Clear unwind flags mismatch");
        std::vector<uint8_t> completed;
        Check(BuildCompletedFrameUnwind(std::span<const uint8_t>(info,end+(layout->clearHandler?4:0)),
                  layout->clearHandler?0x1234:0,completed),"actual Clear completed-frame conversion");
        Check(completed[0]==info[0]&&completed[1]==0,"Clear original unwind flags not preserved");
        if(layout->clearHandler){
            uint32_t handler=0;std::memcpy(&handler,completed.data()+end,4);
            Check(handler==0x1234,"Clear handler bridge not installed");
        }
        auto foreign=path.parent_path()/L"gcet-dispatch-test-foreign.bin";
        {std::ofstream out(foreign,std::ios::binary);out<<"not official CET";}
        auto result=CheckImage(foreign,view.value);
        std::filesystem::remove(foreign);
        Check(result==Identity::UnsupportedFile,"foreign binary accepted");
        std::cout<<"CET mapped identity, selected Clear completed unwind, changed guards, foreign file and absent module PASS\n";
        return 0;
    }catch(const std::exception& e){std::cerr<<e.what()<<"\n";return 1;}
}
