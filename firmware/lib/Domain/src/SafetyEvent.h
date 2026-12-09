#pragma once

#include "ZoneId.h"

enum class SafetyEventType {
    LeakDetected,
    LeakCleared,
    LockoutEntered,
    LockoutResetAccepted,
    LockoutResetRejected
};

struct SafetyEvent {
    ZoneId zoneId;
    SafetyEventType type;
};