#pragma once
#include <cstdint>


struct ValvePinConfig {
    std::uint8_t controlPin;
    bool activeHigh;
};