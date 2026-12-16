#pragma once

#include "IValveControl.h"
#include "ValvePinConfig.h"
#include "../IGpio.h"

class GpioValveControl final : public IValveControl {
public:
    GpioValveControl(
        IGpio& gpio,
        ValvePinConfig config
    );

    void begin();

    bool open() override;
    bool close() override;

private:
    IGpio& gpio;
    ValvePinConfig config;

    void setOutput(bool energized);
};