# pragma once

#include "SafetyDecision.h"
#include "Zone.h"

class SafetyManager {
    public:
        explicit SafetyManager();

        SafetyDecision evaluateLeakCondition(const Zone& zone) const;

        SafetyDecision evaluateResetRequest(const Zone& zone) const;

        SafetyDecision evaluateOpenRequest(const Zone& zone) const;

        SafetyDecision evaluateActuatorRecoveryRequest(const Zone& zone) const;
};

