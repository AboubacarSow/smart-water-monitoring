#pragma once

#include "FlowFeatures.h"
#include "IsolationForestModelData.h"

class IsolationForestModel {
public:
    explicit IsolationForestModel(
        double mediumThreshold = IsolationForestData::MediumSeverityThreshold,
        double highThreshold = IsolationForestData::HighSeverityThreshold
    );

    double score(const FlowFeatures& features) const;

    bool isAnomalous(double anomalyScore) const;

    AnomalySeverity classify(double anomalyScore) const;

    double getMediumThreshold() const;
    double getHighThreshold() const;

private:
    double evaluateTreePathLength(
        const FlowFeatures& features,
        std::size_t rootIndex
    ) const;

    double mediumThreshold;
    double highThreshold;
};
