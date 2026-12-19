#include "GpioLeakSensor.h"

GpioLeakSensor::GpioLeakSensor(
    IGpio& gpio,
    LeakSensorPinConfig config
)
    : gpio(gpio),
      config(config) {
}

void GpioLeakSensor::begin() {
    gpio.pinMode(config.digitalPin, GpioMode::Input);
    initialized = true;
}

LeakStatus GpioLeakSensor::readStatus() {
    if (!initialized) {
        return LeakStatus::Unknown;
    }

    const GpioLevel level = gpio.digitalRead(config.digitalPin);
    const bool isWet = config.activeLow
        ? (level == GpioLevel::Low)
        : (level == GpioLevel::High);

    return isWet ? LeakStatus::Wet : LeakStatus::Dry;
}

bool GpioLeakSensor::isInitialized() const {
    return initialized;
}
