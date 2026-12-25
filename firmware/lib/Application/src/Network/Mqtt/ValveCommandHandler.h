#pragma once

#include <cstdint>

#include "ZoneController.h"

struct ValveCommandResult {
    bool succeeded;
    const char* reason;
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

    // Handles "ResetLockout" and "RecoverActuator"; neither opens the valve.
    ValveCommandResult handleSafetyCommand(
        const char* deviceId,
        const char* zoneHardwareId,
        const char* commandType,
        std::uint32_t currentTimeMs = 0
    );

private:
    const char* deviceId;
    const char* zone1HardwareId;
    ZoneController& zone1Controller;
};
