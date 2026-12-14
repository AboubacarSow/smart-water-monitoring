#pragma once

#include "Network/Mqtt/MqttConnectionManager.h"
#include "Network/WiFiConnectionManager.h"

class ConnectionStateLogger {
public:
    void update(
        WiFiConnectionState wifiState,
        MqttConnectionState mqttState
    );

private:
    WiFiConnectionState lastWiFiState =
        WiFiConnectionState::NotStarted;
    MqttConnectionState lastMqttState =
        MqttConnectionState::WaitingForWiFi;
};
