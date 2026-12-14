#pragma once

#include <cstddef>
#include <cstdint>
#include <functional>
#include <string>

#include "Network/Mqtt/IMqttClient.h"

#if defined(ARDUINO_ARCH_ESP32)

#include <espMqttClient.h>
#include <freertos/FreeRTOS.h>
#include <freertos/queue.h>

class EspMqttClientAdapter final : public IMqttClient {
public:
    using MessageHandler = std::function<void(
        const char* topic,
        const std::uint8_t* payload,
        std::size_t length
    )>;

    using DisconnectHandler = std::function<void()>;

    static constexpr std::size_t MaxCommandPayloadLength = 1024;
    static constexpr std::size_t CommandQueueLength = 4;

    EspMqttClientAdapter(
        const char* brokerHost,
        std::uint16_t brokerPort,
        const char* clientId
    );

    ~EspMqttClientAdapter();

    EspMqttClientAdapter(const EspMqttClientAdapter&) = delete;
    EspMqttClientAdapter& operator=(const EspMqttClientAdapter&) = delete;

    void setMessageHandler(MessageHandler handler);
    void setBeforeDisconnectHandler(DisconnectHandler handler);

    bool publish(const char* topic, const char* payload);

    // Called from the Arduino main loop.
    std::size_t processPendingMessages(
        std::size_t maxMessages = CommandQueueLength
    );

    void connect() override;
    void disconnect() override;
    bool isConnected() const override;

private:
    struct QueuedMessage {
        std::size_t length;
        std::uint8_t payload[MaxCommandPayloadLength];
    };

    void handleMessage(
        const char* topic,
        const std::uint8_t* payload,
        std::size_t length,
        std::size_t index,
        std::size_t total
    );

    bool enqueueMessage();

    espMqttClient mqttClient{
        espMqttClientTypes::UseInternalTask::YES
    };

    std::string deviceId;
    std::string commandTopic;

    // Accessed only by the MQTT callback task.
    std::string incomingTopic;
    std::string incomingPayload;

    // Shared between MQTT task and Arduino main loop.
    QueueHandle_t commandQueue = nullptr;

    MessageHandler messageHandler = nullptr;
    DisconnectHandler beforeDisconnectHandler = nullptr;
};

#endif