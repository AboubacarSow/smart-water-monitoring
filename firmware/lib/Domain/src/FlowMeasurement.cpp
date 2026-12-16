
#include "FlowMeasurement.h"

#include <cmath>

FlowMeasurement::FlowMeasurement(double pulsesPerLiter)
    : pulsesPerLiter(pulsesPerLiter),
      valid(
          std::isfinite(pulsesPerLiter) &&
          pulsesPerLiter > 0.0
      ) {
}

bool FlowMeasurement::isValid() const {
    return valid;
}

bool FlowMeasurement::update(
    std::uint32_t pulseCount,
    std::uint32_t elapsedTimeMs
) {
    if (!valid || elapsedTimeMs == 0) {
        return false;
    }

    const double intervalVolumeLiters =
        static_cast<double>(pulseCount) / pulsesPerLiter;

    const double newTotalVolume =
        totalVolumeLiters + intervalVolumeLiters;

    const double newFlowRate =
        intervalVolumeLiters * 60000.0 /
        static_cast<double>(elapsedTimeMs);

    if (!std::isfinite(newTotalVolume) ||
        !std::isfinite(newFlowRate)) {
        return false;
    }

    totalVolumeLiters = newTotalVolume;
    flowRateLitersPerMinute = newFlowRate;

    return true;
}

double FlowMeasurement::getFlowRateLitersPerMinute() const {
    return flowRateLitersPerMinute;
}

double FlowMeasurement::getTotalVolumeLiters() const {
    return totalVolumeLiters;
}

void FlowMeasurement::reset() {
    flowRateLitersPerMinute = 0.0;
    totalVolumeLiters = 0.0;
}
