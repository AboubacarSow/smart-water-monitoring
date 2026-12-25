#pragma once

#include <cstdint>

#include "Zone.h"
#include "SafetyManager.h"
#include "IValveControl.h"
#include "LeakHandlingResult.h"
#include "OpenRequestResult.h"
#include "ResetLockoutResult.h"
#include "ActuatorRecoveryResult.h"
#include "CloseRequestResult.h"

struct FlowVerificationConfig {
    std::uint32_t windowMs;
    std::uint16_t minimumPulses;
    std::uint8_t noFlowSamplesToConfirmClosed;
};

enum class FlowVerificationOutcome {
    None,
    OpenVerified,
    ClosedVerified,
    OpenInconclusive,
    CloseInconclusive
};

class ZoneController {
public:
    ZoneController(
        Zone& zone,
        SafetyManager& safetyManager,
        IValveControl& valveControl,
        FlowVerificationConfig flowVerificationConfig = {0, 0, 0}
    );

    LeakHandlingResult handleLeakStatusUpdate(
        LeakStatus status,
        std::uint32_t currentTimeMs = 0
    );
    OpenRequestResult requestOpen(std::uint32_t currentTimeMs = 0);
    ResetLockoutResult requestLockoutReset(std::uint32_t currentTimeMs = 0);
    ActuatorRecoveryResult requestActuatorRecovery(
        std::uint32_t currentTimeMs = 0
    );
    CloseRequestResult requestClose(std::uint32_t currentTimeMs = 0);
    ValveState getValveState() const;
    ZoneState getZoneState() const;
    LeakStatus getLeakStatus() const;
    ActuatorStatus getActuatorStatus() const;
    bool isActuatorRecoveryPending() const;
    FlowVerificationOutcome observeFlowSample(
        std::uint32_t pulseCount,
        std::uint32_t currentTimeMs
    );

private:
    enum class PendingFlowVerification {
        None,
        Opening,
        Closing
    };

    Zone& zone;
    SafetyManager& safetyManager;
    IValveControl& valveControl;
    FlowVerificationConfig flowVerificationConfig;
    PendingFlowVerification pendingFlowVerification =
        PendingFlowVerification::None;
    std::uint32_t verificationStartedAtMs = 0;
    std::uint32_t observedPulses = 0;
    std::uint8_t consecutiveNoFlowSamples = 0;
    bool discardNextFlowSample = false;
    bool hasFlowObservation = false;
    bool latestSampleShowsFlow = false;
    bool actuatorRecoveryPending = false;

    bool flowVerificationEnabled() const;
    void cancelFlowVerification();
    void startOpenVerification(std::uint32_t currentTimeMs);
    bool startCloseVerification(
        std::uint32_t currentTimeMs,
        bool recoveringActuator
    );
    FlowVerificationOutcome completeVerification(
        ValveState verifiedState,
        FlowVerificationOutcome outcome
    );
};