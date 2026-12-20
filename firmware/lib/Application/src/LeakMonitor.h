#pragma once

#include <cstdint>

#include "ILeakSensor.h"
#include "LeakDebounceFilter.h"
#include "LeakHandlingResult.h"
#include "LeakStatus.h"
#include "ZoneController.h"

struct LeakMonitorUpdate {
    bool statusChanged;
    LeakStatus status;
    bool leakDetected;
    bool valveStateChanged;
    LeakHandlingResult handlingResult;
};

class LeakMonitor {
public:
    LeakMonitor(
        ILeakSensor& leakSensor,
        LeakDebounceFilter& debounceFilter,
        ZoneController& zoneController
    );

    LeakMonitorUpdate poll(std::uint32_t currentTimeMs = 0);

    LeakStatus getConfirmedStatus() const;

private:
    ILeakSensor& leakSensor;
    LeakDebounceFilter& debounceFilter;
    ZoneController& zoneController;
};
