#include "MqttConnectionManager.h"

MqttConnectionManager::MqttConnectionManager(
    IMqttClient& client,
    const IWiFiConnection& wifi,
    std::uint32_t retryIntervalMs
)
    : client(client),
      wifi(wifi),
      retryIntervalMs(retryIntervalMs) {
}

void MqttConnectionManager::update(
    std::uint32_t currentTimeMs
) {
    if (!wifi.isConnected()) {
        if (client.isConnected()) {
            client.disconnect();
        }

        state = MqttConnectionState::WaitingForWiFi;
        hasAttemptedConnection = false;
        return;
    }

    if (client.isConnected()) {
        state = MqttConnectionState::Connected;
        return;
    }

    state = MqttConnectionState::Disconnected;

    if (
        hasAttemptedConnection &&
        static_cast<std::uint32_t>(
            currentTimeMs - lastAttemptMs
        ) < retryIntervalMs
    ) {
        return;
    }

    client.connect();

    lastAttemptMs = currentTimeMs;
    hasAttemptedConnection = true;

    state = MqttConnectionState::Connecting;
}

MqttConnectionState MqttConnectionManager::getState() const {
    return state;
}