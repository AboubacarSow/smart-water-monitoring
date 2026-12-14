#include <unity.h>

#include "Network/Mqtt/ValveCommandHandler.h"

class CommandTestValveControl : public IValveControl {
public:
    bool openResult = true;
    bool closeResult = true;
    int openCalls = 0;
    int closeCalls = 0;

    bool open() override {
        ++openCalls;
        return openResult;
    }

    bool close() override {
        ++closeCalls;
        return closeResult;
    }
};

void test_open_command_routes_to_configured_zone() {
    Zone zone1(ZoneId::Zone1);
    Zone zone2(ZoneId::Zone2);
    zone1.setLeakStatus(LeakStatus::Dry);
    zone1.setActuatorStatus(ActuatorStatus::Healthy);
    SafetyManager safetyManager;
    CommandTestValveControl valve1;
    CommandTestValveControl valve2;
    ZoneController controller1(zone1, safetyManager, valve1);
    ZoneController controller2(zone2, safetyManager, valve2);
    ValveCommandHandler handler(
        "device-1",
        "zone-1",
        controller1,
        "zone-2",
        controller2
    );

    const ValveCommandResult result =
        handler.handle("device-1", "zone-1", "Open");

    TEST_ASSERT_TRUE(result.succeeded);
    TEST_ASSERT_EQUAL(1, valve1.openCalls);
    TEST_ASSERT_EQUAL(0, valve2.openCalls);
    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Open),
        static_cast<int>(zone1.getValveState())
    );
}

void test_close_command_routes_to_second_zone() {
    Zone zone1(ZoneId::Zone1);
    Zone zone2(ZoneId::Zone2);
    SafetyManager safetyManager;
    CommandTestValveControl valve1;
    CommandTestValveControl valve2;
    ZoneController controller1(zone1, safetyManager, valve1);
    ZoneController controller2(zone2, safetyManager, valve2);
    ValveCommandHandler handler(
        "device-1",
        "zone-1",
        controller1,
        "zone-2",
        controller2
    );

    const ValveCommandResult result =
        handler.handle("device-1", "zone-2", "Closed");

    TEST_ASSERT_TRUE(result.succeeded);
    TEST_ASSERT_EQUAL(0, valve1.closeCalls);
    TEST_ASSERT_EQUAL(1, valve2.closeCalls);
    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Closed),
        static_cast<int>(zone2.getValveState())
    );
}

void test_mismatched_device_does_not_operate_valves() {
    Zone zone1(ZoneId::Zone1);
    Zone zone2(ZoneId::Zone2);
    SafetyManager safetyManager;
    CommandTestValveControl valve1;
    CommandTestValveControl valve2;
    ZoneController controller1(zone1, safetyManager, valve1);
    ZoneController controller2(zone2, safetyManager, valve2);
    ValveCommandHandler handler(
        "device-1",
        "zone-1",
        controller1,
        "zone-2",
        controller2
    );

    const ValveCommandResult result =
        handler.handle("other-device", "zone-1", "Open");

    TEST_ASSERT_FALSE(result.succeeded);
    TEST_ASSERT_EQUAL(0, valve1.openCalls);
    TEST_ASSERT_EQUAL(0, valve2.openCalls);
}

void test_unknown_zone_and_target_state_are_rejected() {
    Zone zone1(ZoneId::Zone1);
    Zone zone2(ZoneId::Zone2);
    SafetyManager safetyManager;
    CommandTestValveControl valve1;
    CommandTestValveControl valve2;
    ZoneController controller1(zone1, safetyManager, valve1);
    ZoneController controller2(zone2, safetyManager, valve2);
    ValveCommandHandler handler(
        "device-1",
        "zone-1",
        controller1,
        "zone-2",
        controller2
    );

    const ValveCommandResult unknownZone =
        handler.handle("device-1", "zone-3", "Open");
    const ValveCommandResult unknownState =
        handler.handle("device-1", "zone-1", "Toggle");

    TEST_ASSERT_FALSE(unknownZone.succeeded);
    TEST_ASSERT_FALSE(unknownState.succeeded);
    TEST_ASSERT_EQUAL(0, valve1.openCalls);
    TEST_ASSERT_EQUAL(0, valve2.openCalls);
}

void run_valve_command_handler_tests() {
    RUN_TEST(test_open_command_routes_to_configured_zone);
    RUN_TEST(test_close_command_routes_to_second_zone);
    RUN_TEST(test_mismatched_device_does_not_operate_valves);
    RUN_TEST(test_unknown_zone_and_target_state_are_rejected);
}
