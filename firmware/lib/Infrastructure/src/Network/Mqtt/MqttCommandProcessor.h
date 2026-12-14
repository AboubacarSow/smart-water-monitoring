#pragma once

#include <cstddef>
#include <cstdint>
#include <ctime>

#include "Network/Mqtt/MqttDeviceReporter.h"
#include "Network/Mqtt/ValveCommandHandler.h"

class MqttCommandProcessor {
public:
    MqttCommandProcessor(
        MqttDeviceReporter& deviceReporter,
        ValveCommandHandler& valveCommandHandler,
        const char* deviceId
    );

    void handleMessage(
        const char* topic,
        const std::uint8_t* payload,
        std::size_t length
    );

private:
    MqttDeviceReporter& deviceReporter;
    ValveCommandHandler& valveCommandHandler;
    const char* deviceId;
};
