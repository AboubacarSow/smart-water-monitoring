#include <unity.h>

#include "LeakMonitor.h"

namespace {

class StubLeakSensor final : public ILeakSensor {
public:
    LeakStatus currentStatus = LeakStatus::Dry;
    int readCalls = 0;

    LeakStatus readStatus() override {
        ++readCalls;
        return currentStatus;
    }
};

class StubValveControl final : public IValveControl {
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

}

void test_monitor_confirms_dry_without_closing_valve() {
    Zone zone(ZoneId::Zone1);
    zone.setActuatorStatus(ActuatorStatus::Healthy);
    SafetyManager safetyManager;
    StubValveControl valve;
    ZoneController controller(zone, safetyManager, valve);
    StubLeakSensor sensor;
    sensor.currentStatus = LeakStatus::Dry;
    LeakDebounceFilter filter(3);
    LeakMonitor monitor(sensor, filter, controller);

    TEST_ASSERT_FALSE(monitor.poll().statusChanged);
    TEST_ASSERT_FALSE(monitor.poll().statusChanged);

    const LeakMonitorUpdate update = monitor.poll();
    TEST_ASSERT_TRUE(update.statusChanged);
    TEST_ASSERT_FALSE(update.leakDetected);
    TEST_ASSERT_FALSE(update.valveStateChanged);
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Dry),
        static_cast<int>(update.status)
    );
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Dry),
        static_cast<int>(zone.getLeakStatus())
    );
    TEST_ASSERT_EQUAL(0, valve.closeCalls);
}

void test_monitor_closes_open_valve_and_flags_leak_on_sustained_wet() {
    Zone zone(ZoneId::Zone1);
    zone.setActuatorStatus(ActuatorStatus::Healthy);
    zone.setLeakStatus(LeakStatus::Dry);
    SafetyManager safetyManager;
    StubValveControl valve;
    ZoneController controller(zone, safetyManager, valve);
    TEST_ASSERT_EQUAL(
        static_cast<int>(OpenRequestResult::Opened),
        static_cast<int>(controller.requestOpen())
    );

    StubLeakSensor sensor;
    sensor.currentStatus = LeakStatus::Dry;
    LeakDebounceFilter filter(3);
    LeakMonitor monitor(sensor, filter, controller);

    monitor.poll();
    monitor.poll();
    monitor.poll();

    sensor.currentStatus = LeakStatus::Wet;
    TEST_ASSERT_FALSE(monitor.poll().statusChanged);
    TEST_ASSERT_FALSE(monitor.poll().statusChanged);

    const LeakMonitorUpdate update = monitor.poll();
    TEST_ASSERT_TRUE(update.statusChanged);
    TEST_ASSERT_TRUE(update.leakDetected);
    TEST_ASSERT_TRUE(update.valveStateChanged);
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakHandlingResult::ClosureApplied),
        static_cast<int>(update.handlingResult)
    );
    TEST_ASSERT_EQUAL(
        static_cast<int>(ValveState::Closed),
        static_cast<int>(zone.getValveState())
    );
    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );
    TEST_ASSERT_EQUAL(1, valve.closeCalls);

    // Continued wet readings must not re-trigger leak reports or extra closures.
    const LeakMonitorUpdate repeated = monitor.poll();
    TEST_ASSERT_FALSE(repeated.statusChanged);
    TEST_ASSERT_FALSE(repeated.leakDetected);
    TEST_ASSERT_EQUAL(1, valve.closeCalls);
}

void test_monitor_ignores_wet_glitch_while_dry() {
    Zone zone(ZoneId::Zone1);
    zone.setActuatorStatus(ActuatorStatus::Healthy);
    SafetyManager safetyManager;
    StubValveControl valve;
    ZoneController controller(zone, safetyManager, valve);
    StubLeakSensor sensor;
    sensor.currentStatus = LeakStatus::Dry;
    LeakDebounceFilter filter(3);
    LeakMonitor monitor(sensor, filter, controller);

    monitor.poll();
    monitor.poll();
    monitor.poll();

    sensor.currentStatus = LeakStatus::Wet;
    TEST_ASSERT_FALSE(monitor.poll().statusChanged);
    TEST_ASSERT_FALSE(monitor.poll().statusChanged);

    sensor.currentStatus = LeakStatus::Dry;
    TEST_ASSERT_FALSE(monitor.poll().statusChanged);

    TEST_ASSERT_EQUAL(0, valve.closeCalls);
    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Normal),
        static_cast<int>(zone.getState())
    );
}

void test_monitor_drying_updates_leak_status_without_clearing_lockout() {
    Zone zone(ZoneId::Zone1);
    zone.setActuatorStatus(ActuatorStatus::Healthy);
    SafetyManager safetyManager;
    StubValveControl valve;
    ZoneController controller(zone, safetyManager, valve);
    StubLeakSensor sensor;
    sensor.currentStatus = LeakStatus::Wet;
    LeakDebounceFilter filter(2);
    LeakMonitor monitor(sensor, filter, controller);

    monitor.poll();
    const LeakMonitorUpdate wetUpdate = monitor.poll();
    TEST_ASSERT_TRUE(wetUpdate.leakDetected);
    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );

    sensor.currentStatus = LeakStatus::Dry;
    monitor.poll();
    const LeakMonitorUpdate dryUpdate = monitor.poll();
    TEST_ASSERT_TRUE(dryUpdate.statusChanged);
    TEST_ASSERT_FALSE(dryUpdate.leakDetected);
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Dry),
        static_cast<int>(zone.getLeakStatus())
    );
    TEST_ASSERT_EQUAL(
        static_cast<int>(ZoneState::Lockout),
        static_cast<int>(zone.getState())
    );
}

void run_leak_monitor_tests() {
    RUN_TEST(test_monitor_confirms_dry_without_closing_valve);
    RUN_TEST(test_monitor_closes_open_valve_and_flags_leak_on_sustained_wet);
    RUN_TEST(test_monitor_ignores_wet_glitch_while_dry);
    RUN_TEST(test_monitor_drying_updates_leak_status_without_clearing_lockout);
}
