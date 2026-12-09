#include <unity.h>

#include "Zone.h"

void test_zone_initializes_with_correct_id() {
    Zone zone(ZoneId::Zone1);

    TEST_ASSERT_EQUAL(
        static_cast<uint8_t>(ZoneId::Zone1),
        static_cast<uint8_t>(zone.getId())
    );
}

void test_zone_initializes_in_normal_state() {
    Zone zone(ZoneId::Zone1);

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Normal),
        static_cast<int>(zone.getState())
    );
}

void test_zone_initializes_with_valve_closed() {
    Zone zone(ZoneId::Zone1);

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Closed),
        static_cast<int>(zone.getValveState())
    );
}

void test_zone_initializes_with_unknown_leak_status() {
    Zone zone(ZoneId::Zone1);

    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Unknown),
        static_cast<int>(zone.getLeakStatus())
    );
}

void test_zone_initializes_with_unknown_actuator_status() {
    Zone zone(ZoneId::Zone1);

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Unknown),
        static_cast<int>(zone.getActuatorStatus())
    );
}
void test_zone_actuator_status_can_be_updated() {
    Zone zone(ZoneId::Zone1);

    zone.setActuatorStatus(ActuatorStatus::Healthy);

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Healthy),
        static_cast<int>(zone.getActuatorStatus())
    );
}


void test_zone_actuator_status_can_be_updated_to_fault() {
    Zone zone(ZoneId::Zone1);

    zone.setActuatorStatus(ActuatorStatus::Fault);

    TEST_ASSERT_EQUAL(
        static_cast<int>(ActuatorStatus::Fault),
        static_cast<int>(zone.getActuatorStatus())
    );
}


void test_zone_state_can_be_updated() {
    Zone zone(ZoneId::Zone1);

    zone.setState(ZoneState::Lockout);

    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );
}

void test_zone_valve_state_can_be_updated() {
    Zone zone(ZoneId::Zone1);

    zone.setValveState(ValveState::Open);

    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Open),
        static_cast<int>(zone.getValveState())
    );
}

void test_zone_leak_status_can_be_updated() {
    Zone zone(ZoneId::Zone1);

    zone.setLeakStatus(LeakStatus::Wet);

    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Wet),
        static_cast<int>(zone.getLeakStatus())
    );
}

int main() {
    UNITY_BEGIN();

    RUN_TEST(test_zone_initializes_with_correct_id);
    RUN_TEST(test_zone_initializes_in_normal_state);
    RUN_TEST(test_zone_initializes_with_valve_closed);
    RUN_TEST(test_zone_initializes_with_unknown_leak_status);
    RUN_TEST(test_zone_state_can_be_updated);
    RUN_TEST(test_zone_valve_state_can_be_updated);
    RUN_TEST(test_zone_leak_status_can_be_updated);
    RUN_TEST(test_zone_initializes_with_unknown_actuator_status);
    RUN_TEST(test_zone_actuator_status_can_be_updated);
    RUN_TEST(test_zone_actuator_status_can_be_updated_to_fault);
    

    return UNITY_END();
}