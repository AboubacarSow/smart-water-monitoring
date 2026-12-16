
#pragma once

#include <cstdint>

class FlowMeasurement {
public:
    explicit FlowMeasurement(double pulsesPerLiter);

    bool isValid() const;

    bool update(
        std::uint32_t pulseCount,
        std::uint32_t elapsedTimeMs
    );

    double getFlowRateLitersPerMinute() const;
    double getTotalVolumeLiters() const;

    void reset();

private:
    const double pulsesPerLiter;

    double flowRateLitersPerMinute = 0.0;
    double totalVolumeLiters = 0.0;

    bool valid = false;
};
