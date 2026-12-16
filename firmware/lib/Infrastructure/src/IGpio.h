#pragma once

#include <cstdint>

enum class GpioMode {
    Input,
    Output
};

enum class GpioLevel {
    Low,
    High
};

class IGpio {
public:
    virtual ~IGpio() = default;

    virtual void pinMode(std::uint8_t pin, GpioMode mode) = 0;
    virtual void digitalWrite(std::uint8_t pin, GpioLevel level) = 0;
    virtual GpioLevel digitalRead(std::uint8_t pin) = 0;
};