#include <unity.h>

#include "SafetyManager.h"


namespace{

    SafetyManager manager;
}

void test_dry_sensor_requires_no_action(){
    Zone zone(ZoneId::Zone1);
    zone.setLeakStatus(LeakStatus::Dry);


    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::NoActionRequired),
        static_cast<int>(manager.evaluateLeakCondition(zone))
    );
}

void test_wet_sensor_requires_valve_closure(){
    Zone zone(ZoneId::Zone1);
    zone.setLeakStatus(LeakStatus::Wet);

    SafetyDecision decision = manager.evaluateLeakCondition(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::CloseValve),
        static_cast<int>(decision)
    );
}

void test_unknown_sensor_requires_valve_closure(){
    Zone zone(ZoneId::Zone1);
    zone.setLeakStatus(LeakStatus::Unknown);

    SafetyDecision decision = manager.evaluateLeakCondition(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::CloseValve),
        static_cast<int>(decision)
    );
}

void test_fault_sensor_requires_valve_closure(){
    Zone zone(ZoneId::Zone1);
    zone.setLeakStatus(LeakStatus::Fault);

    SafetyDecision decision = manager.evaluateLeakCondition(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::CloseValve),
        static_cast<int>(decision)
    );
}

// Lockout reset request
void test_lockout_reset_request_allowed_when_sensor_is_dry() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Dry);

    SafetyDecision decision = manager.evaluateResetRequest(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::ResetAllowed),
        static_cast<int>(decision)
    );
}
void test_lockout_reset_request_rejected_when_sensor_is_wet() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Wet);

    SafetyDecision decision = manager.evaluateResetRequest(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::ResetRejected),
        static_cast<int>(decision)
    );
}

void test_lockout_reset_request_rejected_when_sensor_outside_dry() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Unknown);

    SafetyDecision decision = manager.evaluateResetRequest(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::ResetRejected),
        static_cast<int>(decision)
    );
}


void test_lockout_reset_request_rejected_when_zone_outside_lockout() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Normal);
    zone.setLeakStatus(LeakStatus::Dry);

    SafetyDecision decision = manager.evaluateResetRequest(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::ResetRejected),
        static_cast<int>(decision)
    );
}


// Valve open request
void test_open_request_rejected_when_sensor_outside_dry() {

    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Normal);
    zone.setLeakStatus(LeakStatus::Wet);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    SafetyDecision decision = manager.evaluateOpenRequest(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::OpenRejected),
        static_cast<int>(decision)
    );
}

void test_open_request_rejected_when_actuator_not_healthy() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Normal);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Fault);

    SafetyDecision decision = manager.evaluateOpenRequest(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::OpenRejected),
        static_cast<int>(decision)
    );
}

void test_open_request_rejected_when_zone_outside_normal_or_safe_closed() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Lockout);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    SafetyDecision decision = manager.evaluateOpenRequest(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::OpenRejected),
        static_cast<int>(decision)
    );
}

void test_open_request_allowed_when_zone_in_normal_and_sensor_dry() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Normal);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    SafetyDecision decision = manager.evaluateOpenRequest(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::OpenAllowed),
        static_cast<int>(decision)
    );
}

void test_actuator_recovery_request_allowed_when_actuator_is_faulty() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Normal);
    zone.setLeakStatus(LeakStatus::Wet);
    zone.setActuatorStatus(ActuatorStatus::Fault);

    SafetyDecision decision = manager.evaluateActuatorRecoveryRequest(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::ActuatorRecoveryAllowed),
        static_cast<int>(decision)
    );
}

void test_actuator_recovery_request_rejected_when_actuator_is_not_faulty() {
    Zone zone(ZoneId::Zone1);
    zone.setState(ZoneState::Normal);
    zone.setLeakStatus(LeakStatus::Dry);
    zone.setActuatorStatus(ActuatorStatus::Healthy);

    SafetyDecision decision = manager.evaluateActuatorRecoveryRequest(zone);

    TEST_ASSERT_EQUAL(
        static_cast<int>(SafetyDecision::ActuatorRecoveryRejected),
        static_cast<int>(decision)
    );
}

void run_safety_manager_tests() {


    RUN_TEST(test_dry_sensor_requires_no_action);
    RUN_TEST(test_wet_sensor_requires_valve_closure);
    RUN_TEST(test_unknown_sensor_requires_valve_closure);
    RUN_TEST(test_fault_sensor_requires_valve_closure);
    RUN_TEST(test_lockout_reset_request_allowed_when_sensor_is_dry);
    RUN_TEST(test_lockout_reset_request_rejected_when_sensor_is_wet);
    RUN_TEST(test_lockout_reset_request_rejected_when_sensor_outside_dry);
    RUN_TEST(test_lockout_reset_request_rejected_when_zone_outside_lockout);
    RUN_TEST(test_open_request_rejected_when_sensor_outside_dry);
    RUN_TEST(test_open_request_rejected_when_zone_outside_normal_or_safe_closed);
    RUN_TEST(test_open_request_allowed_when_zone_in_normal_and_sensor_dry);
    RUN_TEST(test_open_request_rejected_when_actuator_not_healthy);
    RUN_TEST(test_actuator_recovery_request_allowed_when_actuator_is_faulty);
    RUN_TEST(test_actuator_recovery_request_rejected_when_actuator_is_not_faulty);
}