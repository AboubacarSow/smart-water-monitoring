#include "ArduinoWiFiConnection.h"

#if defined(ARDUINO_ARCH_ESP32)

#include <Arduino.h>
#include <WiFi.h>

void ArduinoWiFiConnection::begin(
    const char* ssid,
    const char* password
) {
    const WiFiConnectionState currentState = state.load();
    if (
        currentState == WiFiConnectionState::Connecting ||
        currentState == WiFiConnectionState::Connected
    ) {
        return;
    }

    if (!eventHandlerRegistered) {
        WiFi.mode(WIFI_STA);
        WiFi.setAutoReconnect(false);
        WiFi.onEvent(
            [this](WiFiEvent_t event, WiFiEventInfo_t info) {
                if (event == ARDUINO_EVENT_WIFI_STA_GOT_IP) {
                    state.store(WiFiConnectionState::Connected);
                    Serial.printf(
                        "[WiFi] IP address obtained: %s\n",
                        WiFi.localIP().toString().c_str()
                    );
                } else if (
                    event == ARDUINO_EVENT_WIFI_STA_DISCONNECTED
                ) {
                    state.store(WiFiConnectionState::Disconnected);
                    Serial.printf(
                        "[WiFi] Disconnection event; reason=%u\n",
                        static_cast<unsigned>(
                            info.wifi_sta_disconnected.reason
                        )
                    );
                }
            }
        );
        eventHandlerRegistered = true;
    }

    state.store(WiFiConnectionState::Connecting);
    Serial.println("[WiFi] Connection attempt started");
    WiFi.begin(ssid, password);
}

bool ArduinoWiFiConnection::isConnected() const {
    return getState() == WiFiConnectionState::Connected;
}

WiFiConnectionState ArduinoWiFiConnection::getState() const {
    return state.load();
}

void ArduinoWiFiConnection::reconnect() {
    if (state.load() == WiFiConnectionState::Disconnected) {
        state.store(WiFiConnectionState::Connecting);
        Serial.println("[WiFi] Retry started");
        if (!WiFi.reconnect()) {
            state.store(WiFiConnectionState::Disconnected);
        }
    }
}

#endif