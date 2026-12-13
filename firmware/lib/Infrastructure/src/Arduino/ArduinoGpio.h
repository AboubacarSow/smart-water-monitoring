
#pragma once

#include "Actuators/IGpio.h"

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
};
