
#pragma once

#include "IGpio.h"

class ArduinoGpio final : public IGpio {
public:
    void pinMode(
        std::uint8_t pin,
        GpioMode mode
    ) override;

    void digitalWrite(
        std::uint8_t pin,
        GpioLevel level
    ) override;

    GpioLevel digitalRead(
        std::uint8_t pin
    ) override;
};
