#pragma once

#include "IGpio.h"
#include "ILeakSensor.h"
#include "LeakSensorPinConfig.h"

class GpioLeakSensor final : public ILeakSensor {
public:
    GpioLeakSensor(
        IGpio& gpio,
        LeakSensorPinConfig config
    );

    void begin();

    LeakStatus readStatus() override;

    bool isInitialized() const;

private:
    IGpio& gpio;
    LeakSensorPinConfig config;
    bool initialized = false;
};
