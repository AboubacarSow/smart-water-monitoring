#if defined(ARDUINO_ARCH_ESP32)

#include <Arduino.h>

#include "Network/ConnectionStateLogger.h"

namespace {

void logWiFiState(WiFiConnectionState state) {
    switch (state) {
        case WiFiConnectionState::NotStarted:
            Serial.println("[WiFi] Not started");
            break;
        case WiFiConnectionState::Connecting:
            Serial.println("[WiFi] Connecting...");
            break;
        case WiFiConnectionState::Connected:
            Serial.println("[WiFi] Connected");
            break;
        case WiFiConnectionState::Disconnected:
            Serial.println("[WiFi] Disconnected; retry scheduled");
            break;
    }
}

void logMqttState(MqttConnectionState state) {
    switch (state) {
        case MqttConnectionState::WaitingForWiFi:
            Serial.println("[MQTT] Waiting for WiFi");
            break;
        case MqttConnectionState::Connecting:
            Serial.println("[MQTT] Connecting...");
            break;
        case MqttConnectionState::Connected:
            Serial.println("[MQTT] Connected");
            break;
        case MqttConnectionState::Disconnected:
            Serial.println("[MQTT] Disconnected");
            break;
    }
}

}

void ConnectionStateLogger::update(
    WiFiConnectionState wifiState,
    MqttConnectionState mqttState
) {
    if (mqttState != lastMqttState) {
        logMqttState(mqttState);
        lastMqttState = mqttState;
    }

    if (wifiState != lastWiFiState) {
        logWiFiState(wifiState);
        lastWiFiState = wifiState;
    }
}

#endif
