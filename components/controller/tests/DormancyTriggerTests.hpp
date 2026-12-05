#pragma once
#include "DormancyTrigger.hpp"

// Invoked by the existing controller native contract (no new CI target).
inline void CheckDormancyTrigger() {
    using gcet::controller::DormancyTrigger;
    using A=gcet::controller::InputActivity;
    using T=gcet::controller::DormancyTransition;
    using M=gcet::controller::MenuState;
    DormancyTrigger d;
    auto neutral=[&](std::uint64_t t) { return d.Observe({A::Neutral,A::Neutral,A::Neutral,A::Neutral},t,M::Gameplay); };
    CHECK(!d.IsDormant());
    CHECK(d.Observe({A::Neutral,A::Unknown,A::Neutral,A::Neutral},0,M::Gameplay)==T::None);
    CHECK(d.Observe({A::Neutral,A::Unknown,A::Neutral,A::Neutral},10000,M::Gameplay)==T::None);
    CHECK(neutral(10000)==T::None);
    CHECK(neutral(14999)==T::None);
    CHECK(neutral(15000)==T::Sleep && d.IsDormant());
    CHECK(neutral(15001)==T::None);
    CHECK(d.Observe({A::Active,A::Neutral,A::Neutral,A::Neutral},15002,M::Gameplay)==T::Wake && !d.IsDormant());
    CHECK(d.Observe({A::Active,A::Neutral,A::Neutral,A::Neutral},25002,M::Gameplay)==T::None);
    CHECK(neutral(25003)==T::None);
    CHECK(d.Observe({A::Neutral,A::Active,A::Neutral,A::Neutral},30002,M::Gameplay)==T::None);
    CHECK(neutral(30003)==T::None);
    CHECK(neutral(35002)==T::None);
    CHECK(neutral(35003)==T::Sleep);
    CHECK(d.Observe({A::Neutral,A::Active,A::Neutral,A::Neutral},35004,M::Gameplay)==T::Wake);
    CHECK(neutral(35005)==T::None);
    CHECK(neutral(40005)==T::Sleep);
    CHECK(d.Observe({A::Unknown,A::Neutral,A::Neutral,A::Neutral},40006,M::Gameplay)==T::Wake && !d.IsDormant());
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
    CHECK(other.Observe({A::Neutral,A::Neutral,A::Neutral,A::Neutral},5002,M::Gameplay)==T::None);
    CHECK(d.IsDormant() && !other.IsDormant()); // separate devices/generations
    CHECK(other.Observe({A::Active,A::Active,A::Neutral,A::Neutral},10002,M::Gameplay)==T::None);
    CHECK(d.IsDormant());

    // Both sticks neutral is insufficient while other input is active.
    DormancyTrigger all;
    const gcet::controller::ControllerActivity idle{A::Neutral,A::Neutral,A::Neutral,A::Neutral};
    const gcet::controller::ControllerActivity button{A::Neutral,A::Neutral,A::Active,A::Neutral};
    const gcet::controller::ControllerActivity trigger{A::Neutral,A::Neutral,A::Neutral,A::Active};
    CHECK(all.Observe(idle,0,M::Gameplay)==T::None);
    CHECK(all.Observe(button,4999,M::Gameplay)==T::None);
    CHECK(all.Observe(button,10000,M::Gameplay)==T::None); // held button
    CHECK(all.Observe(idle,10001,M::Gameplay)==T::None);
    CHECK(all.Observe(idle,15001,M::Gameplay)==T::Sleep);
    CHECK(all.Observe(trigger,15002,M::Gameplay)==T::Wake);
    CHECK(all.Observe(trigger,25002,M::Gameplay)==T::None); // sustained aim/throttle
    CHECK(all.Observe(idle,25003,M::Gameplay)==T::None);
    CHECK(all.Observe(button,30002,M::Gameplay)==T::None); // genuine release/edge
    CHECK(all.Observe(idle,30003,M::Gameplay)==T::None);
    CHECK(all.Observe(idle,35002,M::Gameplay)==T::None);
    CHECK(all.Observe(idle,35003,M::Gameplay)==T::Sleep);
    CHECK(all.Observe(button,35004,M::Gameplay)==T::Wake);
    CHECK(all.Observe(idle,35005,M::Gameplay)==T::None);
    CHECK(all.Observe(idle,40005,M::Gameplay)==T::Sleep);
    CHECK(all.Observe({A::Neutral,A::Neutral,A::Neutral,A::Unknown},40006,M::Gameplay)==T::Wake);
    CHECK(all.Observe({A::Neutral,A::Neutral},50006,M::Gameplay)==T::None);
    CHECK(all.Observe({A::Neutral,A::Neutral},60006,M::Gameplay)==T::None);
    CHECK(!all.IsDormant()); // incomplete samples cannot authorize sleep

    // Menu entry preserves admission, never wakes a dormant neutral pad.
    DormancyTrigger menu;
    CHECK(menu.Observe(idle,0,M::Gameplay)==T::None);
    CHECK(menu.Observe(idle,5000,M::Gameplay)==T::Sleep);
    CHECK(menu.Observe(idle,5001,M::Menu)==T::None && menu.IsDormant());
    CHECK(menu.Observe(idle,60000,M::Menu)==T::None && menu.IsDormant());
    CHECK(menu.Observe(idle,60001,M::Gameplay)==T::None && menu.IsDormant());
    CHECK(menu.Observe(idle,60002,M::Menu)==T::None && menu.IsDormant());
    CHECK(menu.Observe(button,60003,M::Menu)==T::Wake && !menu.IsDormant());
    CHECK(menu.Observe(idle,120000,M::Menu)==T::None && !menu.IsDormant());
    CHECK(menu.Observe(idle,120001,M::Gameplay)==T::None);
    CHECK(menu.Observe(idle,125000,M::Gameplay)==T::None);
    CHECK(menu.Observe(idle,125001,M::Gameplay)==T::Sleep);
    CHECK(menu.Observe(idle,125002,M::Unknown)==T::Wake && !menu.IsDormant());
    CHECK(menu.Observe(idle,200000,M::Unknown)==T::None && !menu.IsDormant());

    // Entering from the counting state cancels its countdown, even at deadline.
    DormancyTrigger awake;
    CHECK(awake.Observe(idle,0,M::Gameplay)==T::None);
    CHECK(awake.Observe(idle,5000,M::Menu)==T::None && !awake.IsDormant());
    CHECK(awake.Observe(idle,50000,M::Menu)==T::None && !awake.IsDormant());
    CHECK(awake.Observe(idle,50001,M::Gameplay)==T::None);
    CHECK(awake.Observe(idle,55000,M::Gameplay)==T::None);
    CHECK(awake.Observe(idle,55001,M::Gameplay)==T::Sleep);
    CHECK(awake.Observe(idle,55002,M::Menu)==T::None && awake.IsDormant());
    CHECK(awake.Observe({A::Neutral,A::Unknown,A::Neutral,A::Neutral},55003,M::Menu)==T::Wake);
    CHECK(awake.Observe(idle,100000,M::Menu)==T::None && !awake.IsDormant());
    CHECK(awake.Observe(idle,100001,M::Gameplay)==T::None);
    CHECK(awake.Observe(idle,105001,M::Gameplay)==T::Sleep);
    CHECK(awake.Observe(idle,105002,M::Menu)==T::None);
    CHECK(awake.Observe(idle,1,M::Menu)==T::Wake && !awake.IsDormant());
}
