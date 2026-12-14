#pragma once

#include "Network/IWiFiConnection.h"

class ArduinoWiFiConnection final : public IWiFiConnection {
public:
    void begin(
        const char* ssid,
        const char* password
    ) override;

    bool isConnected() const override;

    void reconnect() override;
};