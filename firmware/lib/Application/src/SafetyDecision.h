#pragma once

enum class SafetyDecision {
    NoActionRequired,
    CloseValve,
    ResetAllowed,
    ResetRejected,
    OpenAllowed,
    OpenRejected,
    ActuatorRecoveryAllowed,
    ActuatorRecoveryRejected
    
};