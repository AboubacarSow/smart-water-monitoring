#pragma once

#include "IGpio.h"
#include "ILeakSensor.h"
#include "RainSensorPinConfig.h"

class GpioRainSensor final : public ILeakSensor {
public:
    GpioRainSensor(
        IGpio& gpio,
        RainSensorPinConfig config
    );

    void begin();

    LeakStatus readStatus() override;

    bool isInitialized() const;

private:
    IGpio& gpio;
    RainSensorPinConfig config;
    bool initialized = false;
};
