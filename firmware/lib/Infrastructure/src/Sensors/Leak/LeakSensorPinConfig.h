#pragma once

#include <cstdint>

struct LeakSensorPinConfig {
    std::uint8_t digitalPin;
    bool activeLow;
};
