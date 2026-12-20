#include "LeakMonitor.h"

LeakMonitor::LeakMonitor(
    ILeakSensor& leakSensor,
    LeakDebounceFilter& debounceFilter,
    ZoneController& zoneController
)
    : leakSensor(leakSensor),
      debounceFilter(debounceFilter),
      zoneController(zoneController) {
}

LeakMonitorUpdate LeakMonitor::poll(std::uint32_t currentTimeMs) {
    const LeakStatus rawStatus = leakSensor.readStatus();

    if (!debounceFilter.update(rawStatus)) {
        return {
            false,
            debounceFilter.getStatus(),
            false,
            false,
            LeakHandlingResult::NoClosureRequired
        };
    }

    const LeakStatus confirmedStatus = debounceFilter.getStatus();
    const ValveState previousValveState = zoneController.getValveState();
    const LeakHandlingResult handlingResult =
        zoneController.handleLeakStatusUpdate(confirmedStatus, currentTimeMs);
    const bool valveStateChanged =
        zoneController.getValveState() != previousValveState;
    const bool leakDetected = (confirmedStatus == LeakStatus::Wet);

    return {
        true,
        confirmedStatus,
        leakDetected,
        valveStateChanged,
        handlingResult
    };
}

LeakStatus LeakMonitor::getConfirmedStatus() const {
    return debounceFilter.getStatus();
}
