#pragma once

#include <cstddef>

enum class AnomalySeverity {
    None,
    Medium,
    High
};

struct FlowFeatures {
    static constexpr std::size_t FeatureCount = 6;

    double meanFlow = 0.0;
    double maxFlow = 0.0;
    double minFlow = 0.0;
    double stdFlow = 0.0;
    double continuousFlowRatio = 0.0;
    double flowDelta = 0.0;

    double at(std::size_t index) const {
        switch (index) {
            case 0:
                return meanFlow;
            case 1:
                return maxFlow;
            case 2:
                return minFlow;
            case 3:
                return stdFlow;
            case 4:
                return continuousFlowRatio;
            case 5:
                return flowDelta;
            default:
                return 0.0;
        }
    }
};
