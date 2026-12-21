#pragma once

#include <atomic>

#include "Network/IWiFiConnection.h"

class ArduinoWiFiConnection final : public IWiFiConnection {
public:
    void begin(
        const char* ssid,
        const char* password
    ) override;

    bool isConnected() const override;

    WiFiConnectionState getState() const override;

    void reconnect() override;

private:
    std::atomic<WiFiConnectionState> state{
        WiFiConnectionState::NotStarted
    };
    bool eventHandlerRegistered = false;
};