#include <unity.h>
#include <cmath>
#include <limits>

#include "FlowMeasurement.h"

void test_valid_calibration_is_accepted()
{
    FlowMeasurement measurement(450.0);

    TEST_ASSERT_TRUE(measurement.isValid());
}

void test_zero_calibration_is_rejected()
{
    FlowMeasurement measurement(0.0);

    TEST_ASSERT_FALSE(measurement.isValid());
}

void test_negative_calibration_is_rejected()
{
    FlowMeasurement measurement(-450.0);

    TEST_ASSERT_FALSE(measurement.isValid());
}

void test_nan_calibration_is_rejected()
{
    FlowMeasurement measurement(
        std::numeric_limits<double>::quiet_NaN()
    );

    TEST_ASSERT_FALSE(measurement.isValid());
}

void test_infinite_calibration_is_rejected()
{
    FlowMeasurement measurement(
        std::numeric_limits<double>::infinity()
    );

    TEST_ASSERT_FALSE(measurement.isValid());
}

void test_calculates_one_liter_per_minute()
{
    FlowMeasurement measurement(450.0);

    const bool result = measurement.update(450, 60000);

    TEST_ASSERT_TRUE(result);
    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        1.0,
        measurement.getFlowRateLitersPerMinute()
    );
    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        1.0,
        measurement.getTotalVolumeLiters()
    );
}

void test_calculates_two_liters_per_minute()
{
    FlowMeasurement measurement(450.0);

    const bool result = measurement.update(900, 60000);

    TEST_ASSERT_TRUE(result);
    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        2.0,
        measurement.getFlowRateLitersPerMinute()
    );
    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        2.0,
        measurement.getTotalVolumeLiters()
    );
}

void test_accumulates_volume_across_intervals()
{
    FlowMeasurement measurement(450.0);

    TEST_ASSERT_TRUE(measurement.update(450, 60000));
    TEST_ASSERT_TRUE(measurement.update(450, 60000));

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        1.0,
        measurement.getFlowRateLitersPerMinute()
    );

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        2.0,
        measurement.getTotalVolumeLiters()
    );
}

void test_zero_pulses_produces_zero_flow()
{
    FlowMeasurement measurement(450.0);

    TEST_ASSERT_TRUE(measurement.update(450, 60000));
    TEST_ASSERT_TRUE(measurement.update(0, 1000));

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        0.0,
        measurement.getFlowRateLitersPerMinute()
    );

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        1.0,
        measurement.getTotalVolumeLiters()
    );
}

void test_zero_elapsed_time_is_rejected()
{
    FlowMeasurement measurement(450.0);

    const bool result = measurement.update(450, 0);

    TEST_ASSERT_FALSE(result);

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        0.0,
        measurement.getFlowRateLitersPerMinute()
    );

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        0.0,
        measurement.getTotalVolumeLiters()
    );
}


void test_invalid_measurement_rejects_updates()
{
    FlowMeasurement measurement(0.0);

    TEST_ASSERT_FALSE(measurement.update(450, 60000));
}


void test_reset_clears_flow_and_volume()
{
    FlowMeasurement measurement(450.0);

    TEST_ASSERT_TRUE(measurement.update(900, 60000));

    measurement.reset();

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        0.0,
        measurement.getFlowRateLitersPerMinute()
    );

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        0.0,
        measurement.getTotalVolumeLiters()
    );
}


void test_reset_preserves_calibration_validity()
{
    FlowMeasurement measurement(450.0);

    measurement.reset();

    TEST_ASSERT_TRUE(measurement.isValid());
}

void test_rejected_update_preserves_previous_measurements()
{
    FlowMeasurement measurement(450.0);

    TEST_ASSERT_TRUE(measurement.update(450, 60000));

    const double previousFlow =
        measurement.getFlowRateLitersPerMinute();

    const double previousVolume =
        measurement.getTotalVolumeLiters();

    // Invalid interval: elapsed time is zero.
    TEST_ASSERT_FALSE(measurement.update(900, 0));

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        previousFlow,
        measurement.getFlowRateLitersPerMinute()
    );

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        previousVolume,
        measurement.getTotalVolumeLiters()
    );
}

void test_overflowing_update_preserves_previous_measurements()
{
    FlowMeasurement measurement(1e-300);

    TEST_ASSERT_TRUE(measurement.update(1, 60000));

    const double previousFlow =
        measurement.getFlowRateLitersPerMinute();

    const double previousVolume =
        measurement.getTotalVolumeLiters();

    // This calculation produces a non-finite result.
    TEST_ASSERT_FALSE(
        measurement.update(UINT32_MAX, 1)
    );

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        previousFlow,
        measurement.getFlowRateLitersPerMinute()
    );

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        previousVolume,
        measurement.getTotalVolumeLiters()
    );
}

void test_valid_update_works_after_rejected_update()
{
    FlowMeasurement measurement(450.0);

    TEST_ASSERT_TRUE(measurement.update(450, 60000));

    // Rejected update.
    TEST_ASSERT_FALSE(measurement.update(900, 0));

    // A subsequent valid update must still work.
    TEST_ASSERT_TRUE(measurement.update(450, 60000));

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        1.0,
        measurement.getFlowRateLitersPerMinute()
    );

    TEST_ASSERT_DOUBLE_WITHIN(
        0.001,
        2.0,
        measurement.getTotalVolumeLiters()
    );
}
void run_flow_measurement_tests(){




    RUN_TEST(test_negative_calibration_is_rejected);
    RUN_TEST(test_nan_calibration_is_rejected);
    RUN_TEST(test_infinite_calibration_is_rejected);
    RUN_TEST(test_calculates_one_liter_per_minute);
    RUN_TEST(test_calculates_two_liters_per_minute);
    RUN_TEST(test_accumulates_volume_across_intervals);
    RUN_TEST(test_zero_pulses_produces_zero_flow);
    RUN_TEST(test_zero_elapsed_time_is_rejected);
    RUN_TEST(test_reset_preserves_calibration_validity);
    RUN_TEST(test_reset_clears_flow_and_volume);
    RUN_TEST(test_invalid_measurement_rejects_updates);

    RUN_TEST(test_rejected_update_preserves_previous_measurements);
    RUN_TEST(test_overflowing_update_preserves_previous_measurements);
    RUN_TEST(test_valid_update_works_after_rejected_update);
}