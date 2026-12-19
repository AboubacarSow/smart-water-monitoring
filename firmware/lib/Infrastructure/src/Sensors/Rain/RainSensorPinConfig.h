#pragma once

#include <cstdint>

struct RainSensorPinConfig {
    std::uint8_t digitalPin;
    bool activeLow;
};
