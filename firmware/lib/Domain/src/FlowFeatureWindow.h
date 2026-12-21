#pragma once

#include <cstddef>

#include "FlowFeatures.h"
#include "IsolationForestModelData.h"

class FlowFeatureWindow {
public:
    static constexpr std::size_t Capacity = IsolationForestData::WindowSize;
    static constexpr std::size_t SubWindowSize =
        IsolationForestData::SubWindowSize;
    static constexpr double FlowActiveThresholdLpm =
        IsolationForestData::FlowActiveThresholdLpm;

    bool addSample(double flowRateLitersPerMinute);

    bool isReady() const;
    std::size_t getSampleCount() const;

    FlowFeatures extractFeatures() const;

    void reset();

private:
    double sampleAtChronologicalIndex(std::size_t chronologicalIndex) const;

    double samples[Capacity] = {};
    std::size_t writeIndex = 0;
    std::size_t count = 0;
};
