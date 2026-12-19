#include "GpioRainSensor.h"

GpioRainSensor::GpioRainSensor(
    IGpio& gpio,
    RainSensorPinConfig config
)
    : gpio(gpio),
      config(config) {
}

void GpioRainSensor::begin() {
    gpio.pinMode(config.digitalPin, GpioMode::Input);
    initialized = true;
}

LeakStatus GpioRainSensor::readStatus() {
    if (!initialized) {
        return LeakStatus::Unknown;
    }

    const GpioLevel level = gpio.digitalRead(config.digitalPin);
    const bool isWet = config.activeLow
        ? (level == GpioLevel::Low)
        : (level == GpioLevel::High);

    return isWet ? LeakStatus::Wet : LeakStatus::Dry;
}

bool GpioRainSensor::isInitialized() const {
    return initialized;
}
