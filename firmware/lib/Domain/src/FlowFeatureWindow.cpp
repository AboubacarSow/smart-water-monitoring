#include "FlowFeatureWindow.h"

#include <cmath>

bool FlowFeatureWindow::addSample(double flowRateLitersPerMinute) {
    if (!std::isfinite(flowRateLitersPerMinute) ||
        flowRateLitersPerMinute < 0.0) {
        return false;
    }

    samples[writeIndex] = flowRateLitersPerMinute;
    writeIndex = (writeIndex + 1U) % Capacity;

    if (count < Capacity) {
        ++count;
    }

    return true;
}

bool FlowFeatureWindow::isReady() const {
    return count == Capacity;
}

std::size_t FlowFeatureWindow::getSampleCount() const {
    return count;
}

double FlowFeatureWindow::sampleAtChronologicalIndex(
    std::size_t chronologicalIndex
) const {
    if (count < Capacity) {
        return samples[chronologicalIndex];
    }

    const std::size_t physicalIndex =
        (writeIndex + chronologicalIndex) % Capacity;
    return samples[physicalIndex];
}

FlowFeatures FlowFeatureWindow::extractFeatures() const {
    FlowFeatures features;

    if (count == 0) {
        return features;
    }

    double sum = 0.0;
    double maxVal = sampleAtChronologicalIndex(0);
    double minVal = maxVal;

    std::size_t longestRun = 0;
    std::size_t currentRun = 0;

    for (std::size_t i = 0; i < count; ++i) {
        const double v = sampleAtChronologicalIndex(i);
        sum += v;
        if (v > maxVal) {
            maxVal = v;
        }
        if (v < minVal) {
            minVal = v;
        }

        if (v > FlowActiveThresholdLpm) {
            ++currentRun;
            if (currentRun > longestRun) {
                longestRun = currentRun;
            }
        } else {
            currentRun = 0;
        }
    }

    const double n = static_cast<double>(count);
    const double mean = sum / n;

    double varianceSum = 0.0;
    for (std::size_t i = 0; i < count; ++i) {
        const double diff = sampleAtChronologicalIndex(i) - mean;
        varianceSum += diff * diff;
    }

    features.meanFlow = mean;
    features.maxFlow = maxVal;
    features.minFlow = minVal;
    features.stdFlow = std::sqrt(varianceSum / n);
    features.continuousFlowRatio = static_cast<double>(longestRun) / n;

    if (count >= SubWindowSize) {
        double firstSum = 0.0;
        double lastSum = 0.0;
        const std::size_t tailOffset = count - SubWindowSize;

        for (std::size_t i = 0; i < SubWindowSize; ++i) {
            firstSum += sampleAtChronologicalIndex(i);
            lastSum += sampleAtChronologicalIndex(tailOffset + i);
        }

        const double subN = static_cast<double>(SubWindowSize);
        features.flowDelta = std::fabs((lastSum / subN) - (firstSum / subN));
    } else {
        features.flowDelta = 0.0;
    }

    return features;
}

void FlowFeatureWindow::reset() {
    for (std::size_t i = 0; i < Capacity; ++i) {
        samples[i] = 0.0;
    }
    writeIndex = 0;
    count = 0;
}
