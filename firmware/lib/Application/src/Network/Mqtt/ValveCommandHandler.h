#pragma once

#include "ZoneController.h"

struct ValveCommandResult {
    bool succeeded;
    const char* reason;
    ValveState reportedState;
    bool hasReportedState;
};

class ValveCommandHandler {
public:
    ValveCommandHandler(
        const char* deviceId,
        const char* zone1HardwareId,
        ZoneController& zone1Controller,
        const char* zone2HardwareId,
        ZoneController& zone2Controller
    );

    ValveCommandResult handle(
        const char* deviceId,
        const char* zoneHardwareId,
        const char* targetState
    );

private:
    const char* deviceId;
    const char* zone1HardwareId;
    ZoneController& zone1Controller;
    const char* zone2HardwareId;
    ZoneController& zone2Controller;
};
