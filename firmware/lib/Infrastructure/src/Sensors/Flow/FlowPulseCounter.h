#pragma once

#include <cstdint>
#include "IGpio.h"
#include "PulseCounter.h"

#if defined(ARDUINO_ARCH_ESP32)

#include <freertos/FreeRTOS.h>
#include <freertos/portmacro.h>

class FlowPulseCounter {
public:
    explicit FlowPulseCounter(IGpio& gpio);

    FlowPulseCounter(const FlowPulseCounter&) = delete;
    FlowPulseCounter& operator=(const FlowPulseCounter&) = delete;

    bool begin(std::uint8_t pin);

    std::uint32_t takePulseCount();

    bool isInitialized() const;

private:
    static void IRAM_ATTR handlePulse(void* argument);

    void  incrementPulseCount();

    IGpio& gpio;
    PulseCounter pulseCounter;

    std::uint8_t pin = 0;


    portMUX_TYPE mux = portMUX_INITIALIZER_UNLOCKED;

    bool initialized = false;
};

#endif