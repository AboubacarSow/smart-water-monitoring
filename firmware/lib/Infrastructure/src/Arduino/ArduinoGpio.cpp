
#include "ArduinoGpio.h"

#if defined(ARDUINO_ARCH_ESP32)

#include <Arduino.h>

void ArduinoGpio::pinMode(
    std::uint8_t pin,
    GpioMode mode
) {
    const uint8_t arduinoMode =
        (mode == GpioMode::Output)
            ? OUTPUT
            : INPUT;

    ::pinMode(pin, arduinoMode);
}

void ArduinoGpio::digitalWrite(
    std::uint8_t pin,
    GpioLevel level
) {
    const uint8_t arduinoLevel =
        (level == GpioLevel::High)
            ? HIGH
            : LOW;

    ::digitalWrite(pin, arduinoLevel);
}

GpioLevel ArduinoGpio::digitalRead(
    std::uint8_t pin
){
    return ::digitalRead(pin) == HIGH 
    ? GpioLevel::High
    : GpioLevel::Low;
}

#endif
