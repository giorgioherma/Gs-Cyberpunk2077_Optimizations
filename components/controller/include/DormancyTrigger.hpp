#pragma once
#include <cstdint>

namespace gcet::controller {
enum class InputActivity : std::uint8_t { Unknown, Neutral, Active };
enum class DormancyTransition : std::uint8_t { None, Sleep, Wake };

struct ControllerActivity {
    InputActivity leftStick{InputActivity::Unknown};
    InputActivity rightStick{InputActivity::Unknown};
    InputActivity buttons{InputActivity::Unknown};
    InputActivity triggers{InputActivity::Unknown};
    [[nodiscard]] constexpr bool AllNeutral() const noexcept {
        return leftStick==InputActivity::Neutral && rightStick==InputActivity::Neutral &&
               buttons==InputActivity::Neutral && triggers==InputActivity::Neutral;
    }
};

// Awake (with an optional running inactivity timer) or dormant.
// Complete, continuous samples only; no external context, polling or queue.
class DormancyTrigger {
    bool dormant_{}, counting_{};
    std::uint64_t neutralSince_{}, lastSample_{};
public:
    static constexpr std::uint64_t IdleMilliseconds=8000;
    [[nodiscard]] constexpr bool IsDormant() const noexcept { return dormant_; }

    [[nodiscard]] constexpr DormancyTransition Invalidate() noexcept {
        const bool wasDormant=dormant_;
        dormant_=counting_=false;
        neutralSince_=lastSample_=0;
        return wasDormant?DormancyTransition::Wake:DormancyTransition::None;
    }

    [[nodiscard]] constexpr DormancyTransition Observe(const ControllerActivity& activity,
                                                       std::uint64_t now) noexcept {
        if (!activity.AllNeutral() || ((counting_ || dormant_) && now<lastSample_))
            return Invalidate();
        lastSample_=now;
        if (dormant_) return DormancyTransition::None;
        if (!counting_) {counting_=true;neutralSince_=now;}
        if (now-neutralSince_<IdleMilliseconds) return DormancyTransition::None;
        dormant_=true;counting_=false;
        return DormancyTransition::Sleep;
    }
};
}
