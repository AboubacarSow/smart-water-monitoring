#include <Arduino.h>

#include "config/HardwareConfig.h"
#include "config/NetworkConfig.h"

#include "Zone.h"
#include "FlowMeasurement.h"
#include "LeakDebounceFilter.h"
#include "LeakMonitor.h"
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
#include "Sensors/Rain/GpioRainSensor.h"

ArduinoGpio gpio;

FlowPulseCounter zone1FlowPulseCounter(gpio);
FlowMeasurement zone1FlowMeasurement(
    HardwareConfig::FlowSensorPulsesPerLiter
);

GpioRainSensor zone1RainSensor(
    gpio,
    {
        HardwareConfig::Zone1RainSensorPin,
        HardwareConfig::RainSensorActiveLow
    }
);
LeakDebounceFilter zone1LeakDebounceFilter(
    HardwareConfig::RainSensorDebounceSamples
);

bool flowSensorInitialized = false;

std::uint32_t lastFlowMeasurementMs = 0;
std::uint32_t lastTelemetryPublishMs = 0;
std::uint32_t lastRainSensorSampleMs = 0;

bool pendingZone1LeakReport = false;
bool zone1LeakReportAttempted = false;
std::uint32_t lastZone1LeakReportAttemptMs = 0;

bool pendingZone1ValveStateReport = false;
bool zone1ValveStateReportAttempted = false;
std::uint32_t lastZone1ValveStateReportAttemptMs = 0;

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

LeakMonitor zone1LeakMonitor(
    zone1RainSensor,
    zone1LeakDebounceFilter,
    zone1Controller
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

const char* leakStatusToString(LeakStatus status) {
    switch (status) {
        case LeakStatus::Dry:
            return "Dry";
        case LeakStatus::Wet:
            return "Wet";
        case LeakStatus::Fault:
            return "Fault";
        case LeakStatus::Unknown:
        default:
            return "Unknown";
    }
}

void setup() {
    Serial.begin(115200);

    Serial.println();
    Serial.println("Smart Water Monitoring System");
    Serial.println("[GPIO] Initializing valves...");

    zone1Valve.begin();
    zone2Valve.begin();
    zone1.setActuatorStatus(ActuatorStatus::Healthy);
    zone2.setActuatorStatus(ActuatorStatus::Healthy);

    Serial.println("[GPIO] Valve outputs initialized.");

    zone1RainSensor.begin();
    Serial.printf(
        "[Sensor] Rain sensor (D0) initialized on GPIO %u.\n",
        static_cast<unsigned>(HardwareConfig::Zone1RainSensorPin)
    );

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
    lastRainSensorSampleMs = millis();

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

    // Monitor the Zone 1 rain/leak sensor independently of MQTT connectivity.
    if (
        static_cast<std::uint32_t>(
            currentTimeMs - lastRainSensorSampleMs
        ) >= HardwareConfig::RainSensorSampleIntervalMs
    ) {
        const LeakMonitorUpdate leakUpdate = zone1LeakMonitor.poll();

        if (leakUpdate.statusChanged) {
            Serial.printf(
                "[Sensor] Zone 1 leak status changed to %s.\n",
                leakStatusToString(leakUpdate.status)
            );

            if (leakUpdate.leakDetected) {
                Serial.println(
                    leakUpdate.handlingResult == LeakHandlingResult::ClosureApplied
                        ? "[Safety] Leak detected on Zone 1. Valve closed and locked out."
                        : "[Safety] Leak detected on Zone 1. Valve closure failed!"
                );

                pendingZone1LeakReport = true;
                zone1LeakReportAttempted = false;
            }

            if (
                leakUpdate.valveStateChanged ||
                leakUpdate.handlingResult == LeakHandlingResult::ClosureApplied
            ) {
                pendingZone1ValveStateReport = true;
                zone1ValveStateReportAttempted = false;
            }
        }

        lastRainSensorSampleMs = currentTimeMs;
    }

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
        zone1LeakReportAttempted = false;
        zone1ValveStateReportAttempted = false;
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
            if (mqttDeviceReporter.publishValveState(
                HardwareConfig::Zone1HardwareId,
                zone1.getValveState()
            )) {
                pendingZone1ValveStateReport = false;
                zone1ValveStateReportAttempted = false;
            }
            mqttDeviceReporter.publishValveState(
                HardwareConfig::Zone2HardwareId,
                zone2.getValveState()
            );
        }
        availabilityAttempted = true;
        lastAvailabilityAttemptMs = currentTimeMs;
    }

    if (
        mqttIsOnline &&
        pendingZone1LeakReport &&
        (!zone1LeakReportAttempted ||
         static_cast<std::uint32_t>(
             currentTimeMs - lastZone1LeakReportAttemptMs
         ) >= HardwareConfig::LeakReportRetryIntervalMs)
    ) {
        const bool published = mqttDeviceReporter.publishLeakDetected(
            HardwareConfig::Zone1HardwareId,
            "PhysicalSensor",
            "High"
        );

        if (published) {
            Serial.println("[MQTT] Zone 1 leak event queued.");
            pendingZone1LeakReport = false;
            zone1LeakReportAttempted = false;
        } else {
            Serial.println("[MQTT] Failed to queue Zone 1 leak event.");
            zone1LeakReportAttempted = true;
            lastZone1LeakReportAttemptMs = currentTimeMs;
        }
    }

    if (
        mqttIsOnline &&
        pendingZone1ValveStateReport &&
        (!zone1ValveStateReportAttempted ||
         static_cast<std::uint32_t>(
             currentTimeMs - lastZone1ValveStateReportAttemptMs
         ) >= HardwareConfig::LeakReportRetryIntervalMs)
    ) {
        const bool published = mqttDeviceReporter.publishValveState(
            HardwareConfig::Zone1HardwareId,
            zone1.getValveState()
        );

        if (published) {
            Serial.println("[MQTT] Zone 1 valve state queued.");
            pendingZone1ValveStateReport = false;
            zone1ValveStateReportAttempted = false;
        } else {
            Serial.println("[MQTT] Failed to queue Zone 1 valve state.");
            zone1ValveStateReportAttempted = true;
            lastZone1ValveStateReportAttemptMs = currentTimeMs;
        }
    }

    connectionStateLogger.update(
        wifiManager.getState(),
        mqttManager.getState()
    );
}
