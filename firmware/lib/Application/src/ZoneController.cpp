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