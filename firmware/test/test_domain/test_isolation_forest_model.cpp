#include <unity.h>

#include "FlowFeatureWindow.h"
#include "IsolationForestModel.h"

void test_isolation_forest_classifies_idle_pipe_as_normal() {
    FlowFeatureWindow window;
    for (std::size_t i = 0; i < FlowFeatureWindow::Capacity; ++i) {
        window.addSample(0.0);
    }

    IsolationForestModel model;
    const double score = model.score(window.extractFeatures());

    TEST_ASSERT_FALSE(model.isAnomalous(score));
    TEST_ASSERT_EQUAL(
        static_cast<int>(AnomalySeverity::None),
        static_cast<int>(model.classify(score))
    );
}

void test_isolation_forest_classifies_short_tap_usage_as_normal() {
    FlowFeatureWindow window;
    for (std::size_t i = 0; i < FlowFeatureWindow::Capacity; ++i) {
        // 10-second handwashing burst at 4.0 L/min surrounded by idle zeros.
        const double rate = (i >= 8 && i < 18) ? 4.0 : 0.0;
        window.addSample(rate);
    }

    IsolationForestModel model;
    const double score = model.score(window.extractFeatures());

    TEST_ASSERT_FALSE(model.isAnomalous(score));
    TEST_ASSERT_EQUAL(
        static_cast<int>(AnomalySeverity::None),
        static_cast<int>(model.classify(score))
    );
}

void test_isolation_forest_detects_steady_pinhole_leak() {
    FlowFeatureWindow window;
    for (std::size_t i = 0; i < FlowFeatureWindow::Capacity; ++i) {
        // Steady 0.75 L/min leak across the entire 30s window.
        window.addSample(0.75);
    }

    IsolationForestModel model;
    const double score = model.score(window.extractFeatures());

    TEST_ASSERT_TRUE(model.isAnomalous(score));
    TEST_ASSERT_TRUE(model.classify(score) != AnomalySeverity::None);
}

void test_isolation_forest_detects_sustained_moderate_leak() {
    FlowFeatureWindow window;
    for (std::size_t i = 0; i < FlowFeatureWindow::Capacity; ++i) {
        window.addSample(4.2);
    }

    IsolationForestModel model;
    const double score = model.score(window.extractFeatures());

    TEST_ASSERT_TRUE(model.isAnomalous(score));
    TEST_ASSERT_TRUE(model.classify(score) != AnomalySeverity::None);
}

void test_isolation_forest_detects_pipe_burst_as_high_severity() {
    FlowFeatureWindow window;
    for (std::size_t i = 0; i < FlowFeatureWindow::Capacity; ++i) {
        const double rate = (i < 5) ? 0.0 : 18.5;
        window.addSample(rate);
    }

    IsolationForestModel model;
    const double score = model.score(window.extractFeatures());

    TEST_ASSERT_TRUE(model.isAnomalous(score));
    TEST_ASSERT_EQUAL(
        static_cast<int>(AnomalySeverity::High),
        static_cast<int>(model.classify(score))
    );
}

void run_isolation_forest_model_tests() {
    RUN_TEST(test_isolation_forest_classifies_idle_pipe_as_normal);
    RUN_TEST(test_isolation_forest_classifies_short_tap_usage_as_normal);
    RUN_TEST(test_isolation_forest_detects_steady_pinhole_leak);
    RUN_TEST(test_isolation_forest_detects_sustained_moderate_leak);
    RUN_TEST(test_isolation_forest_detects_pipe_burst_as_high_severity);
}
