#pragma once

#include <cstdint>

class PulseCounter {
public:
    void increment();

    void increment(std::uint32_t count);

    std::uint32_t takeCount();

    std::uint32_t getCount() const;

    void reset();

private:
    std::uint32_t pulseCount = 0;
};