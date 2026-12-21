#pragma once

#include "ValveState.h"
#include "Network/Mqtt/EspMqttClientAdapter.h"

class MqttDeviceReporter {
public:
    MqttDeviceReporter(
        EspMqttClientAdapter& mqttClient,
        const char* deviceId
    );

    bool publishAvailability(bool online);
    bool publishTelemetry(
        const char* zoneId,
        double flowRateLitersPerMinute,
        double totalVolumeLiters
    );
    bool publishValveState(const char* zoneId, ValveState state);
    bool publishLeakDetected(
        const char* zoneId,
        const char* source,
        const char* severity
    );
    bool publishLeakCleared(const char* zoneId);
    bool publishCommandAcknowledgment(
        const char* commandId,
        const char* status,
        const char* reason
    );

private:
    bool publish(const char* messageType, const char* payload);
    bool publishLeakEvent(
        const char* zoneId,
        const char* eventType,
        const char* source,
        const char* severity
    );

    EspMqttClientAdapter& mqttClient;
    const char* deviceId;
};
