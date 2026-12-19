#include <unity.h>


void run_zone_tests();
void run_flow_measurement_tests();
void run_leak_debounce_filter_tests();

int main(){
    UNITY_BEGIN();

    run_zone_tests();
    run_flow_measurement_tests();
    run_leak_debounce_filter_tests();

    return UNITY_END();
}