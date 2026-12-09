#include <unity.h>

void run_safety_manager_tests();
void run_zone_controller_tests();

int main() {
    UNITY_BEGIN();
    run_safety_manager_tests();
    run_zone_controller_tests();
    return UNITY_END();
}