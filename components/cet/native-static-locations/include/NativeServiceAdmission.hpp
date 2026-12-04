#pragma once
#include <array>
#include <cstddef>
#include <cstdint>
#include <limits>

namespace gcet::admission {
// Segment-relative offsets match the exact CP2.5 RED4ext map, not image RVAs.
enum class Segment : size_t { Text, Rdata, Data };
struct Section { uintptr_t base=0; size_t size=0; };
using Sections=std::array<Section,3>;
struct Requirement { uint32_t hash; Segment segment; uint32_t offset; const char* name; };

template<size_t N,class Resolve,class ValidAddress,class OnFailure>
bool Check(const std::array<Requirement,N>& required,const Sections& sections,
           Resolve&& resolve,ValidAddress&& valid,OnFailure&& failure) {
    for(const auto& item:required){
        const auto section=sections[static_cast<size_t>(item.segment)];
        if(!section.base||item.offset>=section.size||
           item.offset>(std::numeric_limits<uintptr_t>::max)()-section.base){
            failure(item,0,0);return false;
        }
        const auto expected=section.base+item.offset;
        const auto actual=resolve(item.hash);
        if(!actual||actual!=expected||!valid(actual,item.segment)){
            failure(item,expected,actual);return false;
        }
    }
    return true;
}
}
