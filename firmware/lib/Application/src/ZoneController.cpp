#include "ZoneController.h"

ZoneController::ZoneController(
    Zone& zone,
    SafetyManager& safetyManager,
    IValveControl& valveControl,
    FlowVerificationConfig flowVerificationConfig
)
    : zone(zone),
      safetyManager(safetyManager),
      valveControl(valveControl),
      flowVerificationConfig(flowVerificationConfig) {
}

LeakHandlingResult ZoneController::handleLeakStatusUpdate(
    LeakStatus status,
    std::uint32_t currentTimeMs
) {
    zone.setLeakStatus(status);

    const SafetyDecision decision =
        safetyManager.evaluateLeakCondition(zone);

    if (decision == SafetyDecision::NoActionRequired) {
        return LeakHandlingResult::NoClosureRequired;
    }

    // Latch the safety condition before attempting closure.
    zone.setState(ZoneState::Lockout);
    cancelFlowVerification();

    const bool closureApplied = valveControl.close();

    if (closureApplied) {
        zone.setValveState(ValveState::Closed);
        startCloseVerification(currentTimeMs, false);

        return LeakHandlingResult::ClosureApplied;
    }

    zone.setActuatorStatus(ActuatorStatus::Fault);

    return LeakHandlingResult::ClosureFailed;
}

OpenRequestResult ZoneController::requestOpen(std::uint32_t currentTimeMs) {
    const SafetyDecision decision =
        safetyManager.evaluateOpenRequest(zone);

    if (decision != SafetyDecision::OpenAllowed) {
        return OpenRequestResult::Rejected;
    }

    cancelFlowVerification();

    if (valveControl.open()) {
        zone.setValveState(ValveState::Open);
        startOpenVerification(currentTimeMs);
        return OpenRequestResult::Opened;
    }

    zone.setActuatorStatus(ActuatorStatus::Fault);

    if (valveControl.close()) {
        zone.setValveState(ValveState::Closed);
        startCloseVerification(currentTimeMs, false);
        return OpenRequestResult::OpeningFailedClosed;
    }

    return OpenRequestResult::OpeningFailedClosureFailed;
}

ResetLockoutResult ZoneController::requestLockoutReset(
    std::uint32_t currentTimeMs
) {
    const SafetyDecision decision =
        safetyManager.evaluateResetRequest(zone);

    if (decision != SafetyDecision::ResetAllowed) {
        return ResetLockoutResult::Rejected;
    }

    cancelFlowVerification();

    if (!valveControl.close()) {
        zone.setActuatorStatus(ActuatorStatus::Fault);

        return ResetLockoutResult::ClosureFailed;
    }

    zone.setValveState(ValveState::Closed);
    zone.setState(ZoneState::SafeClosed);
    startCloseVerification(currentTimeMs, false);

    return ResetLockoutResult::ResetSucceeded;
}

CloseRequestResult ZoneController::requestClose(
    std::uint32_t currentTimeMs
) {
    cancelFlowVerification();

    if (valveControl.close()) {
        zone.setValveState(ValveState::Closed);
        startCloseVerification(currentTimeMs, false);
        return CloseRequestResult::Closed;
    }

    zone.setActuatorStatus(ActuatorStatus::Fault);
    return CloseRequestResult::ClosureFailed;
}

ValveState ZoneController::getValveState() const {
    return zone.getValveState();
}

ZoneState ZoneController::getZoneState() const {
    return zone.getState();
}

LeakStatus ZoneController::getLeakStatus() const {
    return zone.getLeakStatus();
}

ActuatorStatus ZoneController::getActuatorStatus() const {
    return zone.getActuatorStatus();
}

bool ZoneController::isActuatorRecoveryPending() const {
    return actuatorRecoveryPending;
}

ActuatorRecoveryResult ZoneController::requestActuatorRecovery(
    std::uint32_t currentTimeMs
) {
    const SafetyDecision decision =
        safetyManager.evaluateActuatorRecoveryRequest(zone);

    if (decision != SafetyDecision::ActuatorRecoveryAllowed) {
        return ActuatorRecoveryResult::Rejected;
    }

    if (
        !flowVerificationEnabled() ||
        !hasFlowObservation
    ) {
        return ActuatorRecoveryResult::Rejected;
    }

    cancelFlowVerification();
    if (!valveControl.close()) {
        return ActuatorRecoveryResult::Rejected;
    }

    zone.setValveState(ValveState::Closed);
    startCloseVerification(currentTimeMs, true);

    return ActuatorRecoveryResult::RecoveryAccepted;
}

FlowVerificationOutcome ZoneController::observeFlowSample(
    std::uint32_t pulseCount,
    std::uint32_t currentTimeMs
) {
    hasFlowObservation = true;
    latestSampleShowsFlow =
        flowVerificationConfig.minimumPulses > 0 &&
        pulseCount >= flowVerificationConfig.minimumPulses;

    if (pendingFlowVerification == PendingFlowVerification::None) {
        return FlowVerificationOutcome::None;
    }

    if (discardNextFlowSample) {
        discardNextFlowSample = false;
    } else if (pendingFlowVerification == PendingFlowVerification::Opening) {
        const std::uint32_t remainingPulses =
            flowVerificationConfig.minimumPulses - observedPulses;
        observedPulses += pulseCount >= remainingPulses
            ? remainingPulses
            : pulseCount;

        if (observedPulses >= flowVerificationConfig.minimumPulses) {
            return completeVerification(
                ValveState::Open,
                FlowVerificationOutcome::OpenVerified
            );
        }
    } else if (pulseCount == 0) {
        if (
            consecutiveNoFlowSamples <
            flowVerificationConfig.noFlowSamplesToConfirmClosed
        ) {
            ++consecutiveNoFlowSamples;
        }
        if (
            consecutiveNoFlowSamples >=
            flowVerificationConfig.noFlowSamplesToConfirmClosed
        ) {
            return completeVerification(
                ValveState::Closed,
                FlowVerificationOutcome::ClosedVerified
            );
        }
    } else {
        consecutiveNoFlowSamples = 0;
    }

    if (
        static_cast<std::uint32_t>(
            currentTimeMs - verificationStartedAtMs
        ) >= flowVerificationConfig.windowMs
    ) {
        const bool opening =
            pendingFlowVerification == PendingFlowVerification::Opening;
        cancelFlowVerification();
        // Real flow after the whole window means the valve did not close.
        if (!opening && latestSampleShowsFlow) {
            zone.setActuatorStatus(ActuatorStatus::Fault);
        }
        return opening
            ? FlowVerificationOutcome::OpenInconclusive
            : FlowVerificationOutcome::CloseInconclusive;
    }

    return FlowVerificationOutcome::None;
}

bool ZoneController::flowVerificationEnabled() const {
    return flowVerificationConfig.windowMs > 0 &&
        flowVerificationConfig.minimumPulses > 0 &&
        flowVerificationConfig.noFlowSamplesToConfirmClosed > 0;
}

void ZoneController::cancelFlowVerification() {
    pendingFlowVerification = PendingFlowVerification::None;
    observedPulses = 0;
    consecutiveNoFlowSamples = 0;
    discardNextFlowSample = false;
    actuatorRecoveryPending = false;
}

void ZoneController::startOpenVerification(
    std::uint32_t currentTimeMs
) {
    if (!flowVerificationEnabled()) {
        return;
    }

    pendingFlowVerification = PendingFlowVerification::Opening;
    verificationStartedAtMs = currentTimeMs;
    observedPulses = 0;
    consecutiveNoFlowSamples = 0;
    discardNextFlowSample = true;
}

bool ZoneController::startCloseVerification(
    std::uint32_t currentTimeMs,
    bool recoveringActuator
) {
    if (
        !flowVerificationEnabled() ||
        !hasFlowObservation ||
        (!latestSampleShowsFlow && !recoveringActuator)
    ) {
        return false;
    }

    pendingFlowVerification = PendingFlowVerification::Closing;
    verificationStartedAtMs = currentTimeMs;
    observedPulses = 0;
    consecutiveNoFlowSamples = 0;
    discardNextFlowSample = true;
    actuatorRecoveryPending = recoveringActuator;
    return true;
}

FlowVerificationOutcome ZoneController::completeVerification(
    ValveState verifiedState,
    FlowVerificationOutcome outcome
) {
    const bool recoveryVerified =
        actuatorRecoveryPending && verifiedState == ValveState::Closed;

    if (zone.getValveState() != verifiedState) {
        zone.setValveState(verifiedState);
    }
    if (recoveryVerified) {
        zone.setActuatorStatus(ActuatorStatus::Healthy);
    }

    cancelFlowVerification();
    return outcome;
}