#include "LeakDebounceFilter.h"

LeakDebounceFilter::LeakDebounceFilter(
    std::uint8_t requiredConsecutiveSamples
)
    : requiredSamples(
          requiredConsecutiveSamples == 0
              ? 1
              : requiredConsecutiveSamples
      ) {
}

bool LeakDebounceFilter::update(LeakStatus sample) {
    if (sample == confirmedStatus) {
        pendingStatus = sample;
        consecutiveCount = 0;
        return false;
    }

    if (sample == pendingStatus) {
        ++consecutiveCount;
    } else {
        pendingStatus = sample;
        consecutiveCount = 1;
    }

    if (consecutiveCount >= requiredSamples) {
        confirmedStatus = pendingStatus;
        consecutiveCount = 0;
        return true;
    }

    return false;
}

LeakStatus LeakDebounceFilter::getStatus() const {
    return confirmedStatus;
}

bool LeakDebounceFilter::hasConfirmedStatus() const {
    return confirmedStatus != LeakStatus::Unknown;
}

std::uint8_t LeakDebounceFilter::getRequiredSamples() const {
    return requiredSamples;
}

void LeakDebounceFilter::reset() {
    confirmedStatus = LeakStatus::Unknown;
    pendingStatus = LeakStatus::Unknown;
    consecutiveCount = 0;
}
