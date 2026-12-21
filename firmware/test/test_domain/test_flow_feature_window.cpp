#include <unity.h>

#include <cmath>
#include <limits>

#include "FlowFeatureWindow.h"

void test_feature_window_starts_empty_and_not_ready() {
    FlowFeatureWindow window;

    TEST_ASSERT_FALSE(window.isReady());
    TEST_ASSERT_EQUAL(0, window.getSampleCount());
}

void test_feature_window_rejects_negative_nan_and_infinite_samples() {
    FlowFeatureWindow window;

    TEST_ASSERT_FALSE(window.addSample(-0.5));
    TEST_ASSERT_FALSE(window.addSample(std::numeric_limits<double>::quiet_NaN()));
    TEST_ASSERT_FALSE(window.addSample(std::numeric_limits<double>::infinity()));
    TEST_ASSERT_EQUAL(0, window.getSampleCount());
}

void test_feature_window_extracts_exact_features_for_constant_leak() {
    FlowFeatureWindow window;

    for (std::size_t i = 0; i < FlowFeatureWindow::Capacity; ++i) {
        TEST_ASSERT_TRUE(window.addSample(1.5));
    }

    TEST_ASSERT_TRUE(window.isReady());
    TEST_ASSERT_EQUAL(FlowFeatureWindow::Capacity, window.getSampleCount());

    const FlowFeatures features = window.extractFeatures();
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 1.5, features.meanFlow);
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 1.5, features.maxFlow);
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 1.5, features.minFlow);
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 0.0, features.stdFlow);
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 1.0, features.continuousFlowRatio);
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 0.0, features.flowDelta);
}

void test_feature_window_tracks_ring_buffer_rollover_and_flow_delta() {
    FlowFeatureWindow window;

    // Fill 30 samples of 0.0
    for (std::size_t i = 0; i < FlowFeatureWindow::Capacity; ++i) {
        window.addSample(0.0);
    }

    // Push 10 samples of 6.0 (rolling over the circular buffer)
    for (std::size_t i = 0; i < FlowFeatureWindow::SubWindowSize; ++i) {
        window.addSample(6.0);
    }

    TEST_ASSERT_TRUE(window.isReady());
    const FlowFeatures features = window.extractFeatures();

    // 20 zeros + 10 sixes => mean = 60 / 30 = 2.0
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 2.0, features.meanFlow);
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 6.0, features.maxFlow);
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 0.0, features.minFlow);
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 10.0 / 30.0, features.continuousFlowRatio);
    // First 10 are 0.0, last 10 are 6.0 => delta = 6.0
    TEST_ASSERT_DOUBLE_WITHIN(1e-6, 6.0, features.flowDelta);
}

void test_feature_window_reset_clears_buffer() {
    FlowFeatureWindow window;

    for (std::size_t i = 0; i < FlowFeatureWindow::Capacity; ++i) {
        window.addSample(3.0);
    }
    TEST_ASSERT_TRUE(window.isReady());

    window.reset();
    TEST_ASSERT_FALSE(window.isReady());
    TEST_ASSERT_EQUAL(0, window.getSampleCount());
}

void run_flow_feature_window_tests() {
    RUN_TEST(test_feature_window_starts_empty_and_not_ready);
    RUN_TEST(test_feature_window_rejects_negative_nan_and_infinite_samples);
    RUN_TEST(test_feature_window_extracts_exact_features_for_constant_leak);
    RUN_TEST(test_feature_window_tracks_ring_buffer_rollover_and_flow_delta);
    RUN_TEST(test_feature_window_reset_clears_buffer);
}
