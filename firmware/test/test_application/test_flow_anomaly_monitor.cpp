#include <unity.h>

#include "FlowAnomalyMonitor.h"

void test_anomaly_monitor_waits_for_full_window_before_evaluating() {
    FlowFeatureWindow window;
    IsolationForestModel model;
    FlowAnomalyMonitor monitor(window, model, {5, 3, 60000});

    for (std::size_t i = 0; i < FlowFeatureWindow::Capacity - 1; ++i) {
        const FlowAnomalyUpdate update =
            monitor.observeFlow(1.5, static_cast<std::uint32_t>(i * 1000));
        TEST_ASSERT_FALSE(update.evaluated);
        TEST_ASSERT_FALSE(update.anomalyDetected);
    }

    const FlowAnomalyUpdate readyUpdate = monitor.observeFlow(1.5, 30000);
    TEST_ASSERT_TRUE(readyUpdate.evaluated);
    TEST_ASSERT_FALSE(readyUpdate.anomalyDetected);
    TEST_ASSERT_EQUAL_UINT8(1, monitor.getConsecutiveAnomalies());
}

void test_anomaly_monitor_does_not_alert_on_normal_idle_and_short_burst() {
    FlowFeatureWindow window;
    IsolationForestModel model;
    FlowAnomalyMonitor monitor(window, model, {5, 3, 60000});

    for (std::uint32_t second = 0; second < 90; ++second) {
        // Periodic 8-second normal tap bursts separated by 22s of idle.
        const double rate = ((second % 30) < 8) ? 3.8 : 0.0;
        const FlowAnomalyUpdate update =
            monitor.observeFlow(rate, second * 1000);
        TEST_ASSERT_FALSE(update.anomalyDetected);
    }
}

void test_anomaly_monitor_confirms_sustained_leak_and_respects_cooldown() {
    FlowFeatureWindow window;
    IsolationForestModel model;
    FlowAnomalyMonitor monitor(window, model, {5, 3, 60000});

    int alertsTriggered = 0;
    std::uint32_t firstAlertTimeMs = 0;

    // Feed 120 seconds of steady 1.0 L/min pinhole leak.
    for (std::uint32_t second = 0; second < 120; ++second) {
        const std::uint32_t nowMs = second * 1000;
        const FlowAnomalyUpdate update = monitor.observeFlow(1.0, nowMs);
        if (update.anomalyDetected) {
            ++alertsTriggered;
            if (alertsTriggered == 1) {
                firstAlertTimeMs = nowMs;
            }
            TEST_ASSERT_TRUE(update.severity != AnomalySeverity::None);
        }
    }

    // First alert after warm-up (29s) + 2 more evaluation intervals (10s) = 39s.
    // Second alert only after 60s cooldown + 3 confirmations (~109s).
    TEST_ASSERT_EQUAL(2, alertsTriggered);
    TEST_ASSERT_EQUAL_UINT32(39000, firstAlertTimeMs);
}

void test_anomaly_monitor_resets_consecutive_count_when_flow_returns_normal() {
    FlowFeatureWindow window;
    IsolationForestModel model;
    FlowAnomalyMonitor monitor(window, model, {1, 3, 60000});

    // Trigger 2 consecutive anomalous evaluations (threshold is 3).
    for (std::uint32_t s = 0; s < 31; ++s) {
        const FlowAnomalyUpdate update = monitor.observeFlow(1.2, s * 1000);
        TEST_ASSERT_FALSE(update.anomalyDetected);
    }
    TEST_ASSERT_EQUAL_UINT8(2, monitor.getConsecutiveAnomalies());

    // Return to zero flow until window becomes normal again -> count resets, no alert.
    for (std::uint32_t s = 31; s < 70; ++s) {
        const FlowAnomalyUpdate update = monitor.observeFlow(0.0, s * 1000);
        if (s >= 60) {
            TEST_ASSERT_FALSE(update.anomalyDetected);
            TEST_ASSERT_EQUAL_UINT8(0, monitor.getConsecutiveAnomalies());
        }
    }
}

void test_anomaly_monitor_detects_pipe_burst_as_high_severity() {
    FlowFeatureWindow window;
    IsolationForestModel model;
    FlowAnomalyMonitor monitor(window, model, {1, 2, 60000});

    bool highSeverityDetected = false;

    for (std::uint32_t s = 0; s < 40; ++s) {
        const FlowAnomalyUpdate update = monitor.observeFlow(18.0, s * 1000);
        if (update.anomalyDetected &&
            update.severity == AnomalySeverity::High) {
            highSeverityDetected = true;
        }
    }

    TEST_ASSERT_TRUE(highSeverityDetected);
}

void run_flow_anomaly_monitor_tests() {
    RUN_TEST(test_anomaly_monitor_waits_for_full_window_before_evaluating);
    RUN_TEST(test_anomaly_monitor_does_not_alert_on_normal_idle_and_short_burst);
    RUN_TEST(test_anomaly_monitor_confirms_sustained_leak_and_respects_cooldown);
    RUN_TEST(test_anomaly_monitor_resets_consecutive_count_when_flow_returns_normal);
    RUN_TEST(test_anomaly_monitor_detects_pipe_burst_as_high_severity);
}
