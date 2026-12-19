#pragma once

#include <cstdint>

namespace HardwareConfig {

constexpr std::uint8_t Zone1ValvePin = 18;
constexpr std::uint8_t Zone2ValvePin = 19;

constexpr char Zone1HardwareId[] = "zone-1";
constexpr char Zone2HardwareId[] = "zone-2";

constexpr bool ValveActiveHigh = true;

constexpr std::uint8_t Zone1FlowSensorPin = 27;

// GPIO 34 is input-only on ESP32 (no internal pull-up/pull-down), suitable for rain sensor D0.
constexpr std::uint8_t Zone1RainSensorPin = 34;
constexpr bool RainSensorActiveLow = true;

constexpr double FlowSensorPulsesPerLiter = 450.0;
constexpr std::uint32_t FlowMeasurementIntervalMs = 1000;
constexpr std::uint32_t TelemetryPublishIntervalMs = 5000;

constexpr std::uint32_t RainSensorSampleIntervalMs = 100;
constexpr std::uint8_t RainSensorDebounceSamples = 3;
constexpr std::uint32_t LeakReportRetryIntervalMs = 5000;


}