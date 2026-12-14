#pragma once

#include <cstdint>

namespace HardwareConfig {

constexpr std::uint8_t Zone1ValvePin = 18;
constexpr std::uint8_t Zone2ValvePin = 19;

constexpr char Zone1HardwareId[] = "zone-1";
constexpr char Zone2HardwareId[] = "zone-2";

constexpr bool ValveActiveHigh = true;

}