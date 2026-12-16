#include <unity.h>
#include <vector>
#include <unordered_map>
#include <cstdint>

#include "Actuators/GpioValveControl.h"

enum class GpioOperationType {
    PinMode,
    DigitalWrite,
    DigitalRead
};

struct GpioOperation {
    GpioOperationType type;
    std::uint8_t pin;
    GpioMode mode;
    GpioLevel level;
};

class FakeGpio final : public IGpio {
public:
    std::vector<GpioOperation> operations;
    std::unordered_map<std::uint8_t, GpioLevel> pinStates;

    void setPinState(std::uint8_t pin, GpioLevel level) {
        pinStates[pin] = level;
    }

    void pinMode(std::uint8_t pin, GpioMode mode) override {
        operations.push_back({
            GpioOperationType::PinMode,
            pin,
            mode,
            GpioLevel::Low
        });
    }

    void digitalWrite(std::uint8_t pin, GpioLevel level) override {
        setPinState(pin,level);
        operations.push_back({
            GpioOperationType::DigitalWrite,
            pin,
            GpioMode::Input,
            level
        });
    }

    GpioLevel digitalRead(std::uint8_t pin) override{
       auto it = pinStates.find(pin);
        GpioLevel currentLevel = (it != pinStates.end()) ? it->second : GpioLevel::Low;

        operations.push_back({
            GpioOperationType::DigitalRead,
            pin,
            GpioMode::Input,
            currentLevel
        });

        return currentLevel; 
    }
};


void test_active_high_initialization() {
    FakeGpio gpio;

    GpioValveControl valve(
        gpio,
        {18, true}
    );

    valve.begin();

    TEST_ASSERT_EQUAL(2, gpio.operations.size());

    TEST_ASSERT_EQUAL(
        GpioOperationType::DigitalWrite,
        gpio.operations[0].type
    );

    TEST_ASSERT_EQUAL_UINT8(18, gpio.operations[0].pin);
    TEST_ASSERT_EQUAL(GpioLevel::Low, gpio.operations[0].level);

    TEST_ASSERT_EQUAL(
        GpioOperationType::PinMode,
        gpio.operations[1].type
    );

    TEST_ASSERT_EQUAL_UINT8(18, gpio.operations[1].pin);
    TEST_ASSERT_EQUAL(GpioMode::Output, gpio.operations[1].mode);
}

void test_active_low_initialization() {
    FakeGpio gpio;

    GpioValveControl valve(
        gpio,
        {19, false}
    );

    valve.begin();

    TEST_ASSERT_EQUAL(2, gpio.operations.size());

    TEST_ASSERT_EQUAL(GpioLevel::High, gpio.operations[0].level);
    TEST_ASSERT_EQUAL(GpioMode::Output, gpio.operations[1].mode);
}


void test_active_high_open_and_close() {
    FakeGpio gpio;

    GpioValveControl valve(gpio, {18, true});

    valve.begin();

    TEST_ASSERT_TRUE(valve.open());
    TEST_ASSERT_TRUE(valve.close());

    TEST_ASSERT_EQUAL(4, gpio.operations.size());

    TEST_ASSERT_EQUAL(GpioLevel::High, gpio.operations[2].level);
    TEST_ASSERT_EQUAL(GpioLevel::Low, gpio.operations[3].level);
}

void test_active_low_open_and_close() {
    FakeGpio gpio;

    GpioValveControl valve(gpio, {19, false});

    valve.begin();

    TEST_ASSERT_TRUE(valve.open());
    TEST_ASSERT_TRUE(valve.close());

    TEST_ASSERT_EQUAL(4, gpio.operations.size());

    TEST_ASSERT_EQUAL(GpioLevel::Low, gpio.operations[2].level);
    TEST_ASSERT_EQUAL(GpioLevel::High, gpio.operations[3].level);
}


void run_gpio_valve_control_tests(){
    
    RUN_TEST(test_active_high_initialization);
    RUN_TEST(test_active_low_initialization);
    RUN_TEST(test_active_high_open_and_close);
    RUN_TEST(test_active_low_open_and_close);
}
