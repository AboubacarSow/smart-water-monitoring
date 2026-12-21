#include "FlowAnomalyMonitor.h"

FlowAnomalyMonitor::FlowAnomalyMonitor(
    FlowFeatureWindow& featureWindow,
    const IsolationForestModel& model,
    FlowAnomalyMonitorConfig config
)
    : featureWindow(featureWindow),
      model(model),
      config(config) {
    if (this->config.evaluationIntervalSamples == 0) {
        this->config.evaluationIntervalSamples = 1;
    }
    if (this->config.requiredConsecutiveAnomalies == 0) {
        this->config.requiredConsecutiveAnomalies = 1;
    }
}

FlowAnomalyUpdate FlowAnomalyMonitor::observeFlow(
    double flowRateLitersPerMinute,
    std::uint32_t currentTimeMs
) {
    if (!featureWindow.addSample(flowRateLitersPerMinute)) {
        return {false, false, AnomalySeverity::None, lastScore};
    }

    if (!featureWindow.isReady()) {
        return {false, false, AnomalySeverity::None, lastScore};
    }

    if (hasEvaluated) {
        ++samplesSinceLastEvaluation;
        if (samplesSinceLastEvaluation < config.evaluationIntervalSamples) {
            return {false, false, AnomalySeverity::None, lastScore};
        }
    }

    hasEvaluated = true;
    samplesSinceLastEvaluation = 0;

    const FlowFeatures features = featureWindow.extractFeatures();
    const double score = model.score(features);
    const AnomalySeverity severity = model.classify(score);
    lastScore = score;

    if (severity == AnomalySeverity::None) {
        consecutiveAnomalies = 0;
        return {true, false, AnomalySeverity::None, score};
    }

    ++consecutiveAnomalies;

    if (consecutiveAnomalies < config.requiredConsecutiveAnomalies) {
        return {true, false, severity, score};
    }

    const bool cooldownElapsed =
        !hasAlerted ||
        static_cast<std::uint32_t>(currentTimeMs - lastAlertMs) >=
            config.alertCooldownMs;

    if (!cooldownElapsed) {
        return {true, false, severity, score};
    }

    hasAlerted = true;
    lastAlertMs = currentTimeMs;
    consecutiveAnomalies = 0;

    return {true, true, severity, score};
}

double FlowAnomalyMonitor::getLastScore() const {
    return lastScore;
}

std::uint8_t FlowAnomalyMonitor::getConsecutiveAnomalies() const {
    return consecutiveAnomalies;
}

void FlowAnomalyMonitor::reset() {
    featureWindow.reset();
    samplesSinceLastEvaluation = 0;
    consecutiveAnomalies = 0;
    hasEvaluated = false;
    hasAlerted = false;
    lastAlertMs = 0;
    lastScore = 0.0;
}
