#include "SafetyManager.h"


SafetyManager::SafetyManager() = default;

SafetyDecision SafetyManager::evaluateLeakCondition(
    const Zone& zone
) const {
    switch (zone.getLeakStatus()) {
        case LeakStatus::Dry:
            return SafetyDecision::NoActionRequired;

        case LeakStatus::Wet:
        case LeakStatus::Unknown:
        case LeakStatus::Fault:
            return SafetyDecision::CloseValve;
    }

    return SafetyDecision::CloseValve;
}

SafetyDecision SafetyManager::evaluateResetRequest(
    const Zone& zone
) const {
    if (zone.getState() != ZoneState::Lockout) {
        return SafetyDecision::ResetRejected;
    }

    if (zone.getLeakStatus() != LeakStatus::Dry) {
        return SafetyDecision::ResetRejected;
    }

    return SafetyDecision::ResetAllowed;
}

SafetyDecision SafetyManager::evaluateOpenRequest(
    const Zone& zone
) const {
    const ZoneState state = zone.getState();
    const ActuatorStatus actuatorStatus = zone.getActuatorStatus();

    if (state != ZoneState::Normal &&
        state != ZoneState::SafeClosed) {
        return SafetyDecision::OpenRejected;
    }

    if (actuatorStatus != ActuatorStatus::Healthy) {
        return SafetyDecision::OpenRejected;
    }

    if (zone.getLeakStatus() != LeakStatus::Dry) {
        return SafetyDecision::OpenRejected;
    }

    return SafetyDecision::OpenAllowed;
}

// Actuator recovery request
// Recovery is independent of the zone state and the leak status.
//  The only requirement is that the actuator is faulty.
SafetyDecision SafetyManager::evaluateActuatorRecoveryRequest(
    const Zone& zone
) const {

    if (zone.getActuatorStatus() != ActuatorStatus::Fault) {
        return SafetyDecision::ActuatorRecoveryRejected;
    }


    

    return SafetyDecision::ActuatorRecoveryAllowed;
}

