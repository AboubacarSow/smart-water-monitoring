#include <unity.h>


void run_zone_tests();
void run_flow_measurement_tests();
void run_leak_debounce_filter_tests();
void run_flow_feature_window_tests();
void run_isolation_forest_model_tests();

int main(){
    UNITY_BEGIN();

    run_zone_tests();
    run_flow_measurement_tests();
    run_leak_debounce_filter_tests();
    run_flow_feature_window_tests();
    run_isolation_forest_model_tests();

    return UNITY_END();
}