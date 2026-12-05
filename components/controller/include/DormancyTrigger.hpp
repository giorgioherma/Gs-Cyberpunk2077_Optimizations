#pragma once
#include <cstdint>

namespace gcet::controller {
// Classification belongs to the backend's canonical input sample, not the
// trigger. Unknown includes incomplete, invalid or disconnected samples.
enum class InputActivity : std::uint8_t { Unknown, Neutral, Active };
enum class DormancyTransition : std::uint8_t { None, Sleep, Wake };
// Supplied by the owner from a verified existing native menu-state signal.
enum class MenuState : std::uint8_t { Unknown, Gameplay, Menu };

// A coherent sample, classified by the native backend. Any genuine button
// edge (including release), held button or meaningful trigger activity is
// Active. Noise is Neutral only when established by that backend.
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

    [[nodiscard]] constexpr DormancyTransition Observe(const ControllerActivity& activity,
                                                       std::uint64_t now, MenuState menu) noexcept {
        if ((sampled_ && now<lastSample_) || !activity.AllNeutral() ||
            (menu!=MenuState::Gameplay && menu!=MenuState::Menu))
            return Invalidate();
        sampled_=true;
        lastSample_=now;
        if (state_==State::Dormant) return DormancyTransition::None;
        // A menu does not wake a dormant pad. An already-awake pad (or one
        // woken by genuine input) stays awake; exit starts a fresh idle timer.
        if (menu==MenuState::Menu) {
            state_=State::Awake;
            neutralSince_=0;
            return DormancyTransition::None;
        }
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
