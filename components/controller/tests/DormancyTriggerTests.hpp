#pragma once
#include "DormancyTrigger.hpp"

// Invoked by the existing controller native contract (no new CI target).
inline void CheckDormancyTrigger() {
    using gcet::controller::DormancyTrigger;
    using A=gcet::controller::StickActivity;
    using T=gcet::controller::DormancyTransition;
    DormancyTrigger d;
    auto neutral=[&](std::uint64_t t) { return d.Observe(A::Neutral,A::Neutral,t); };
    CHECK(!d.IsDormant());
    CHECK(d.Observe(A::Neutral,A::Unknown,0)==T::None);
    CHECK(d.Observe(A::Neutral,A::Unknown,10000)==T::None);
    CHECK(neutral(10000)==T::None);
    CHECK(neutral(14999)==T::None);
    CHECK(neutral(15000)==T::Sleep && d.IsDormant());
    CHECK(neutral(15001)==T::None);
    CHECK(d.Observe(A::Active,A::Neutral,15002)==T::Wake && !d.IsDormant());
    CHECK(d.Observe(A::Active,A::Neutral,25002)==T::None);
    CHECK(neutral(25003)==T::None);
    CHECK(d.Observe(A::Neutral,A::Active,30002)==T::None);
    CHECK(neutral(30003)==T::None);
    CHECK(neutral(35002)==T::None);
    CHECK(neutral(35003)==T::Sleep);
    CHECK(d.Observe(A::Neutral,A::Active,35004)==T::Wake);
    CHECK(neutral(35005)==T::None);
    CHECK(neutral(40005)==T::Sleep);
    CHECK(d.Observe(A::Unknown,A::Neutral,40006)==T::Wake && !d.IsDormant());
    CHECK(neutral(40007)==T::None);
    CHECK(neutral(45007)==T::Sleep);
    CHECK(d.Invalidate()==T::Wake && !d.IsDormant());
    CHECK(d.Invalidate()==T::None);
    CHECK(neutral(50000)==T::None);
    CHECK(neutral(55000)==T::Sleep);
    CHECK(neutral(1)==T::Wake && !d.IsDormant()); // clock discontinuity
    CHECK(neutral(2)==T::None);
    CHECK(neutral(5001)==T::None);
    CHECK(neutral(5002)==T::Sleep);
    DormancyTrigger other;
    CHECK(other.Observe(A::Neutral,A::Neutral,5002)==T::None);
    CHECK(d.IsDormant() && !other.IsDormant()); // separate devices/generations
    CHECK(other.Observe(A::Active,A::Active,10002)==T::None);
    CHECK(d.IsDormant());
}
