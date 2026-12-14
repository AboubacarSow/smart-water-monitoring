#include "ArduinoWiFiConnection.h"

#if defined(ARDUINO_ARCH_ESP32)

#include <WiFi.h>

void ArduinoWiFiConnection::begin(
    const char* ssid,
    const char* password
) {
    WiFi.mode(WIFI_STA);
    WiFi.begin(ssid, password);
}

bool ArduinoWiFiConnection::isConnected() const {
    return WiFi.status() == WL_CONNECTED;
}

void ArduinoWiFiConnection::reconnect() {
    if (!isConnected()) {
        WiFi.reconnect();
    }
}

#endif