#pragma once

class IMqttClient {
public:
    virtual ~IMqttClient() = default;

    virtual void connect() = 0;
    virtual void disconnect() = 0;
    virtual bool isConnected() const = 0;
};