#include <unity.h>

#include <cstdint>

#include "Network/WiFiConnectionManager.h"

class FakeWiFiConnection final : public IWiFiConnection {
public:
    int beginCalls = 0;
    int reconnectCalls = 0;

    bool connected = false;

    const char* receivedSsid = nullptr;
    const char* receivedPassword = nullptr;

    void begin(
        const char* ssid,
        const char* password
    ) override {
        ++beginCalls;

        receivedSsid = ssid;
        receivedPassword = password;
    }

    bool isConnected() const override {
        return connected;
    }

    void reconnect() override {
        ++reconnectCalls;
    }
};

void test_initial_state_is_not_started() {
    FakeWiFiConnection connection;

    WiFiConnectionManager manager(connection);

    TEST_ASSERT_EQUAL(
        static_cast<int>(WiFiConnectionState::NotStarted),
        static_cast<int>(manager.getState())
    );

    TEST_ASSERT_EQUAL_INT(0, connection.beginCalls);
}

void test_start_initiates_connection() {
    FakeWiFiConnection connection;

    WiFiConnectionManager manager(connection);

    manager.start("TestSSID", "TestPassword", 100);

    TEST_ASSERT_EQUAL_INT(1, connection.beginCalls);

    TEST_ASSERT_EQUAL_STRING(
        "TestSSID",
        connection.receivedSsid
    );

    TEST_ASSERT_EQUAL_STRING(
        "TestPassword",
        connection.receivedPassword
    );

    TEST_ASSERT_EQUAL(
        static_cast<int>(WiFiConnectionState::Connecting),
        static_cast<int>(manager.getState())
    );
}

void test_manager_detects_successful_connection() {
    FakeWiFiConnection connection;

    WiFiConnectionManager manager(connection, 1000);

    manager.start("TestSSID", "TestPassword", 100);

    connection.connected = true;

    manager.update(200);

    TEST_ASSERT_EQUAL(
        static_cast<int>(WiFiConnectionState::Connected),
        static_cast<int>(manager.getState())
    );

    TEST_ASSERT_EQUAL_INT(0, connection.reconnectCalls);
}

void test_manager_detects_disconnection() {
    FakeWiFiConnection connection;

    WiFiConnectionManager manager(connection, 1000);

    manager.start("TestSSID", "TestPassword", 100);

    connection.connected = true;
    manager.update(200);

    connection.connected = false;
    manager.update(300);

    TEST_ASSERT_EQUAL(
        static_cast<int>(WiFiConnectionState::Disconnected),
        static_cast<int>(manager.getState())
    );
}

void test_reconnect_occurs_after_retry_interval() {
    FakeWiFiConnection connection;

    WiFiConnectionManager manager(connection, 1000);

    manager.start("TestSSID", "TestPassword", 100);

    manager.update(1099);

    TEST_ASSERT_EQUAL_INT(0, connection.reconnectCalls);

    manager.update(1100);

    TEST_ASSERT_EQUAL_INT(1, connection.reconnectCalls);

    TEST_ASSERT_EQUAL(
        static_cast<int>(WiFiConnectionState::Connecting),
        static_cast<int>(manager.getState())
    );
}

void test_reconnect_is_not_repeated_before_interval() {
    FakeWiFiConnection connection;

    WiFiConnectionManager manager(connection, 1000);

    manager.start("TestSSID", "TestPassword", 100);

    manager.update(1100);

    TEST_ASSERT_EQUAL_INT(1, connection.reconnectCalls);

    manager.update(1500);
    manager.update(2000);
    manager.update(2099);

    TEST_ASSERT_EQUAL_INT(1, connection.reconnectCalls);

    manager.update(2100);

    TEST_ASSERT_EQUAL_INT(2, connection.reconnectCalls);
}

void test_timer_rollover_does_not_break_retry_interval() {
    FakeWiFiConnection connection;

    WiFiConnectionManager manager(connection, 1000);

    const std::uint32_t startTime = UINT32_MAX - 499;

    manager.start(
        "TestSSID",
        "TestPassword",
        startTime
    );

    manager.update(499);

    TEST_ASSERT_EQUAL_INT(0, connection.reconnectCalls);

    manager.update(500);

    TEST_ASSERT_EQUAL_INT(1, connection.reconnectCalls);
}

void test_start_does_not_initialize_connection_twice() {
    FakeWiFiConnection connection;

    WiFiConnectionManager manager(connection);

    manager.start("TestSSID", "TestPassword", 100);
    manager.start("AnotherSSID", "AnotherPassword", 200);

    TEST_ASSERT_EQUAL_INT(1, connection.beginCalls);

    TEST_ASSERT_EQUAL_STRING(
        "TestSSID",
        connection.receivedSsid
    );
}

void run_wifi_connection_manager_tests() {
    RUN_TEST(test_initial_state_is_not_started);
    RUN_TEST(test_start_initiates_connection);
    RUN_TEST(test_manager_detects_successful_connection);
    RUN_TEST(test_manager_detects_disconnection);
    RUN_TEST(test_reconnect_occurs_after_retry_interval);
    RUN_TEST(test_reconnect_is_not_repeated_before_interval);
    RUN_TEST(test_timer_rollover_does_not_break_retry_interval);
    RUN_TEST(test_start_does_not_initialize_connection_twice);
}