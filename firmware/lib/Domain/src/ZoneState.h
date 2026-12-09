#pragma once

enum class ZoneState {
    Normal,
    LeakDetected,
    Closing,
    Lockout,
    SafeClosed
};

