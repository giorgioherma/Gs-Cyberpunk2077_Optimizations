#pragma once
#include <cstdint>

namespace gcet::controller {
// Classification belongs to the backend's canonical input sample, not the
// trigger. Unknown includes incomplete, invalid or disconnected samples.
enum class StickActivity : std::uint8_t { Unknown, Neutral, Active };
enum class DormancyTransition : std::uint8_t { None, Sleep, Wake };

// One instance per connected controller generation, both sticks together.
// The owner supplies a coherent sample and monotonic time from existing
// sampling; invalidate on loss of sampling continuity, detach or reset.
// No raw thresholds, event queues, polling, allocation or engine calls.
class DormancyTrigger {
    enum class State : std::uint8_t { Awake, Counting, Dormant };
    State state_{State::Awake};
    std::uint64_t neutralSince_{}, lastSample_{};
    bool sampled_{};
    const std::uint64_t idleMilliseconds_;
public:
    explicit constexpr DormancyTrigger(std::uint64_t idleMilliseconds=5000) noexcept
        : idleMilliseconds_(idleMilliseconds) {}

    [[nodiscard]] constexpr bool IsDormant() const noexcept {
        return state_==State::Dormant;
    }

    // Wake is returned if suppression had been admitted. The consumer owns
    // neutral delivery, state cleanup and forwarding of the full wake sample.
    [[nodiscard]] constexpr DormancyTransition Invalidate() noexcept {
        const bool wasDormant=IsDormant();
        state_=State::Awake;
        neutralSince_=lastSample_=0;
        sampled_=false;
        return wasDormant?DormancyTransition::Wake:DormancyTransition::None;
    }

    [[nodiscard]] constexpr DormancyTransition Observe(StickActivity left, StickActivity right,
                                                       std::uint64_t now) noexcept {
        if ((sampled_ && now<lastSample_) ||
            left!=StickActivity::Neutral || right!=StickActivity::Neutral)
            return Invalidate();
        sampled_=true;
        lastSample_=now;
        if (state_==State::Dormant) return DormancyTransition::None;
        if (state_==State::Awake) {
            neutralSince_=now;
            state_=State::Counting;
        }
        if (now-neutralSince_<idleMilliseconds_) return DormancyTransition::None;
        state_=State::Dormant;
        return DormancyTransition::Sleep;
    }
};
}
