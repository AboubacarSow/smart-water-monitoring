#include <unity.h>

#include "LeakDebounceFilter.h"

void test_filter_starts_unconfirmed_unknown() {
    LeakDebounceFilter filter(3);

    TEST_ASSERT_FALSE(filter.hasConfirmedStatus());
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Unknown),
        static_cast<int>(filter.getStatus())
    );
    TEST_ASSERT_EQUAL_UINT8(3, filter.getRequiredSamples());
}

void test_filter_zero_samples_defaults_to_one() {
    LeakDebounceFilter filter(0);

    TEST_ASSERT_EQUAL_UINT8(1, filter.getRequiredSamples());
    TEST_ASSERT_TRUE(filter.update(LeakStatus::Dry));
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Dry),
        static_cast<int>(filter.getStatus())
    );
}

void test_filter_requires_consecutive_samples_to_confirm_initial_status() {
    LeakDebounceFilter filter(3);

    TEST_ASSERT_FALSE(filter.update(LeakStatus::Dry));
    TEST_ASSERT_FALSE(filter.hasConfirmedStatus());

    TEST_ASSERT_FALSE(filter.update(LeakStatus::Dry));
    TEST_ASSERT_FALSE(filter.hasConfirmedStatus());

    TEST_ASSERT_TRUE(filter.update(LeakStatus::Dry));
    TEST_ASSERT_TRUE(filter.hasConfirmedStatus());
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Dry),
        static_cast<int>(filter.getStatus())
    );
}

void test_filter_ignores_transient_wet_glitches() {
    LeakDebounceFilter filter(3);

    filter.update(LeakStatus::Dry);
    filter.update(LeakStatus::Dry);
    filter.update(LeakStatus::Dry);

    TEST_ASSERT_FALSE(filter.update(LeakStatus::Wet));
    TEST_ASSERT_FALSE(filter.update(LeakStatus::Wet));
    TEST_ASSERT_FALSE(filter.update(LeakStatus::Dry));
    TEST_ASSERT_FALSE(filter.update(LeakStatus::Wet));

    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Dry),
        static_cast<int>(filter.getStatus())
    );
}

void test_filter_confirms_transition_from_dry_to_wet_and_does_not_repeat() {
    LeakDebounceFilter filter(3);

    filter.update(LeakStatus::Dry);
    filter.update(LeakStatus::Dry);
    filter.update(LeakStatus::Dry);

    TEST_ASSERT_FALSE(filter.update(LeakStatus::Wet));
    TEST_ASSERT_FALSE(filter.update(LeakStatus::Wet));
    TEST_ASSERT_TRUE(filter.update(LeakStatus::Wet));
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Wet),
        static_cast<int>(filter.getStatus())
    );

    TEST_ASSERT_FALSE(filter.update(LeakStatus::Wet));
    TEST_ASSERT_FALSE(filter.update(LeakStatus::Wet));
}

void test_filter_confirms_recovery_from_wet_to_dry_and_reset() {
    LeakDebounceFilter filter(2);

    TEST_ASSERT_FALSE(filter.update(LeakStatus::Wet));
    TEST_ASSERT_TRUE(filter.update(LeakStatus::Wet));

    TEST_ASSERT_FALSE(filter.update(LeakStatus::Dry));
    TEST_ASSERT_TRUE(filter.update(LeakStatus::Dry));
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Dry),
        static_cast<int>(filter.getStatus())
    );

    filter.reset();
    TEST_ASSERT_FALSE(filter.hasConfirmedStatus());
    TEST_ASSERT_EQUAL(
        static_cast<int>(LeakStatus::Unknown),
        static_cast<int>(filter.getStatus())
    );
}

void run_leak_debounce_filter_tests() {
    RUN_TEST(test_filter_starts_unconfirmed_unknown);
    RUN_TEST(test_filter_zero_samples_defaults_to_one);
    RUN_TEST(test_filter_requires_consecutive_samples_to_confirm_initial_status);
    RUN_TEST(test_filter_ignores_transient_wet_glitches);
    RUN_TEST(test_filter_confirms_transition_from_dry_to_wet_and_does_not_repeat);
    RUN_TEST(test_filter_confirms_recovery_from_wet_to_dry_and_reset);
}
