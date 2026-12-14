#pragma once

#include <cstdint>
#include "IWiFiConnection.h"

enum class WiFiConnectionState {
    NotStarted,
    Connecting,
    Connected,
    Disconnected
};

class WiFiConnectionManager {
public:
    explicit WiFiConnectionManager(
        IWiFiConnection& connection,
        std::uint32_t retryIntervalMs = 10000
    );

    void start(
        const char* ssid,
        const char* password,
        std::uint32_t currentTimeMs
    );

    void update(std::uint32_t currentTimeMs);

    WiFiConnectionState getState() const;

private:
    IWiFiConnection& connection;

    const char* ssid = nullptr;
    const char* password = nullptr;

    std::uint32_t retryIntervalMs;
    std::uint32_t lastAttemptMs = 0;

    WiFiConnectionState state =
        WiFiConnectionState::NotStarted;

    bool started = false;
};