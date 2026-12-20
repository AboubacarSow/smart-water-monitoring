#pragma once

#include <cstdint>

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
        ZoneController& zone1Controller
    );

    ValveCommandResult handle(
        const char* deviceId,
        const char* zoneHardwareId,
        const char* targetState,
        std::uint32_t currentTimeMs = 0
    );

private:
    const char* deviceId;
    const char* zone1HardwareId;
    ZoneController& zone1Controller;
};
