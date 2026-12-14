#include "ZoneController.h"

ZoneController::ZoneController(
    Zone& zone,
    SafetyManager& safetyManager,
    IValveControl& valveControl
)
    : zone(zone),
      safetyManager(safetyManager),
      valveControl(valveControl) {
}

LeakHandlingResult ZoneController::handleLeakStatusUpdate(
    LeakStatus status
) {
    zone.setLeakStatus(status);

    const SafetyDecision decision =
        safetyManager.evaluateLeakCondition(zone);

    if (decision == SafetyDecision::NoActionRequired) {
        return LeakHandlingResult::NoClosureRequired;
    }

    // Latch the safety condition before attempting closure.
    zone.setState(ZoneState::Lockout);

    const bool closureApplied = valveControl.close();

    if (closureApplied) {
        zone.setValveState(ValveState::Closed);

        return LeakHandlingResult::ClosureApplied;
    }

    zone.setActuatorStatus(ActuatorStatus::Fault);

    return LeakHandlingResult::ClosureFailed;
}

OpenRequestResult ZoneController::requestOpen() {
    const SafetyDecision decision =
        safetyManager.evaluateOpenRequest(zone);

    if (decision != SafetyDecision::OpenAllowed) {
        return OpenRequestResult::Rejected;
    }

    if (valveControl.open()) {
        zone.setValveState(ValveState::Open);
        return OpenRequestResult::Opened;
    }

    zone.setActuatorStatus(ActuatorStatus::Fault);

    if (valveControl.close()) {
        zone.setValveState(ValveState::Closed);
        return OpenRequestResult::OpeningFailedClosed;
    }

    return OpenRequestResult::OpeningFailedClosureFailed;
}

ResetLockoutResult ZoneController::requestLockoutReset() {
    const SafetyDecision decision =
        safetyManager.evaluateResetRequest(zone);

    if (decision != SafetyDecision::ResetAllowed) {
        return ResetLockoutResult::Rejected;
    }

    if (!valveControl.close()) {
        zone.setActuatorStatus(ActuatorStatus::Fault);

        return ResetLockoutResult::ClosureFailed;
    }

    zone.setValveState(ValveState::Closed);
    zone.setState(ZoneState::SafeClosed);

    return ResetLockoutResult::ResetSucceeded;
}
CloseRequestResult ZoneController::requestClose() {
    if (valveControl.close()) {
        zone.setValveState(ValveState::Closed);
        return CloseRequestResult::Closed;
    }

    zone.setActuatorStatus(ActuatorStatus::Fault);
    return CloseRequestResult::ClosureFailed;
}

ValveState ZoneController::getValveState() const {
    return zone.getValveState();
}

ActuatorRecoveryResult ZoneController::requestActuatorRecovery() {
    const SafetyDecision decision =
        safetyManager.evaluateActuatorRecoveryRequest(zone);
    
    if (decision != SafetyDecision::ActuatorRecoveryAllowed) {
        return ActuatorRecoveryResult::Rejected;
    }

    zone.setActuatorStatus(ActuatorStatus::Healthy);

    return ActuatorRecoveryResult::RecoveryAccepted;
}