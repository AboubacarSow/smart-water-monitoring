#if defined(ARDUINO_ARCH_ESP32)

#include "Network/Mqtt/MqttDeviceReporter.h"

#include <Arduino.h>
#include <ArduinoJson.h>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <ctime>
#include <esp_system.h>

namespace {

bool isOneOf(
    const char* value,
    const char* first,
    const char* second = nullptr,
    const char* third = nullptr,
    const char* fourth = nullptr
) {
    return value != nullptr &&
        (std::strcmp(value, first) == 0 ||
         (second != nullptr && std::strcmp(value, second) == 0) ||
         (third != nullptr && std::strcmp(value, third) == 0) ||
         (fourth != nullptr && std::strcmp(value, fourth) == 0));
}

void makeMessageId(char* messageId, std::size_t capacity) {
    std::uint8_t bytes[16];
    esp_fill_random(bytes, sizeof(bytes));
    bytes[6] = static_cast<std::uint8_t>((bytes[6] & 0x0F) | 0x40);
    bytes[8] = static_cast<std::uint8_t>((bytes[8] & 0x3F) | 0x80);
    std::snprintf(
        messageId,
        capacity,
        "%02x%02x%02x%02x-%02x%02x-%02x%02x-"
        "%02x%02x-%02x%02x%02x%02x%02x%02x",
        bytes[0], bytes[1], bytes[2], bytes[3],
        bytes[4], bytes[5], bytes[6], bytes[7],
        bytes[8], bytes[9], bytes[10], bytes[11],
        bytes[12], bytes[13], bytes[14], bytes[15]
    );
}

bool formatTimestamp(
    std::time_t timestamp,
    char* value,
    std::size_t capacity
) {
    std::tm utcTime;
    if (gmtime_r(&timestamp, &utcTime) == nullptr) {
        return false;
    }

    return std::strftime(
        value,
        capacity,
        "%Y-%m-%dT%H:%M:%SZ",
        &utcTime
    ) != 0;
}

bool addCommonFields(
    JsonDocument& message,
    const char* deviceId
) {
    const std::time_t now = std::time(nullptr);
    if (now < 1577836800) {
        Serial.println("[MQTT] Cannot publish message before time sync.");
        return false;
    }

    char messageId[37];
    char occurredAt[25];
    makeMessageId(messageId, sizeof(messageId));
    if (!formatTimestamp(now, occurredAt, sizeof(occurredAt))) {
        Serial.println("[MQTT] Could not format MQTT message timestamp.");
        return false;
    }

    message["schemaVersion"] = 1;
    message["messageId"] = messageId;
    message["deviceId"] = deviceId;
    message["occurredAt"] = occurredAt;
    return true;
}

}

MqttDeviceReporter::MqttDeviceReporter(
    EspMqttClientAdapter& mqttClient,
    const char* deviceId
)
    : mqttClient(mqttClient),
      deviceId(deviceId) {
}

bool MqttDeviceReporter::publish(
    const char* messageType,
    const char* payload
) {
    char topic[160];
    std::snprintf(
        topic,
        sizeof(topic),
        "smartwater/v1/devices/%s/%s",
        deviceId,
        messageType
    );

    if (!mqttClient.publish(topic, payload)) {
        Serial.printf(
            "[MQTT] Could not queue %s message.\n",
            messageType
        );
        return false;
    }

    return true;
}

bool MqttDeviceReporter::publishAvailability(bool online) {
    JsonDocument message;
    if (!addCommonFields(message, deviceId)) {
        return false;
    }

    message["status"] = online ? "Online" : "Offline";

    char payload[256];
    const std::size_t payloadLength =
        serializeJson(message, payload, sizeof(payload));
    if (payloadLength == 0 || payloadLength >= sizeof(payload)) {
        Serial.println("[MQTT] Could not serialize availability message.");
        return false;
    }

    return publish("availability", payload);
}

bool MqttDeviceReporter::publishTelemetry(
    const char* zoneId,
    double flowRateLitersPerMinute,
    double totalVolumeLiters
) {
    if (zoneId == nullptr || zoneId[0] == '\0' ||
        !std::isfinite(flowRateLitersPerMinute) ||
        flowRateLitersPerMinute < 0 ||
        !std::isfinite(totalVolumeLiters) ||
        totalVolumeLiters < 0) {
        Serial.println("[MQTT] Refusing invalid telemetry values.");
        return false;
    }

    JsonDocument message;
    if (!addCommonFields(message, deviceId)) {
        return false;
    }

    message["zoneId"] = zoneId;
    message["measurements"]["flowRateLitersPerMinute"] =
        flowRateLitersPerMinute;
    message["measurements"]["totalVolumeLiters"] = totalVolumeLiters;

    char payload[384];
    const std::size_t payloadLength =
        serializeJson(message, payload, sizeof(payload));
    if (payloadLength == 0 || payloadLength >= sizeof(payload)) {
        Serial.println("[MQTT] Could not serialize telemetry message.");
        return false;
    }

    return publish("telemetry", payload);
}

bool MqttDeviceReporter::publishValveState(
    const char* zoneId,
    ValveState state,
    const char* zoneState,
    const char* leakStatus,
    const char* actuatorStatus,
    bool recoveryPending
) {
    if (zoneId == nullptr || zoneId[0] == '\0' ||
        (state != ValveState::Open && state != ValveState::Closed)) {
        Serial.println("[MQTT] Refusing invalid valve state message.");
        return false;
    }

    JsonDocument message;
    if (!addCommonFields(message, deviceId)) {
        return false;
    }

    message["zoneId"] = zoneId;
    message["valveState"] =
        state == ValveState::Open ? "Open" : "Closed";
    message["zoneState"] = zoneState;
    message["leakStatus"] = leakStatus;
    message["actuatorStatus"] = actuatorStatus;
    message["recoveryPending"] = recoveryPending;

    char payload[448];
    const std::size_t payloadLength =
        serializeJson(message, payload, sizeof(payload));
    if (payloadLength == 0 || payloadLength >= sizeof(payload)) {
        Serial.println("[MQTT] Could not serialize valve state message.");
        return false;
    }

    return publish("state", payload);
}

bool MqttDeviceReporter::publishLeakDetected(
    const char* zoneId,
    const char* source,
    const char* severity
) {
    return publishLeakEvent(
        zoneId,
        "LeakDetected",
        source,
        severity
    );
}

bool MqttDeviceReporter::publishLeakCleared(const char* zoneId) {
    return publishLeakEvent(
        zoneId,
        "LeakCleared",
        "PhysicalSensor",
        "Low"
    );
}

bool MqttDeviceReporter::publishLeakEvent(
    const char* zoneId,
    const char* eventType,
    const char* source,
    const char* severity
) {
    if (zoneId == nullptr || zoneId[0] == '\0' ||
        !isOneOf(eventType, "LeakDetected", "LeakCleared") ||
        !isOneOf(
            source,
            "PhysicalSensor",
            "RuleBased",
            "AnomalyDetection") ||
        !isOneOf(
            severity,
            "Low",
            "Medium",
            "High",
            "Critical")) {
        Serial.println("[MQTT] Refusing invalid leak event message.");
        return false;
    }

    JsonDocument message;
    if (!addCommonFields(message, deviceId)) {
        return false;
    }

    message["zoneId"] = zoneId;
    message["eventType"] = eventType;
    message["source"] = source;
    message["severity"] = severity;

    char payload[384];
    const std::size_t payloadLength =
        serializeJson(message, payload, sizeof(payload));
    if (payloadLength == 0 || payloadLength >= sizeof(payload)) {
        Serial.println("[MQTT] Could not serialize leak event message.");
        return false;
    }

    return publish("events", payload);
}

bool MqttDeviceReporter::publishCommandAcknowledgment(
    const char* commandId,
    const char* status,
    const char* reason
) {
    if (commandId == nullptr || commandId[0] == '\0' ||
        !isOneOf(status, "Acknowledged", "Executed", "Failed") ||
        (std::strcmp(status, "Failed") == 0 &&
         (reason == nullptr || reason[0] == '\0'))) {
        Serial.println("[MQTT] Refusing invalid command acknowledgment.");
        return false;
    }

    JsonDocument message;
    if (!addCommonFields(message, deviceId)) {
        return false;
    }

    message["commandId"] = commandId;
    message["status"] = status;
    if (reason != nullptr) {
        message["reason"] = reason;
    }

    char payload[384];
    const std::size_t payloadLength =
        serializeJson(message, payload, sizeof(payload));
    if (payloadLength == 0 || payloadLength >= sizeof(payload)) {
        Serial.println("[MQTT] Could not serialize command acknowledgment.");
        return false;
    }

    return publish("commands/ack", payload);
}

#endif
