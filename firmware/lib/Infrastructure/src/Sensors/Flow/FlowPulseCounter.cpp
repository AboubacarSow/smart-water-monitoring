#include "FlowPulseCounter.h"

#if defined(ARDUINO_ARCH_ESP32)

#include <Arduino.h>



FlowPulseCounter::FlowPulseCounter(IGpio& gpio)
    : gpio(gpio)
{
}

bool FlowPulseCounter::begin(std::uint8_t pin)
{
    if (initialized) {
        return false;
    }

    this->pin = pin;

    gpio.pinMode(pin, GpioMode::Input);

    portENTER_CRITICAL(&mux);
    pulseCounter.reset();
    portEXIT_CRITICAL(&mux);

    attachInterruptArg(
        pin,
        handlePulse,
        this,
        RISING
    );

    initialized = true;

    return true;
}

void IRAM_ATTR FlowPulseCounter::handlePulse(void* argument)
{
    auto* instance =
        static_cast<FlowPulseCounter*>(argument);

    if (instance != nullptr) {
        instance->incrementPulseCount();
    }
}

void IRAM_ATTR FlowPulseCounter::incrementPulseCount()
{
    portENTER_CRITICAL_ISR(&mux);
    pulseCounter.increment();
    portEXIT_CRITICAL_ISR(&mux);
}

std::uint32_t FlowPulseCounter::takePulseCount()
{
    portENTER_CRITICAL(&mux);

    const std::uint32_t count =pulseCounter.takeCount();
    


    portEXIT_CRITICAL(&mux);

    return count;
}

bool FlowPulseCounter::isInitialized() const
{
    return initialized;
}

#endif