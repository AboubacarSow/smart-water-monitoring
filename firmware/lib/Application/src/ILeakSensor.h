#pragma once

#include "LeakStatus.h"

class ILeakSensor {
public:
    virtual ~ILeakSensor() = default;

    virtual LeakStatus readStatus() = 0;
};
