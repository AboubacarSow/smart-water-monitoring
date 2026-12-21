#pragma once

#include <cstdint>

#include "FlowAnomalyMonitorConfig.h"
#include "FlowFeatureWindow.h"
#include "IsolationForestModel.h"

struct FlowAnomalyUpdate {
    bool evaluated;
    bool anomalyDetected;
    AnomalySeverity severity;
    double score;
};

// Advisory-only flow anomaly monitor: intentionally has no actuator or
// ZoneController dependency so AI detections only report alerts and never
// trigger automatic valve shutoff or safety lockout.
class FlowAnomalyMonitor {
public:
    FlowAnomalyMonitor(
        FlowFeatureWindow& featureWindow,
        const IsolationForestModel& model,
        FlowAnomalyMonitorConfig config = {}
    );

    FlowAnomalyUpdate observeFlow(
        double flowRateLitersPerMinute,
        std::uint32_t currentTimeMs
    );

    double getLastScore() const;
    std::uint8_t getConsecutiveAnomalies() const;

    void reset();

private:
    FlowFeatureWindow& featureWindow;
    const IsolationForestModel& model;
    FlowAnomalyMonitorConfig config;

    std::uint8_t samplesSinceLastEvaluation = 0;
    std::uint8_t consecutiveAnomalies = 0;
    bool hasEvaluated = false;
    bool hasAlerted = false;
    std::uint32_t lastAlertMs = 0;
    double lastScore = 0.0;
};
