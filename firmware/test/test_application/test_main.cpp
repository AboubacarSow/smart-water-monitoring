#include <unity.h>

void run_safety_manager_tests();
void run_zone_controller_tests();
void run_wifi_connection_manager_tests();
void run_mqtt_connection_manager_tests();
void run_valve_command_handler_tests();
void run_leak_monitor_tests();
void run_flow_anomaly_monitor_tests();

int main() {
    UNITY_BEGIN();
    run_safety_manager_tests();
    run_zone_controller_tests();
    run_wifi_connection_manager_tests();
    run_mqtt_connection_manager_tests();
    run_valve_command_handler_tests();
    run_leak_monitor_tests();
    run_flow_anomaly_monitor_tests();
    return UNITY_END();
}