#include <unity.h>

#include "PulseCounter.h"

void test_new_counter_starts_at_zero()
{
    PulseCounter counter;

    TEST_ASSERT_EQUAL_UINT32(0, counter.getCount());
}

void test_increment_increases_count()
{
    PulseCounter counter;

    counter.increment();

    TEST_ASSERT_EQUAL_UINT32(1, counter.getCount());
}

void test_increment_multiple_times()
{
    PulseCounter counter;

    counter.increment();
    counter.increment();
    counter.increment();

    TEST_ASSERT_EQUAL_UINT32(3, counter.getCount());
}

void test_increment_by_count()
{
    PulseCounter counter;

    counter.increment(25);

    TEST_ASSERT_EQUAL_UINT32(25, counter.getCount());
}

void test_take_count_returns_accumulated_pulses()
{
    PulseCounter counter;

    counter.increment(450);

    TEST_ASSERT_EQUAL_UINT32(450, counter.takeCount());
}

void test_take_count_resets_counter()
{
    PulseCounter counter;

    counter.increment(450);

    counter.takeCount();

    TEST_ASSERT_EQUAL_UINT32(0, counter.getCount());
}

void test_take_count_on_empty_counter_returns_zero()
{
    PulseCounter counter;

    TEST_ASSERT_EQUAL_UINT32(0, counter.takeCount());
}

void test_counter_can_accumulate_after_take_count()
{
    PulseCounter counter;

    counter.increment(450);
    counter.takeCount();

    counter.increment(225);

    TEST_ASSERT_EQUAL_UINT32(225, counter.getCount());
}

void test_reset_clears_accumulated_pulses()
{
    PulseCounter counter;

    counter.increment(450);
    counter.reset();

    TEST_ASSERT_EQUAL_UINT32(0, counter.getCount());
}

void test_increment_after_reset()
{
    PulseCounter counter;

    counter.increment(450);
    counter.reset();
    counter.increment(100);

    TEST_ASSERT_EQUAL_UINT32(100, counter.getCount());
}

void test_increment_zero_does_not_change_count()
{
    PulseCounter counter;

    counter.increment(450);
    counter.increment(0);

    TEST_ASSERT_EQUAL_UINT32(450, counter.getCount());
}

void run_pulse_counter_tests(){
    RUN_TEST(test_new_counter_starts_at_zero);
    RUN_TEST(test_increment_increases_count);
    RUN_TEST(test_increment_multiple_times);
    RUN_TEST(test_increment_by_count);
    RUN_TEST(test_take_count_returns_accumulated_pulses);
    RUN_TEST(test_take_count_resets_counter);
    RUN_TEST(test_take_count_on_empty_counter_returns_zero);
    RUN_TEST(test_counter_can_accumulate_after_take_count);
    RUN_TEST(test_reset_clears_accumulated_pulses);
    RUN_TEST(test_increment_after_reset);
    RUN_TEST(test_increment_zero_does_not_change_count);
}