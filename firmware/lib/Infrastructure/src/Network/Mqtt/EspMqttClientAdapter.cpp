#include <cstdint>
#include <string>

#include "EspMqttClientAdapter.h"

#if defined(ARDUINO_ARCH_ESP32)

#include <Arduino.h>

EspMqttClientAdapter::EspMqttClientAdapter(
    const char* brokerHost,
    std::uint16_t brokerPort,
    const char* clientId
)
    : deviceId(clientId),
      commandTopic(
          "smartwater/v1/devices/" + deviceId + "/commands"
      ) {

    commandQueue = xQueueCreate(
        CommandQueueLength,
        sizeof(QueuedMessage)
    );

    if (commandQueue == nullptr) {
        Serial.println("[MQTT] Failed to create command queue.");
    }

    mqttClient
        .setServer(brokerHost, brokerPort)
        .setClientId(clientId)
        .onConnect([this](bool) {
            if (mqttClient.subscribe(commandTopic.c_str(), 1) == 0) {
                Serial.println(
                    "[MQTT] Failed to queue command subscription."
                );
            } else {
                Serial.println("[MQTT] Command subscription queued.");
            }
        })
        .onMessage(
            [this](
                const espMqttClientTypes::MessageProperties&,
                const char* topic,
                const std::uint8_t* payload,
                std::size_t length,
                std::size_t index,
                std::size_t total
            ) {
                handleMessage(
                    topic,
                    payload,
                    length,
                    index,
                    total
                );
            }
        );
}

EspMqttClientAdapter::~EspMqttClientAdapter() {
    if (commandQueue != nullptr) {
        vQueueDelete(commandQueue);
        commandQueue = nullptr;
    }
}

void EspMqttClientAdapter::setMessageHandler(
    MessageHandler handler
) {
    messageHandler = handler;
}

void EspMqttClientAdapter::setBeforeDisconnectHandler(
    DisconnectHandler handler
) {
    beforeDisconnectHandler = handler;
}

bool EspMqttClientAdapter::publish(
    const char* topic,
    const char* payload
) {
    if (topic == nullptr || payload == nullptr) {
        return false;
    }

    return mqttClient.publish(topic, 1, false, payload) != 0;
}

void EspMqttClientAdapter::handleMessage(
    const char* topic,
    const std::uint8_t* payload,
    std::size_t length,
    std::size_t index,
    std::size_t total
) {
    if (topic == nullptr ||
        (payload == nullptr && length > 0) ||
        total == 0 ||
        total > MaxCommandPayloadLength ||
        index > total ||
        length > total - index) {

        Serial.println("[MQTT] Dropping invalid or oversized message.");

        incomingTopic.clear();
        incomingPayload.clear();
        return;
    }

    if (index == 0) {
        incomingTopic = topic;
        incomingPayload.clear();
    }

    if (incomingTopic != commandTopic ||
        index != incomingPayload.size()) {

        Serial.println("[MQTT] Dropping incomplete command payload.");

        incomingTopic.clear();
        incomingPayload.clear();
        return;
    }

    if (length > 0) {
        incomingPayload.append(
            reinterpret_cast<const char*>(payload),
            length
        );
    }

    if (incomingPayload.size() == total) {
        if (!enqueueMessage()) {
            Serial.println(
                "[MQTT] Command queue full or unavailable. "
                "Message dropped."
            );
        }

        incomingTopic.clear();
        incomingPayload.clear();
    }
}

bool EspMqttClientAdapter::enqueueMessage() {
    if (commandQueue == nullptr ||
        incomingPayload.empty() ||
        incomingPayload.size() > MaxCommandPayloadLength) {
        return false;
    }

    QueuedMessage message{};

    message.length = incomingPayload.size();

    std::memcpy(
        message.payload,
        incomingPayload.data(),
        message.length
    );

    return xQueueSend(commandQueue, &message, 0) == pdTRUE;
}

std::size_t EspMqttClientAdapter::processPendingMessages(
    std::size_t maxMessages
) {
    if (commandQueue == nullptr || !messageHandler) {
        return 0;
    }

    std::size_t processed = 0;
    QueuedMessage message{};

    while (processed < maxMessages &&
           xQueueReceive(commandQueue, &message, 0) == pdTRUE) {

        messageHandler(
            commandTopic.c_str(),
            message.payload,
            message.length
        );

        ++processed;
    }

    return processed;
}

void EspMqttClientAdapter::connect() {
    if (!mqttClient.connected()) {
        mqttClient.connect();
    }
}

void EspMqttClientAdapter::disconnect() {
    if (mqttClient.connected()) {
        if (beforeDisconnectHandler) {
            beforeDisconnectHandler();
        }

        mqttClient.disconnect();
    }
}

bool EspMqttClientAdapter::isConnected() const {
    return mqttClient.connected();
}

#endif