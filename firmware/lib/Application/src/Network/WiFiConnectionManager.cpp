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

    retryScheduledAtMs = currentTimeMs;
    state = WiFiConnectionState::Connecting;
    started = true;
}

void WiFiConnectionManager::update(
    std::uint32_t currentTimeMs
) {
    if (!started) {
        return;
    }

    const WiFiConnectionState connectionState =
        connection.getState();

    if (connectionState == WiFiConnectionState::Connected) {
        state = WiFiConnectionState::Connected;
        return;
    }

    if (connectionState == WiFiConnectionState::Connecting) {
        state = WiFiConnectionState::Connecting;
        return;
    }

    if (connectionState != WiFiConnectionState::Disconnected) {
        return;
    }

    if (state != WiFiConnectionState::Disconnected) {
        state = WiFiConnectionState::Disconnected;
        retryScheduledAtMs = currentTimeMs;
        return;
    }

    if (static_cast<std::uint32_t>(
            currentTimeMs - retryScheduledAtMs
        ) < retryIntervalMs) {
        return;
    }

    connection.reconnect();

    state = WiFiConnectionState::Connecting;
    retryScheduledAtMs = currentTimeMs;
}

WiFiConnectionState WiFiConnectionManager::getState() const {
    return state;
}