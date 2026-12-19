#include <unity.h>
#include <cstdint>
#include <unordered_map>
#include <vector>

#include "Sensors/Leak/GpioLeakSensor.h"

namespace {

struct LeakGpioCall {
    bool isPinMode;
    std::uint8_t pin;
    GpioMode mode;
};

class LeakSensorFakeGpio final : public IGpio {
public:
    std::vector<LeakGpioCall> calls;
    std::unordered_map<std::uint8_t, GpioLevel> pinLevels;

    void setPinLevel(std::uint8_t pin, GpioLevel level) {
        pinLevels[pin] = level;
    }

    void pinMode(std::uint8_t pin, GpioMode mode) override {
        calls.push_back({true, pin, mode});
    }

    void digitalWrite(std::uint8_t pin, GpioLevel level) override {
        pinLevels[pin] = level;
    }

    GpioLevel digitalRead(std::uint8_t pin) override {
        calls.push_back({false, pin, GpioMode::Input});
        auto it = pinLevels.find(pin);
        return it != pinLevels.end() ? it->second : GpioLevel::High;
    }
};

}

void test_Leak_sensor_returns_unknown_before_begin() {
    LeakSensorFakeGpio gpio;
    GpioLeakSensor sensor(gpio, {34, true});

    TEST_ASSERT_FALSE(sensor.isInitialized());
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Unknown),
        static_cast<int>(sensor.readStatus())
    );
    TEST_ASSERT_EQUAL(0, gpio.calls.size());
}

void test_Leak_sensor_begin_configures_pin_34_as_input() {
    LeakSensorFakeGpio gpio;
    GpioLeakSensor sensor(gpio, {34, true});

    sensor.begin();

    TEST_ASSERT_TRUE(sensor.isInitialized());
    TEST_ASSERT_EQUAL(1, gpio.calls.size());
    TEST_ASSERT_TRUE(gpio.calls[0].isPinMode);
    TEST_ASSERT_EQUAL_UINT8(34, gpio.calls[0].pin);
    TEST_ASSERT_EQUAL(
        static_cast<int>(GpioMode::Input),
        static_cast<int>(gpio.calls[0].mode)
    );
}

void test_active_low_Leak_sensor_maps_low_to_wet_and_high_to_dry() {
    LeakSensorFakeGpio gpio;
    GpioLeakSensor sensor(gpio, {34, true});
    sensor.begin();

    gpio.setPinLevel(34, GpioLevel::High);
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Dry),
        static_cast<int>(sensor.readStatus())
    );

    gpio.setPinLevel(34, GpioLevel::Low);
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Wet),
        static_cast<int>(sensor.readStatus())
    );
}

void test_active_high_Leak_sensor_maps_high_to_wet_and_low_to_dry() {
    LeakSensorFakeGpio gpio;
    GpioLeakSensor sensor(gpio, {34, false});
    sensor.begin();

    gpio.setPinLevel(34, GpioLevel::Low);
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Dry),
        static_cast<int>(sensor.readStatus())
    );

    gpio.setPinLevel(34, GpioLevel::High);
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Wet),
        static_cast<int>(sensor.readStatus())
    );
}

void run_gpio_Leak_sensor_tests() {
    RUN_TEST(test_Leak_sensor_returns_unknown_before_begin);
    RUN_TEST(test_Leak_sensor_begin_configures_pin_34_as_input);
    RUN_TEST(test_active_low_Leak_sensor_maps_low_to_wet_and_high_to_dry);
    RUN_TEST(test_active_high_Leak_sensor_maps_high_to_wet_and_low_to_dry);
}
