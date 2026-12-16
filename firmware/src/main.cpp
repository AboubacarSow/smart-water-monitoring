#include <Arduino.h>

#include "config/HardwareConfig.h"
#include "config/NetworkConfig.h"

#include "Zone.h"
#include "FlowMeasurement.h"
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
#include "Sensors/Flow/FlowPulseCounter.h"

ArduinoGpio gpio;

FlowPulseCounter zone1FlowPulseCounter(gpio);
FlowMeasurement zone1FlowMeasurement(
    HardwareConfig::FlowSensorPulsesPerLiter
);



bool flowSensorInitialized = false;

std::uint32_t lastFlowMeasurementMs = 0;
std::uint32_t lastTelemetryPublishMs = 0;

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

    flowSensorInitialized = zone1FlowPulseCounter.begin(
        HardwareConfig::Zone1FlowSensorPin
    );

    if (!flowSensorInitialized) {
        Serial.println("[Sensor] Failed to initialize flow pulse counter");
    } else {
        Serial.println("[Sensor] Flow pulse counter initialized.");
    }

    lastFlowMeasurementMs = millis();
    lastTelemetryPublishMs = millis();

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

    // Acquire flow measurements independently of MQTT connectivity.
    if (
        flowSensorInitialized &&
        static_cast<std::uint32_t>(
            currentTimeMs - lastFlowMeasurementMs
        ) >= HardwareConfig::FlowMeasurementIntervalMs
    ) {
        const std::uint32_t elapsedTimeMs =
            currentTimeMs - lastFlowMeasurementMs;

        const std::uint32_t pulseCount =
            zone1FlowPulseCounter.takePulseCount();

        if (!zone1FlowMeasurement.update(
            pulseCount,
            elapsedTimeMs
        )) {
            Serial.println("[Sensor] Failed to update flow measurement.");
        }

        lastFlowMeasurementMs = currentTimeMs;
    }

    // Publish the latest measurements when MQTT is connected.
    if (
        mqttIsOnline &&
        flowSensorInitialized &&
        zone1FlowMeasurement.isValid() &&
        static_cast<std::uint32_t>(
            currentTimeMs - lastTelemetryPublishMs
        ) >= HardwareConfig::TelemetryPublishIntervalMs
    ) {
        const bool published = mqttDeviceReporter.publishTelemetry(
            HardwareConfig::Zone1HardwareId,
            zone1FlowMeasurement.getFlowRateLitersPerMinute(),
            zone1FlowMeasurement.getTotalVolumeLiters()
        );

        if (published) {
            Serial.println("[MQTT] Flow telemetry queued.");
        } else {
            Serial.println("[MQTT] Failed to queue flow telemetry.");
        }

        lastTelemetryPublishMs = currentTimeMs;
    }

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
