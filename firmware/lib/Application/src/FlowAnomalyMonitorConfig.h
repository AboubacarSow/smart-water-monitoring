#pragma once

#include <cstdint>

struct FlowAnomalyMonitorConfig {
    std::uint8_t evaluationIntervalSamples = 5;
    std::uint8_t requiredConsecutiveAnomalies = 3;
    std::uint32_t alertCooldownMs = 60000;
};
