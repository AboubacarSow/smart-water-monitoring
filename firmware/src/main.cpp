#include <Arduino.h>

#include "config/HardwareConfig.h"
#include "config/NetworkConfig.h"

#include "Zone.h"
#include "SafetyManager.h"
#include "ZoneController.h"

#include "Actuators/GpioValveControl.h"
#include "Arduino/ArduinoGpio.h"
#include "Network/ConnectionStateLogger.h"
#include "Network/Mqtt/EspMqttClientAdapter.h"
#include "Network/Mqtt/MqttCommandProcessor.h"
#include "Network/Mqtt/MqttConnectionManager.h"
#include "Network/Mqtt/MqttDeviceReporter.h"
#include "Network/Mqtt/ValveCommandHandler.h"
#include "Network/WiFi/ArduinoWiFiConnection.h"
#include "Network/WiFiConnectionManager.h"

ArduinoGpio gpio;

GpioValveControl zone1Valve(
    gpio,
    {
        HardwareConfig::Zone1ValvePin,
        HardwareConfig::ValveActiveHigh
    }
);

GpioValveControl zone2Valve(
    gpio,
    {
        HardwareConfig::Zone2ValvePin,
        HardwareConfig::ValveActiveHigh
    }
);

Zone zone1(ZoneId::Zone1);
Zone zone2(ZoneId::Zone2);
SafetyManager safetyManager;

ZoneController zone1Controller(
    zone1,
    safetyManager,
    zone1Valve
);

ZoneController zone2Controller(
    zone2,
    safetyManager,
    zone2Valve
);

ValveCommandHandler valveCommandHandler(
    NetworkConfig::MqttClientId,
    HardwareConfig::Zone1HardwareId,
    zone1Controller,
    HardwareConfig::Zone2HardwareId,
    zone2Controller
);

ArduinoWiFiConnection wifiConnection;

WiFiConnectionManager wifiManager(
    wifiConnection,
    10000
);

EspMqttClientAdapter mqttClient(
    NetworkConfig::MqttBrokerHost,
    NetworkConfig::MqttBrokerPort,
    NetworkConfig::MqttClientId
);

MqttDeviceReporter mqttDeviceReporter(
    mqttClient,
    NetworkConfig::MqttClientId
);

MqttCommandProcessor mqttCommandProcessor(
    mqttDeviceReporter,
    valveCommandHandler,
    NetworkConfig::MqttClientId
);

MqttConnectionManager mqttManager(
    mqttClient,
    wifiConnection,
    5000
);

ConnectionStateLogger connectionStateLogger;
bool availabilityReportedOnline = false;
bool availabilityAttempted = false;
std::uint32_t lastAvailabilityAttemptMs = 0;

void setup() {
    Serial.begin(115200);

    Serial.println();
    Serial.println("Smart Water Monitoring System");
    Serial.println("[GPIO] Initializing valves...");

    zone1Valve.begin();
    zone2Valve.begin();

    Serial.println("[GPIO] Valve outputs initialized.");
    Serial.println("[WiFi] Initializing connection...");

    wifiManager.start(
        NetworkConfig::WiFiSSID,
        NetworkConfig::WiFiPassword,
        millis()
    );

    mqttClient.setMessageHandler(
        [](const char* topic, const std::uint8_t* payload, std::size_t length) {
            mqttCommandProcessor.handleMessage(topic, payload, length);
        }
    );
    mqttClient.setBeforeDisconnectHandler(
        [] {
            mqttDeviceReporter.publishAvailability(false);
        }
    );
    configTime(0, 0, "pool.ntp.org", "time.nist.gov");

    Serial.println("[System] Initialization complete.");
}

void loop() {
    wifiManager.update(millis());
    mqttManager.update(millis());

    mqttClient.processPendingMessages();
    const bool mqttIsOnline =
        mqttManager.getState() == MqttConnectionState::Connected;

    const std::uint32_t currentTimeMs = millis();
    if (!mqttIsOnline) {
        availabilityReportedOnline = false;
        availabilityAttempted = false;
    } else if (
        !availabilityReportedOnline &&
        (!availabilityAttempted ||
         static_cast<std::uint32_t>(
             currentTimeMs - lastAvailabilityAttemptMs
         ) >= 5000)
    ) {
        availabilityReportedOnline =
            mqttDeviceReporter.publishAvailability(true);
        if (availabilityReportedOnline) {
            mqttDeviceReporter.publishValveState(
                HardwareConfig::Zone1HardwareId,
                zone1.getValveState()
            );
            mqttDeviceReporter.publishValveState(
                HardwareConfig::Zone2HardwareId,
                zone2.getValveState()
            );
        }
        availabilityAttempted = true;
        lastAvailabilityAttemptMs = currentTimeMs;
    }

    connectionStateLogger.update(
        wifiManager.getState(),
        mqttManager.getState()
    );
}
