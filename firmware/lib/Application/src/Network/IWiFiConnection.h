#pragma once

class IWiFiConnection {
public:
    virtual ~IWiFiConnection() = default;

    virtual void begin(
        const char* ssid,
        const char* password
    ) = 0;

    virtual bool isConnected() const = 0;

    virtual void reconnect() = 0;
};