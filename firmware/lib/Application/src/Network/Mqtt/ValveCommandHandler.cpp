#include "Network/Mqtt/ValveCommandHandler.h"

#include <cstring>

ValveCommandHandler::ValveCommandHandler(
    const char* deviceId,
    const char* zone1HardwareId,
    ZoneController& zone1Controller,
    const char* zone2HardwareId,
    ZoneController& zone2Controller
)
    : deviceId(deviceId),
      zone1HardwareId(zone1HardwareId),
      zone1Controller(zone1Controller),
      zone2HardwareId(zone2HardwareId),
      zone2Controller(zone2Controller) {
}

ValveCommandResult ValveCommandHandler::handle(
    const char* requestedDeviceId,
    const char* zoneHardwareId,
    const char* targetState
) {
    if (requestedDeviceId == nullptr ||
        std::strcmp(requestedDeviceId, deviceId) != 0) {
        return {
            false,
            "Device ID does not match",
            ValveState::Closed,
            false
        };
    }

    if (zoneHardwareId == nullptr || targetState == nullptr) {
        return {
            false,
            "Command is missing a zone or target state",
            ValveState::Closed,
            false
        };
    }

    ZoneController* controller = nullptr;

    if (std::strcmp(zoneHardwareId, zone1HardwareId) == 0) {
        controller = &zone1Controller;
    } else if (std::strcmp(zoneHardwareId, zone2HardwareId) == 0) {
        controller = &zone2Controller;
    } else {
        return {false, "Unknown zone", ValveState::Closed, false};
    }

    if (std::strcmp(targetState, "Open") == 0) {
        const OpenRequestResult result = controller->requestOpen();
        return {
            result == OpenRequestResult::Opened,
            result == OpenRequestResult::Opened
                ? nullptr
                : "Valve open request was rejected or failed",
            controller->getValveState(),
            true
        };
    }

    if (std::strcmp(targetState, "Closed") == 0) {
        const CloseRequestResult result = controller->requestClose();
        return {
            result == CloseRequestResult::Closed,
            result == CloseRequestResult::Closed
                ? nullptr
                : "Valve close request failed",
            controller->getValveState(),
            true
        };
    }

    return {
        false,
        "Unsupported target state",
        controller->getValveState(),
        true
    };
}
