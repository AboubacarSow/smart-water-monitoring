#include "GpioValveControl.h"

GpioValveControl::GpioValveControl(
    IGpio& gpio,
    ValvePinConfig config
)
    : gpio(gpio),
      config(config) {
}

void GpioValveControl::begin() {
    const GpioLevel inactiveLevel =
        config.activeHigh ? GpioLevel::Low : GpioLevel::High;

    gpio.digitalWrite(config.controlPin, inactiveLevel);
    gpio.pinMode(config.controlPin, GpioMode::Output);
}

bool GpioValveControl::open() {
    setOutput(true);
    return true;
}

bool GpioValveControl::close() {
    setOutput(false);
    return true;
}

void GpioValveControl::setOutput(bool energized) {
    const GpioLevel outputLevel =
        (energized == config.activeHigh)
            ? GpioLevel::High
            : GpioLevel::Low;

    gpio.digitalWrite(config.controlPin, outputLevel);
}