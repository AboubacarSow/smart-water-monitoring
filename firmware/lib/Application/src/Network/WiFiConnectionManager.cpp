#include "WiFiConnectionManager.h"

WiFiConnectionManager::WiFiConnectionManager(
    IWiFiConnection& connection,
    std::uint32_t retryIntervalMs
)
    : connection(connection),
      retryIntervalMs(retryIntervalMs) {
}

void WiFiConnectionManager::start(
    const char* ssid,
    const char* password,
    std::uint32_t currentTimeMs
) {
    if (started) {
        return;
    }

    this->ssid = ssid;
    this->password = password;

    connection.begin(this->ssid, this->password);

    lastAttemptMs = currentTimeMs;
    state = WiFiConnectionState::Connecting;
    started = true;
}

void WiFiConnectionManager::update(
    std::uint32_t currentTimeMs
) {
    if (!started) {
        return;
    }

    if (connection.isConnected()) {
        state = WiFiConnectionState::Connected;
        return;
    }

    if (state == WiFiConnectionState::Connected) {
        state = WiFiConnectionState::Disconnected;
    }

    if (static_cast<std::uint32_t>(
            currentTimeMs - lastAttemptMs
        ) < retryIntervalMs) {
        return;
    }

    connection.reconnect();

    lastAttemptMs = currentTimeMs;
    state = WiFiConnectionState::Connecting;
}

WiFiConnectionState WiFiConnectionManager::getState() const {
    return state;
}