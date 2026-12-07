#pragma once
#include "DormancyTrigger.hpp"

inline void CheckDormancyTrigger() {
    using namespace gcet::controller;
    using A=InputActivity;using T=DormancyTransition;
    const ControllerActivity idle{A::Neutral,A::Neutral,A::Neutral,A::Neutral};
    const ControllerActivity left{A::Active,A::Neutral,A::Neutral,A::Neutral};
    const ControllerActivity right{A::Neutral,A::Active,A::Neutral,A::Neutral};
    const ControllerActivity button{A::Neutral,A::Neutral,A::Active,A::Neutral};
    const ControllerActivity trigger{A::Neutral,A::Neutral,A::Neutral,A::Active};
    DormancyTrigger d;
    CHECK(!d.IsDormant());
    CHECK(d.Observe({},0)==T::None);
    CHECK(d.Observe(idle,1000)==T::None);
    CHECK(d.Observe(idle,8999)==T::None);
    CHECK(d.Observe(idle,9000)==T::Sleep && d.IsDormant());
    CHECK(d.Observe(idle,9001)==T::None);
    CHECK(d.Observe(left,9002)==T::Wake && !d.IsDormant());
    CHECK(d.Observe(idle,10000)==T::None);
    CHECK(d.Observe(right,17999)==T::None);
    CHECK(d.Observe(idle,18000)==T::None);
    CHECK(d.Observe(button,25999)==T::None);
    CHECK(d.Observe(button,40000)==T::None);
    CHECK(d.Observe(idle,40001)==T::None);
    CHECK(d.Observe(trigger,48000)==T::None);
    CHECK(d.Observe(idle,48001)==T::None);
    CHECK(d.Observe(idle,56001)==T::Sleep);
    CHECK(d.Observe(trigger,56002)==T::Wake);
    CHECK(d.Observe(idle,56003)==T::None);
    CHECK(d.Observe(idle,64003)==T::Sleep);
    CHECK(d.Observe({},64004)==T::Wake);
    CHECK(d.Observe(idle,64005)==T::None);
    CHECK(d.Observe(idle,72005)==T::Sleep);
    CHECK(d.Observe(idle,1)==T::Wake);
    CHECK(d.Observe(idle,2)==T::None);
    CHECK(d.Observe(idle,8002)==T::Sleep);
    CHECK(d.Invalidate()==T::Wake);
    CHECK(d.Invalidate()==T::None);
}
