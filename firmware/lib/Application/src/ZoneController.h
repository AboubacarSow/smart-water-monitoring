#pragma once

#include "Zone.h"
#include "SafetyManager.h"
#include "IValveControl.h"
#include "LeakHandlingResult.h"
#include "OpenRequestResult.h"
#include "ResetLockoutResult.h"
#include "ActuatorRecoveryResult.h"

class ZoneController {
public:
    ZoneController(
        Zone& zone,
        SafetyManager& safetyManager,
        IValveControl& valveControl
    );

    LeakHandlingResult handleLeakStatusUpdate(LeakStatus status);
    OpenRequestResult requestOpen();
    ResetLockoutResult requestLockoutReset();
    ActuatorRecoveryResult requestActuatorRecovery();

private:
    Zone& zone;
    SafetyManager& safetyManager;
    IValveControl& valveControl;
};