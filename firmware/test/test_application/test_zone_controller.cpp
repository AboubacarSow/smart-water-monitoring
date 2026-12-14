#include <unity.h>

#include "ZoneController.h"
#include "CloseRequestResult.h"

class MockValveControl : public IValveControl {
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

namespace{

    SafetyManager safetyManager;
}

void test_wet_sensor_closes_valve_and_enters_lockout() {
    Zone zone(ZoneId::Zone1);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const LeakHandlingResult result =
        controller.handleLeakStatusUpdate(LeakStatus::Wet);

    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakHandlingResult::ClosureApplied),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Closed),
        static_cast<int>(zone.getValveState())
    );

    TEST_ASSERT_EQUAL(1, valve.closeCalls);
}

void test_failed_closure_enters_lockout_and_marks_actuator_fault() {
    Zone zone(ZoneId::Zone1);
    zone.setValveState(ValveState::Open);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    MockValveControl valve;
    valve.closeResult = false;

    ZoneController controller(zone, safetyManager, valve);

    const LeakHandlingResult result =
        controller.handleLeakStatusUpdate(LeakStatus::Wet);

    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakHandlingResult::ClosureFailed),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Fault),
        static_cast<int>(zone.getActuatorStatus())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Open),
        static_cast<int>(zone.getValveState())
    );
}

void test_unknown_sensor_also_triggers_closure() {
    Zone zone(ZoneId::Zone1);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    controller.handleLeakStatusUpdate(LeakStatus::Unknown);

    TEST_ASSERT_EQUAL(1, valve.closeCalls);

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );
}

void test_dry_sensor_does_not_clear_existing_lockout() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Wet);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const LeakHandlingResult result =
        controller.handleLeakStatusUpdate(LeakStatus::Dry);

    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakHandlingResult::NoClosureRequired),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );

    TEST_ASSERT_EQUAL(0, valve.closeCalls);
}

void test_unsafe_update_reasserts_closure_even_when_valve_is_closed() {
    Zone zone(ZoneId::Zone1);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    controller.handleLeakStatusUpdate(LeakStatus::Wet);

    TEST_ASSERT_EQUAL(1, valve.closeCalls);
}

void test_open_request_is_rejected_without_driver_calls() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const OpenRequestResult result = controller.requestOpen();

    TEST_ASSERT_EQUAL(
        static_cast<int>(OpenRequestResult::Rejected),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(0, valve.openCalls);
    TEST_ASSERT_EQUAL(0, valve.closeCalls);
}

void test_open_request_succeeds_and_updates_valve_state() {
    Zone zone(ZoneId::Zone1);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const OpenRequestResult result = controller.requestOpen();

    TEST_ASSERT_EQUAL(
        static_cast<int>(OpenRequestResult::Opened),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Open),
        static_cast<int>(zone.getValveState())
    );

    TEST_ASSERT_EQUAL(1, valve.openCalls);
    TEST_ASSERT_EQUAL(0, valve.closeCalls);
}

void test_open_failure_triggers_defensive_closure() {
    Zone zone(ZoneId::Zone1);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    MockValveControl valve;
    valve.openResult = false;
    valve.closeResult = true;

    ZoneController controller(zone, safetyManager, valve);

    const OpenRequestResult result = controller.requestOpen();

    TEST_ASSERT_EQUAL(
        static_cast<int>(OpenRequestResult::OpeningFailedClosed),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Closed),
        static_cast<int>(zone.getValveState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Fault),
        static_cast<int>(zone.getActuatorStatus())
    );

    TEST_ASSERT_EQUAL(1, valve.openCalls);
    TEST_ASSERT_EQUAL(1, valve.closeCalls);
}

void test_open_and_defensive_closure_failure_preserves_previous_valve_state() {
    Zone zone(ZoneId::Zone1);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Healthy);
    zone.setValveState(ValveState::Closed);

    MockValveControl valve;
    valve.openResult = false;
    valve.closeResult = false;

    ZoneController controller(zone, safetyManager, valve);

    const OpenRequestResult result = controller.requestOpen();

    TEST_ASSERT_EQUAL(
        static_cast<int>(OpenRequestResult::OpeningFailedClosureFailed),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Closed),
        static_cast<int>(zone.getValveState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Fault),
        static_cast<int>(zone.getActuatorStatus())
    );

    TEST_ASSERT_EQUAL(1, valve.openCalls);
    TEST_ASSERT_EQUAL(1, valve.closeCalls);
}

void test_open_failure_does_not_change_safe_closed_zone_state() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::SafeClosed);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    MockValveControl valve;
    valve.openResult = false;
    valve.closeResult = true;

    ZoneController controller(zone, safetyManager, valve);

    controller.requestOpen();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::SafeClosed),
        static_cast<int>(zone.getState())
    );
}

void test_successful_defensive_closure_does_not_clear_actuator_fault() {
    Zone zone(ZoneId::Zone1);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    MockValveControl valve;
    valve.openResult = false;
    valve.closeResult = true;

    ZoneController controller(zone, safetyManager, valve);

    controller.requestOpen();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Fault),
        static_cast<int>(zone.getActuatorStatus())
    );
}


// Request lockout reset
void test_reset_rejected_when_zone_is_not_in_lockout() {
    Zone zone(ZoneId::Zone1);
    zone.setLeakStatus(LeakStatus::Dry);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestLockoutReset();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ResetLockoutResult::Rejected),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(0, valve.closeCalls);
}

void test_reset_rejected_when_leak_is_not_dry() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Wet);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestLockoutReset();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ResetLockoutResult::Rejected),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(0, valve.closeCalls);
    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );
}

void test_successful_reset_transitions_zone_to_safe_closed() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Dry);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestLockoutReset();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ResetLockoutResult::ResetSucceeded),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::SafeClosed),
        static_cast<int>(zone.getState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Closed),
        static_cast<int>(zone.getValveState())
    );

    TEST_ASSERT_EQUAL(1, valve.closeCalls);
    TEST_ASSERT_EQUAL(0, valve.openCalls);
}

void test_failed_reset_closure_preserves_lockout() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setValveState(ValveState::Open);

    MockValveControl valve;
    valve.closeResult = false;

    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestLockoutReset();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ResetLockoutResult::ClosureFailed),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Open),
        static_cast<int>(zone.getValveState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Fault),
        static_cast<int>(zone.getActuatorStatus())
    );

    TEST_ASSERT_EQUAL(1, valve.closeCalls);
}

void test_successful_reset_does_not_clear_actuator_fault() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Fault);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    controller.requestLockoutReset();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::SafeClosed),
        static_cast<int>(zone.getState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Fault),
        static_cast<int>(zone.getActuatorStatus())
    );
}

void test_actuator_recovery_rejected_when_actuator_is_healthy() {
    Zone zone(ZoneId::Zone1);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestActuatorRecovery();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorRecoveryResult::Rejected),
        static_cast<int>(result)
    );
}

void test_actuator_recovery_rejected_when_actuator_outside_faulty() {
    Zone zone(ZoneId::Zone1);
    zone.setActuatorStatus(ActuatorStatus::Unknown);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestActuatorRecovery();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorRecoveryResult::Rejected),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(0, valve.openCalls);
    TEST_ASSERT_EQUAL(0, valve.closeCalls);
}
void test_actuator_recovery_changes_fault_to_healthy() {
    Zone zone(ZoneId::Zone1);
    zone.setActuatorStatus(ActuatorStatus::Fault);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestActuatorRecovery();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorRecoveryResult::RecoveryAccepted),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Healthy),
        static_cast<int>(zone.getActuatorStatus())
    );

    TEST_ASSERT_EQUAL(0, valve.openCalls);
    TEST_ASSERT_EQUAL(0, valve.closeCalls);
}

void test_actuator_recovery_does_not_clear_leak_lockout() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Wet);
    zone.setActuatorStatus(ActuatorStatus::Fault);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    controller.requestActuatorRecovery();

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Healthy),
        static_cast<int>(zone.getActuatorStatus())
    );

    TEST_ASSERT_EQUAL(0, valve.openCalls);
    TEST_ASSERT_EQUAL(0, valve.closeCalls);
}


void test_close_request_succeeds_and_updates_valve_state() {
    Zone zone(ZoneId::Zone1);
    zone.setValveState(ValveState::Open);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestClose();

    TEST_ASSERT_EQUAL(
        static_cast<int>(CloseRequestResult::Closed),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Closed),
        static_cast<int>(zone.getValveState())
    );

    TEST_ASSERT_EQUAL(1, valve.closeCalls);
    TEST_ASSERT_EQUAL(0, valve.openCalls);
}

void test_close_request_failure_marks_actuator_fault() {
    Zone zone(ZoneId::Zone1);
    zone.setValveState(ValveState::Open);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    MockValveControl valve;
    valve.closeResult = false;

    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestClose();

    TEST_ASSERT_EQUAL(
        static_cast<int>(CloseRequestResult::ClosureFailed),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Fault),
        static_cast<int>(zone.getActuatorStatus())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Open),
        static_cast<int>(zone.getValveState())
    );

    TEST_ASSERT_EQUAL(1, valve.closeCalls);
}

void test_close_request_preserves_lockout() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Wet);
    zone.setValveState(ValveState::Open);

    MockValveControl valve;
    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestClose();

    TEST_ASSERT_EQUAL(
        static_cast<int>(CloseRequestResult::Closed),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Wet),
        static_cast<int>(zone.getLeakStatus())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Closed),
        static_cast<int>(zone.getValveState())
    );
}

void test_close_request_failure_preserves_zone_state_and_leak_status() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Wet);
    zone.setValveState(ValveState::Open);

    MockValveControl valve;
    valve.closeResult = false;

    ZoneController controller(zone, safetyManager, valve);

    const auto result = controller.requestClose();

    TEST_ASSERT_EQUAL(
        static_cast<int>(CloseRequestResult::ClosureFailed),
        static_cast<int>(result)
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Wet),
        static_cast<int>(zone.getLeakStatus())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Open),
        static_cast<int>(zone.getValveState())
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Fault),
        static_cast<int>(zone.getActuatorStatus())
    );
}

void run_zone_controller_tests() {

    RUN_TEST(test_wet_sensor_closes_valve_and_enters_lockout);
    RUN_TEST(test_failed_closure_enters_lockout_and_marks_actuator_fault);
    RUN_TEST(test_unknown_sensor_also_triggers_closure);
    RUN_TEST(test_dry_sensor_does_not_clear_existing_lockout);
    RUN_TEST(test_unsafe_update_reasserts_closure_even_when_valve_is_closed);
    RUN_TEST(test_open_request_is_rejected_without_driver_calls);
    RUN_TEST(test_open_request_succeeds_and_updates_valve_state);
    RUN_TEST(test_open_failure_triggers_defensive_closure);
    RUN_TEST(test_open_and_defensive_closure_failure_preserves_previous_valve_state);
    RUN_TEST(test_open_failure_does_not_change_safe_closed_zone_state);
    RUN_TEST(test_successful_defensive_closure_does_not_clear_actuator_fault);
    RUN_TEST(test_reset_rejected_when_zone_is_not_in_lockout);
    RUN_TEST(test_reset_rejected_when_leak_is_not_dry);
    RUN_TEST(test_successful_reset_transitions_zone_to_safe_closed);
    RUN_TEST(test_failed_reset_closure_preserves_lockout);
    RUN_TEST(test_successful_reset_does_not_clear_actuator_fault);
    RUN_TEST(test_actuator_recovery_rejected_when_actuator_is_healthy);
    RUN_TEST(test_actuator_recovery_rejected_when_actuator_outside_faulty);
    RUN_TEST(test_actuator_recovery_changes_fault_to_healthy);
    RUN_TEST(test_actuator_recovery_does_not_clear_leak_lockout);
    RUN_TEST(test_close_request_succeeds_and_updates_valve_state);
    RUN_TEST(test_close_request_failure_marks_actuator_fault);
    RUN_TEST(test_close_request_preserves_lockout);
    RUN_TEST(test_close_request_failure_preserves_zone_state_and_leak_status);

}