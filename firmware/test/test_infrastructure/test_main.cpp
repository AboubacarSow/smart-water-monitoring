#include <unity.h>


void run_gpio_valve_control_tests();
void run_gpio_Leak_sensor_tests();

int main(){

    UNITY_BEGIN();
    run_gpio_valve_control_tests();
    run_gpio_Leak_sensor_tests();

    return UNITY_END();
}