#include <unity.h>


void run_zone_tests();
void run_flow_measurement_tests();

int main(){
    UNITY_BEGIN();

    run_zone_tests();
    run_flow_measurement_tests();

    return UNITY_END();
}