#include "PulseCounter.h"

void PulseCounter::increment()
{
    pulseCount= pulseCount + 1;
}

void PulseCounter::increment(std::uint32_t count)
{
    pulseCount= pulseCount + count;
}

std::uint32_t PulseCounter::takeCount()
{
    const std::uint32_t count = pulseCount;
    pulseCount = 0;

    return count;
}

std::uint32_t PulseCounter::getCount() const
{
    return pulseCount;
}

void PulseCounter::reset()
{
    pulseCount = 0;
}