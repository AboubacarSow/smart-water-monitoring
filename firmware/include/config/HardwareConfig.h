#pragma once

#include <cstdint>

namespace HardwareConfig {

constexpr std::uint8_t Zone1ValvePin = 25;

constexpr char Zone1HardwareId[] = "zone-1";

constexpr bool ValveActiveHigh = true;

constexpr std::uint8_t Zone1FlowSensorPin = 27;

constexpr std::uint8_t Zone1LeakSensorPin = 34;
constexpr bool LeakSensorActiveLow = true;


constexpr double FlowSensorPulsesPerLiter = 450.0;
constexpr std::uint32_t FlowMeasurementIntervalMs = 1000;
constexpr std::uint32_t TelemetryPublishIntervalMs = 5000;

constexpr std::uint32_t HeartbeatIntervalMs = 15000;
constexpr std::uint32_t HeartbeatRetryIntervalMs = 5000;

constexpr std::uint32_t FlowValveVerificationWindowMs = 5000;
constexpr std::uint16_t FlowValveVerificationMinimumPulses = 5;
constexpr std::uint8_t FlowValveVerificationNoFlowSamples = 2;

constexpr std::uint32_t LeakSensorSampleIntervalMs = 100;
constexpr std::uint8_t LeakSensorDebounceSamples = 3;
constexpr std::uint32_t LeakReportRetryIntervalMs = 5000;

constexpr std::uint8_t AiEvaluationIntervalSamples = 5;
constexpr std::uint8_t AiConsecutiveAnomaliesRequired = 3;
constexpr std::uint32_t AiAlertCooldownMs = 60000;


}