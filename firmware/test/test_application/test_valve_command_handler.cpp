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
    zone1.setLeakStatus(LeakStatus::Dry);
    zone1.setActuatorStatus(ActuatorStatus::Healthy);
    SafetyManager safetyManager;
    CommandTestValveControl valve1;
    ZoneController controller1(zone1, safetyManager, valve1);
    ValveCommandHandler handler(
        "device-1",
        "zone-1",
        controller1
    );

    const ValveCommandResult result =
        handler.handle("device-1", "zone-1", "Open");

    TEST_ASSERT_TRUE(result.succeeded);
    TEST_ASSERT_EQUAL(1, valve1.openCalls);
    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Open),
        static_cast<int>(zone1.getValveState())
    );
}

void test_commands_for_unavailable_zone_are_rejected() {
    Zone zone1(ZoneId::Zone1);
    SafetyManager safetyManager;
    CommandTestValveControl valve1;
    ZoneController controller1(zone1, safetyManager, valve1);
    ValveCommandHandler handler(
        "device-1",
        "zone-1",
        controller1
    );

    const ValveCommandResult result =
        handler.handle("device-1", "zone-2", "Closed");

    TEST_ASSERT_FALSE(result.succeeded);
    TEST_ASSERT_EQUAL(0, valve1.closeCalls);
}

void test_mismatched_device_does_not_operate_valves() {
    Zone zone1(ZoneId::Zone1);
    SafetyManager safetyManager;
    CommandTestValveControl valve1;
    ZoneController controller1(zone1, safetyManager, valve1);
    ValveCommandHandler handler(
        "device-1",
        "zone-1",
        controller1
    );

    const ValveCommandResult result =
        handler.handle("other-device", "zone-1", "Open");

    TEST_ASSERT_FALSE(result.succeeded);
    TEST_ASSERT_EQUAL(0, valve1.openCalls);
}

void test_unknown_zone_and_target_state_are_rejected() {
    Zone zone1(ZoneId::Zone1);
    SafetyManager safetyManager;
    CommandTestValveControl valve1;
    ZoneController controller1(zone1, safetyManager, valve1);
    ValveCommandHandler handler(
        "device-1",
        "zone-1",
        controller1
    );

    const ValveCommandResult unknownZone =
        handler.handle("device-1", "zone-3", "Open");
    const ValveCommandResult unknownState =
        handler.handle("device-1", "zone-1", "Toggle");

    TEST_ASSERT_FALSE(unknownZone.succeeded);
    TEST_ASSERT_FALSE(unknownState.succeeded);
    TEST_ASSERT_EQUAL(0, valve1.openCalls);
}

void test_lockout_reset_requires_dry_sensor_and_keeps_valve_closed() {
    Zone zone1(ZoneId::Zone1);
    zone1.setState(ZoneState::Lockout);
    zone1.setLeakStatus(LeakStatus::Wet);
    SafetyManager safetyManager;
    CommandTestValveControl valve1;
    ZoneController controller1(zone1, safetyManager, valve1);
    ValveCommandHandler handler("device-1", "zone-1", controller1);

    TEST_ASSERT_EQUAL_STRING(
        "Leak sensor is not dry",
        handler.handleSafetyCommand("device-1", "zone-1", "ResetLockout").reason
    );
    zone1.setLeakStatus(LeakStatus::Dry);
    TEST_ASSERT_TRUE(
        handler.handleSafetyCommand("device-1", "zone-1", "ResetLockout").succeeded
    );
    TEST_ASSERT_TRUE(zone1.getState() == ZoneState::SafeClosed);
    TEST_ASSERT_EQUAL(0, valve1.openCalls);
    TEST_ASSERT_EQUAL_STRING(
        "Zone is not locked out",
        handler.handleSafetyCommand("device-1", "zone-1", "ResetLockout").reason
    );
    TEST_ASSERT_FALSE(
        handler.handleSafetyCommand("device-1", "zone-1", "Other").succeeded
    );
}

void test_continued_flow_faults_valve_until_recovery_is_verified() {
    Zone zone1(ZoneId::Zone1);
    zone1.setLeakStatus(LeakStatus::Dry);
    zone1.setActuatorStatus(ActuatorStatus::Healthy);
    zone1.setValveState(ValveState::Open);
    SafetyManager safetyManager;
    CommandTestValveControl valve1;
    ZoneController controller1(zone1, safetyManager, valve1, {5000, 5, 2});
    ValveCommandHandler handler("device-1", "zone-1", controller1);

    controller1.observeFlowSample(50, 1000);
    controller1.requestClose(1100);
    controller1.observeFlowSample(50, 2000);
    TEST_ASSERT_TRUE(zone1.getActuatorStatus() == ActuatorStatus::Healthy);
    controller1.observeFlowSample(50, 6100);
    TEST_ASSERT_TRUE(zone1.getActuatorStatus() == ActuatorStatus::Fault);
    TEST_ASSERT_FALSE(
        handler.handle("device-1", "zone-1", "Open", 6200).succeeded
    );

    // The flow has stopped by itself; recovery must still be possible.
    controller1.observeFlowSample(0, 7000);
    TEST_ASSERT_TRUE(
        handler.handleSafetyCommand(
            "device-1", "zone-1", "RecoverActuator", 7100
        ).succeeded
    );
    TEST_ASSERT_TRUE(controller1.isActuatorRecoveryPending());
    controller1.observeFlowSample(0, 8000);
    controller1.observeFlowSample(0, 9000);
    TEST_ASSERT_TRUE(zone1.getActuatorStatus() == ActuatorStatus::Fault);
    controller1.observeFlowSample(0, 10000);
    TEST_ASSERT_TRUE(zone1.getActuatorStatus() == ActuatorStatus::Healthy);
    TEST_ASSERT_FALSE(controller1.isActuatorRecoveryPending());
}

void run_valve_command_handler_tests() {
    RUN_TEST(test_lockout_reset_requires_dry_sensor_and_keeps_valve_closed);
    RUN_TEST(test_continued_flow_faults_valve_until_recovery_is_verified);
    RUN_TEST(test_open_command_routes_to_configured_zone);
    RUN_TEST(test_commands_for_unavailable_zone_are_rejected);
    RUN_TEST(test_mismatched_device_does_not_operate_valves);
    RUN_TEST(test_unknown_zone_and_target_state_are_rejected);
}
