#include <Arduino.h>
#include <WiFi.h>


#include "config/HardwareConfig.h"
#include "config/NetworkConfig.h"

#include "Zone.h"
#include "FlowAnomalyMonitor.h"
#include "FlowFeatureWindow.h"
#include "FlowMeasurement.h"
#include "IsolationForestModel.h"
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
#include "Sensors/Leak/GpioLeakSensor.h"

ArduinoGpio gpio;

FlowPulseCounter zone1FlowPulseCounter(gpio);
FlowMeasurement zone1FlowMeasurement(
    HardwareConfig::FlowSensorPulsesPerLiter
);
FlowFeatureWindow zone1FlowFeatureWindow;
IsolationForestModel zone1IsolationForestModel;
FlowAnomalyMonitor zone1FlowAnomalyMonitor(
    zone1FlowFeatureWindow,
    zone1IsolationForestModel,
    {
        HardwareConfig::AiEvaluationIntervalSamples,
        HardwareConfig::AiConsecutiveAnomaliesRequired,
        HardwareConfig::AiAlertCooldownMs
    }
);

GpioLeakSensor zone1LeakSensor(
    gpio,
    {
        HardwareConfig::Zone1LeakSensorPin,
        HardwareConfig::LeakSensorActiveLow
    }
);
LeakDebounceFilter zone1LeakDebounceFilter(
    HardwareConfig::LeakSensorDebounceSamples
);

bool flowSensorInitialized = false;

std::uint32_t lastFlowMeasurementMs = 0;
std::uint32_t lastTelemetryPublishMs = 0;
std::uint32_t lastLeakSensorSampleMs = 0;

bool pendingZone1LeakReport = false;
bool zone1LeakReportAttempted = false;
std::uint32_t lastZone1LeakReportAttemptMs = 0;
bool pendingZone1LeakClearReport = false;
bool zone1LeakClearReportAttempted = false;
std::uint32_t lastZone1LeakClearReportAttemptMs = 0;

bool pendingZone1AiAnomalyReport = false;
bool zone1AiAnomalyReportAttempted = false;
std::uint32_t lastZone1AiAnomalyReportAttemptMs = 0;
AnomalySeverity pendingZone1AiSeverity = AnomalySeverity::Medium;

bool pendingZone1ValveStateReport = true;
bool zone1ValveStateReportAttempted = false;
std::uint32_t lastZone1ValveStateReportAttemptMs = 0;

GpioValveControl zone1Valve(
    gpio,
    {
        HardwareConfig::Zone1ValvePin,
        HardwareConfig::ValveActiveHigh
    }
);

Zone zone1(ZoneId::Zone1);
SafetyManager safetyManager;

ZoneController zone1Controller(
    zone1,
    safetyManager,
    zone1Valve,
    {
        HardwareConfig::FlowValveVerificationWindowMs,
        HardwareConfig::FlowValveVerificationMinimumPulses,
        HardwareConfig::FlowValveVerificationNoFlowSamples
    }
);

LeakMonitor zone1LeakMonitor(
    zone1LeakSensor,
    zone1LeakDebounceFilter,
    zone1Controller
);

ValveCommandHandler valveCommandHandler(
    NetworkConfig::MqttClientId,
    HardwareConfig::Zone1HardwareId,
    zone1Controller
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

const char* zoneStateToString(ZoneState state) {
    switch (state) {
        case ZoneState::LeakDetected:
            return "LeakDetected";
        case ZoneState::Closing:
            return "Closing";
        case ZoneState::Lockout:
            return "Lockout";
        case ZoneState::SafeClosed:
            return "SafeClosed";
        case ZoneState::Normal:
        default:
            return "Normal";
    }
}

const char* actuatorStatusToString(ActuatorStatus status) {
    switch (status) {
        case ActuatorStatus::Healthy:
            return "Healthy";
        case ActuatorStatus::Fault:
            return "Fault";
        case ActuatorStatus::Unknown:
        default:
            return "Unknown";
    }
}

// Queues a state report whenever the lockout, leak sensor, valve health or
// recovery progress changes, whatever caused the change.
void queueSafetyReportIfChanged() {
    static ZoneState reportedZoneState = zone1.getState();
    static LeakStatus reportedLeakStatus = zone1.getLeakStatus();
    static ActuatorStatus reportedActuatorStatus = zone1.getActuatorStatus();
    static bool reportedRecovery = false;

    const bool recovery = zone1Controller.isActuatorRecoveryPending();
    if (zone1.getState() == reportedZoneState &&
        zone1.getLeakStatus() == reportedLeakStatus &&
        zone1.getActuatorStatus() == reportedActuatorStatus &&
        recovery == reportedRecovery) {
        return;
    }

    reportedZoneState = zone1.getState();
    reportedLeakStatus = zone1.getLeakStatus();
    reportedActuatorStatus = zone1.getActuatorStatus();
    reportedRecovery = recovery;
    pendingZone1ValveStateReport = true;
    zone1ValveStateReportAttempted = false;
}

const char* anomalySeverityToString(AnomalySeverity severity) {
    switch (severity) {
        case AnomalySeverity::High:
            return "High";
        case AnomalySeverity::Medium:
        case AnomalySeverity::None:
        default:
            return "Medium";
    }
}

void queueValveStateReportIfChanged(ValveState previousState) {
    if (zone1.getValveState() != previousState) {
        pendingZone1ValveStateReport = true;
        zone1ValveStateReportAttempted = false;
    }
}

void handleSerialValveTestCommands(std::uint32_t currentTimeMs) {
    const ValveState previousValveState = zone1.getValveState();

    while (Serial.available() > 0) {
        const char command = static_cast<char>(Serial.read());

        if (command == 'o' || command == 'O') {
            const OpenRequestResult result =
                zone1Controller.requestOpen(currentTimeMs);
            switch (result) {
                case OpenRequestResult::Opened:
                    Serial.println("[Test] Valve opened via serial.");
                    break;
                case OpenRequestResult::Rejected:
                    Serial.println(
                        "[Test] Open rejected by safety checks "
                        "(zone must be unlocked and leak status Dry)."
                    );
                    break;
                case OpenRequestResult::OpeningFailedClosed:
                    Serial.println(
                        "[Test] Valve failed to open; close was applied."
                    );
                    break;
                case OpenRequestResult::OpeningFailedClosureFailed:
                    Serial.println(
                        "[Test] Valve failed to open and failed to close."
                    );
                    break;
            }
        } else if (command == 'c' || command == 'C') {
            const CloseRequestResult result =
                zone1Controller.requestClose(currentTimeMs);
            Serial.println(
                result == CloseRequestResult::Closed
                    ? "[Test] Valve closed via serial."
                    : "[Test] Valve failed to close."
            );
        }
    }

    queueValveStateReportIfChanged(previousValveState);
}
void setup() {
    Serial.begin(115200);

    Serial.println();
    Serial.println("Smart Water Monitoring System");
    Serial.println("[GPIO] Initializing valves...");

    zone1Valve.begin();
    zone1.setActuatorStatus(ActuatorStatus::Healthy);

    Serial.println("[GPIO] Valve outputs initialized.");
    Serial.println(
        "[Test] Send 'o' to open or 'c' to close the valve via Serial."
    );

    zone1LeakSensor.begin();
    Serial.printf(
        "[Sensor] Leak sensor (D0) initialized on GPIO %u.\n",
        static_cast<unsigned>(HardwareConfig::Zone1LeakSensorPin)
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
    lastLeakSensorSampleMs = millis();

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

    const ValveState previousValveState = zone1.getValveState();
    mqttClient.processPendingMessages();
    queueValveStateReportIfChanged(previousValveState);
    const bool mqttIsOnline =
        mqttManager.getState() == MqttConnectionState::Connected;

    const std::uint32_t currentTimeMs = millis();

    handleSerialValveTestCommands(currentTimeMs);

    // Monitor the Zone 1 Leak/leak sensor independently of MQTT connectivity.
    if (
        static_cast<std::uint32_t>(
            currentTimeMs - lastLeakSensorSampleMs
        ) >= HardwareConfig::LeakSensorSampleIntervalMs
    ) {
        const LeakMonitorUpdate leakUpdate =
            zone1LeakMonitor.poll(currentTimeMs);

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
                pendingZone1LeakClearReport = false;
                zone1LeakClearReportAttempted = false;
            } else if (leakUpdate.status == LeakStatus::Dry) {
                pendingZone1LeakClearReport = true;
                zone1LeakClearReportAttempted = false;
            }

            if (
                leakUpdate.valveStateChanged ||
                leakUpdate.handlingResult == LeakHandlingResult::ClosureApplied
            ) {
                pendingZone1ValveStateReport = true;
                zone1ValveStateReportAttempted = false;
            }
        }

        lastLeakSensorSampleMs = currentTimeMs;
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

        const ValveState previousValveState = zone1.getValveState();
        const FlowVerificationOutcome verificationOutcome =
            zone1Controller.observeFlowSample(
                pulseCount,
                currentTimeMs
            );

        queueValveStateReportIfChanged(previousValveState);

        switch (verificationOutcome) {
            case FlowVerificationOutcome::OpenVerified:
                Serial.println("[Valve] Zone 1 Open state verified by flow.");
                break;
            case FlowVerificationOutcome::ClosedVerified:
                Serial.println("[Valve] Zone 1 Closed state verified by flow.");
                break;
            case FlowVerificationOutcome::OpenInconclusive:
                Serial.println(
                    "[Valve] Zone 1 Open verification inconclusive: no sufficient flow."
                );
                break;
            case FlowVerificationOutcome::CloseInconclusive:
                Serial.println(
                    "[Valve] Zone 1 Close verification inconclusive: flow continued."
                );
                break;
            case FlowVerificationOutcome::None:
                break;
        }

        if (!zone1FlowMeasurement.update(
            pulseCount,
            elapsedTimeMs
        )) {
            Serial.println("[Sensor] Failed to update flow measurement.");
        } else {
            Serial.printf(
                "[Flow] GPIO %u: %lu pulses, %.2f L/min, %.3f L total.\n",
                static_cast<unsigned>(HardwareConfig::Zone1FlowSensorPin),
                static_cast<unsigned long>(pulseCount),
                zone1FlowMeasurement.getFlowRateLitersPerMinute(),
                zone1FlowMeasurement.getTotalVolumeLiters()
            );

            // Run on-device Isolation Forest anomaly detection (advisory only;
            // does not intervene with valve state or safety lockout).
            const FlowAnomalyUpdate anomalyUpdate =
                zone1FlowAnomalyMonitor.observeFlow(
                    zone1FlowMeasurement.getFlowRateLitersPerMinute(),
                    currentTimeMs
                );

            if (anomalyUpdate.anomalyDetected) {
                const char* severityText =
                    anomalySeverityToString(anomalyUpdate.severity);
                Serial.printf(
                    "[AI] Flow anomaly detected on Zone 1 (score=%.3f, severity=%s). "
                    "Advisory only; valve state unchanged.\n",
                    anomalyUpdate.score,
                    severityText
                );

                pendingZone1AiAnomalyReport = true;
                zone1AiAnomalyReportAttempted = false;
                pendingZone1AiSeverity = anomalyUpdate.severity;
            }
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
        zone1LeakClearReportAttempted = false;
        zone1AiAnomalyReportAttempted = false;
        zone1ValveStateReportAttempted = false;
        pendingZone1ValveStateReport = true;
    } else if (
        !availabilityAttempted ||
        static_cast<std::uint32_t>(
            currentTimeMs - lastAvailabilityAttemptMs
        ) >= (availabilityReportedOnline
                ? HardwareConfig::HeartbeatIntervalMs
                : HardwareConfig::HeartbeatRetryIntervalMs)
    ) {
        // Repeated "Online" messages are the heartbeat the backend relies on
        // to notice a device that lost power or its network.
        availabilityReportedOnline =
            mqttDeviceReporter.publishAvailability(true);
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
        pendingZone1LeakClearReport &&
        !pendingZone1LeakReport &&
        (!zone1LeakClearReportAttempted ||
         static_cast<std::uint32_t>(
             currentTimeMs - lastZone1LeakClearReportAttemptMs
         ) >= HardwareConfig::LeakReportRetryIntervalMs)
    ) {
        const bool published = mqttDeviceReporter.publishLeakCleared(
            HardwareConfig::Zone1HardwareId
        );

        if (published) {
            Serial.println("[MQTT] Zone 1 leak-clear event queued.");
            pendingZone1LeakClearReport = false;
            zone1LeakClearReportAttempted = false;
        } else {
            Serial.println("[MQTT] Failed to queue Zone 1 leak-clear event.");
            zone1LeakClearReportAttempted = true;
            lastZone1LeakClearReportAttemptMs = currentTimeMs;
        }
    }

    if (
        mqttIsOnline &&
        pendingZone1AiAnomalyReport &&
        (!zone1AiAnomalyReportAttempted ||
         static_cast<std::uint32_t>(
             currentTimeMs - lastZone1AiAnomalyReportAttemptMs
         ) >= HardwareConfig::LeakReportRetryIntervalMs)
    ) {
        const bool published = mqttDeviceReporter.publishLeakDetected(
            HardwareConfig::Zone1HardwareId,
            "AnomalyDetection",
            anomalySeverityToString(pendingZone1AiSeverity)
        );

        if (published) {
            Serial.println("[MQTT] Zone 1 AI anomaly event queued.");
            pendingZone1AiAnomalyReport = false;
            zone1AiAnomalyReportAttempted = false;
        } else {
            Serial.println("[MQTT] Failed to queue Zone 1 AI anomaly event.");
            zone1AiAnomalyReportAttempted = true;
            lastZone1AiAnomalyReportAttemptMs = currentTimeMs;
        }
    }

    queueSafetyReportIfChanged();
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
            zone1.getValveState(),
            zoneStateToString(zone1.getState()),
            leakStatusToString(zone1.getLeakStatus()),
            actuatorStatusToString(zone1.getActuatorStatus()),
            zone1Controller.isActuatorRecoveryPending()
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
