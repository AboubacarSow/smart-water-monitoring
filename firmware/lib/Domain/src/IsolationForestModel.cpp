#include "IsolationForestModel.h"

#include <cmath>

IsolationForestModel::IsolationForestModel(
    double mediumThreshold,
    double highThreshold
)
    : mediumThreshold(mediumThreshold),
      highThreshold(highThreshold) {
}

double IsolationForestModel::evaluateTreePathLength(
    const FlowFeatures& features,
    std::size_t rootIndex
) const {
    std::size_t nodeIndex = rootIndex;
    std::size_t depth = 0;

    // Guard against malformed trees with an upper iteration bound.
    constexpr std::size_t MaxTraversalSteps = 64;

    while (depth < MaxTraversalSteps &&
           nodeIndex < IsolationForestData::NodeCount) {
        const IsolationForestData::TreeNode& node =
            IsolationForestData::Nodes[nodeIndex];

        if (node.featureIndex < 0) {
            return static_cast<double>(depth) +
                static_cast<double>(node.externalPathLength);
        }

        const double value =
            features.at(static_cast<std::size_t>(node.featureIndex));

        if (value <= static_cast<double>(node.splitValue)) {
            nodeIndex = node.leftChild;
        } else {
            nodeIndex = node.rightChild;
        }

        ++depth;
    }

    return static_cast<double>(depth);
}

double IsolationForestModel::score(const FlowFeatures& features) const {
    if (IsolationForestData::TreeCount == 0 ||
        IsolationForestData::NormalizationFactorC <= 0.0) {
        return 0.0;
    }

    double totalPathLength = 0.0;
    for (std::size_t i = 0; i < IsolationForestData::TreeCount; ++i) {
        totalPathLength += evaluateTreePathLength(
            features,
            IsolationForestData::TreeRoots[i]
        );
    }

    const double averageDepth =
        totalPathLength / static_cast<double>(IsolationForestData::TreeCount);

    return std::pow(
        2.0,
        -averageDepth / IsolationForestData::NormalizationFactorC
    );
}

bool IsolationForestModel::isAnomalous(double anomalyScore) const {
    return std::isfinite(anomalyScore) && anomalyScore >= mediumThreshold;
}

AnomalySeverity IsolationForestModel::classify(double anomalyScore) const {
    if (!std::isfinite(anomalyScore) || anomalyScore < mediumThreshold) {
        return AnomalySeverity::None;
    }

    if (anomalyScore >= highThreshold) {
        return AnomalySeverity::High;
    }

    return AnomalySeverity::Medium;
}

double IsolationForestModel::getMediumThreshold() const {
    return mediumThreshold;
}

double IsolationForestModel::getHighThreshold() const {
    return highThreshold;
}
