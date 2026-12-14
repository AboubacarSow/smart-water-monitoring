#pragma once

#include <cstdint>

#include "IMqttClient.h"
#include "Network/IWiFiConnection.h"

enum class MqttConnectionState {
    WaitingForWiFi,
    Connecting,
    Connected,
    Disconnected
};

class MqttConnectionManager {
public:
    explicit MqttConnectionManager(
        IMqttClient& client,
        const IWiFiConnection& wifi,
        std::uint32_t retryIntervalMs = 5000
    );

    void update(std::uint32_t currentTimeMs);

    MqttConnectionState getState() const;

private:
    IMqttClient& client;
    const IWiFiConnection& wifi;

    const std::uint32_t retryIntervalMs;

    std::uint32_t lastAttemptMs = 0;

    MqttConnectionState state =
        MqttConnectionState::WaitingForWiFi;

    bool hasAttemptedConnection = false;
};