#pragma once

#include <cstdint>

namespace HardwareConfig {

constexpr std::uint8_t Zone1ValvePin = 25;
constexpr std::uint8_t Zone2ValvePin = 32;

constexpr char Zone1HardwareId[] = "zone-1";
constexpr char Zone2HardwareId[] = "zone-2";

constexpr bool ValveActiveHigh = true;

constexpr std::uint8_t Zone1FlowSensorPin = 27;

constexpr std::uint8_t Zone1LeakSensorPin = 34;
constexpr bool LeakSensorActiveLow = true;


constexpr double FlowSensorPulsesPerLiter = 450.0;
constexpr std::uint32_t FlowMeasurementIntervalMs = 1000;
constexpr std::uint32_t TelemetryPublishIntervalMs = 5000;

constexpr std::uint32_t LeakSensorSampleIntervalMs = 100;
constexpr std::uint8_t LeakSensorDebounceSamples = 3;
constexpr std::uint32_t LeakReportRetryIntervalMs = 5000;


}