#pragma once

namespace NetworkConfig {
    constexpr char WiFiSSID[] = "YOUR_WIFI_SSID";
    constexpr char WiFiPassword[] = "YOUR_WIFI_PASSWORD";

    constexpr char MqttBrokerHost[] = "YOUR_HOST_MACHINE_IP_ADDRESS";
    constexpr std::uint16_t MqttBrokerPort = 1883;
    constexpr char MqttClientId[] = "ESP32-001";
}