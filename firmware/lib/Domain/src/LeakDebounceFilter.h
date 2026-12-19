#pragma once

#include <cstdint>

#include "LeakStatus.h"

class LeakDebounceFilter {
public:
    explicit LeakDebounceFilter(std::uint8_t requiredConsecutiveSamples = 3);

    bool update(LeakStatus sample);

    LeakStatus getStatus() const;
    bool hasConfirmedStatus() const;
    std::uint8_t getRequiredSamples() const;

    void reset();

private:
    std::uint8_t requiredSamples;
    LeakStatus confirmedStatus = LeakStatus::Unknown;
    LeakStatus pendingStatus = LeakStatus::Unknown;
    std::uint8_t consecutiveCount = 0;
};
