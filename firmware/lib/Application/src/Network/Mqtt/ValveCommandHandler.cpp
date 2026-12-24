#include "Network/Mqtt/ValveCommandHandler.h"

#include <cstring>

ValveCommandHandler::ValveCommandHandler(
    const char* deviceId,
    const char* zone1HardwareId,
    ZoneController& zone1Controller
)
    : deviceId(deviceId),
      zone1HardwareId(zone1HardwareId),
      zone1Controller(zone1Controller) {
}

ValveCommandResult ValveCommandHandler::handle(
    const char* requestedDeviceId,
    const char* zoneHardwareId,
    const char* targetState,
    std::uint32_t currentTimeMs
) {
    if (requestedDeviceId == nullptr ||
        std::strcmp(requestedDeviceId, deviceId) != 0) {
        return {
            false,
            "Device ID does not match"
        };
    }

    if (zoneHardwareId == nullptr || targetState == nullptr) {
        return {
            false,
            "Command is missing a zone or target state"
        };
    }

    if (std::strcmp(zoneHardwareId, zone1HardwareId) != 0) {
        return {false, "Unknown zone"};
    }
    ZoneController* controller = &zone1Controller;

    if (std::strcmp(targetState, "Open") == 0) {
        const OpenRequestResult result =
            controller->requestOpen(currentTimeMs);
        return {
            result == OpenRequestResult::Opened,
            result == OpenRequestResult::Opened
                ? nullptr
                : "Valve open request was rejected or failed"
        };
    }

    if (std::strcmp(targetState, "Closed") == 0) {
        const CloseRequestResult result =
            controller->requestClose(currentTimeMs);
        return {
            result == CloseRequestResult::Closed,
            result == CloseRequestResult::Closed
                ? nullptr
                : "Valve close request failed"
        };
    }

    return {
        false,
        "Unsupported target state"
    };
}

ValveCommandResult ValveCommandHandler::handleSafetyCommand(
    const char* requestedDeviceId,
    const char* zoneHardwareId,
    const char* commandType,
    std::uint32_t currentTimeMs
) {
    if (requestedDeviceId == nullptr ||
        std::strcmp(requestedDeviceId, deviceId) != 0) {
        return {false, "Device ID does not match"};
    }
    if (zoneHardwareId == nullptr || commandType == nullptr) {
        return {false, "Command is missing a zone or type"};
    }
    if (std::strcmp(zoneHardwareId, zone1HardwareId) != 0) {
        return {false, "Unknown zone"};
    }

    if (std::strcmp(commandType, "ResetLockout") == 0) {
        if (zone1Controller.getZoneState() != ZoneState::Lockout) {
            return {false, "Zone is not locked out"};
        }
        if (zone1Controller.getLeakStatus() != LeakStatus::Dry) {
            return {false, "Leak sensor is not dry"};
        }
        const bool reset =
            zone1Controller.requestLockoutReset(currentTimeMs) ==
            ResetLockoutResult::ResetSucceeded;
        return {reset, reset ? nullptr : "Valve closure failed"};
    }

    if (std::strcmp(commandType, "RecoverActuator") == 0) {
        if (zone1Controller.getActuatorStatus() != ActuatorStatus::Fault) {
            return {false, "Valve has no fault to recover from"};
        }
        const bool accepted =
            zone1Controller.requestActuatorRecovery(currentTimeMs) ==
            ActuatorRecoveryResult::RecoveryAccepted;
        return {
            accepted,
            accepted ? nullptr : "Flow readings are not available"
        };
    }

    return {false, "Unsupported command type"};
}
