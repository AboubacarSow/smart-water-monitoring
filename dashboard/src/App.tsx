
import { useEffect, useState } from "react";
import { AlertTriangle, Plus, Sparkles } from "lucide-react";
import DashboardHeader from "./components/DashboardHeader";
import DashboardStats from "./components/DashboardStats";
import DeviceCard from "./components/DeviceCard";
import LeakEventsPanel from "./components/LeakEventsPanel";
import RegisterDeviceModal from "./components/RegisterDeviceModal";
import { useDashboard } from "./hooks/useDashboard";
import { useDashboardConnection } from "./hooks/useDashboardConnection";
import "./App.css";

function App() {
  const {
    dashboard,
    loading,
    error,
    leakEventsLoading,
    leakEventsError,
    refresh,
    updateTelemetry,
    updateLeakEvent,
    updateValveState,
    updateDeviceStatus,
  } = useDashboard();

  const { connectionStatus } = useDashboardConnection(
    updateTelemetry,
    updateLeakEvent,
    updateValveState,
    updateDeviceStatus,
    () => {
      void refresh();
    },
  );

  const [registerModalOpen, setRegisterModalOpen] = useState(false);
  const [registrationNotice, setRegistrationNotice] = useState<string | null>(
    null,
  );

  useEffect(() => {
    if (!registrationNotice) return;

    const timerId = window.setTimeout(() => {
      setRegistrationNotice(null);
    }, 4500);

    return () => {
      window.clearTimeout(timerId);
    };
  }, [registrationNotice]);

  if (loading && !dashboard) {
    return (
      <main className="page-state">
        <div className="loading-indicator" />
        <p>Loading Smart Water dashboard...</p>
      </main>
    );
  }

  if (error && !dashboard) {
    return (
      <main className="page-state">
        <h2>Unable to load dashboard</h2>
        <p>{error}</p>
        <button className="refresh-button" onClick={() => void refresh()}>
          Try again
        </button>
      </main>
    );
  }

  if (!dashboard) return null;

  const activeLeaks = dashboard.leakEvents.filter(
    (event) => event.status === "Active",
  );
  const activeSensorLeaks = activeLeaks.filter(
    (event) => event.detectionSource === "PhysicalSensor",
  );
  const activeAiAnomalies = activeLeaks.filter(
    (event) => event.detectionSource === "AnomalyDetection",
  );
  const activeRuleLeaks = activeLeaks.filter(
    (event) => event.detectionSource === "RuleBased",
  );

  const isAdvisoryOnly =
    activeLeaks.length > 0 &&
    activeSensorLeaks.length === 0 &&
    activeRuleLeaks.length === 0 &&
    activeAiAnomalies.length > 0;

  const alertSummaryParts: string[] = [];
  if (activeSensorLeaks.length > 0) {
    alertSummaryParts.push(
      `${activeSensorLeaks.length} sensor ${activeSensorLeaks.length === 1 ? "leak" : "leaks"} (auto-shutoff)`,
    );
  }
  if (activeAiAnomalies.length > 0) {
    alertSummaryParts.push(
      `${activeAiAnomalies.length} AI ${activeAiAnomalies.length === 1 ? "anomaly" : "anomalies"} (advisory)`,
    );
  }
  if (activeRuleLeaks.length > 0) {
    alertSummaryParts.push(
      `${activeRuleLeaks.length} rule-based ${activeRuleLeaks.length === 1 ? "alert" : "alerts"}`,
    );
  }

  const affectedZonesSummary = Array.from(
    new Set(
      activeLeaks.map(
        (event) => `${event.deviceHardwareId} / ${event.zoneHardwareId}`,
      ),
    ),
  ).join(", ");

  return (
    <div className="app-container">
      <DashboardHeader
        connectionStatus={connectionStatus}
        onRefresh={() => void refresh()}
        refreshing={loading}
      />

      <main className="dashboard-content">
        {error && (
          <div className="error-banner">
            {error} Showing the last successfully loaded data.
          </div>
        )}

        {activeLeaks.length > 0 && (
          <div
            className={`leak-alert-banner ${isAdvisoryOnly ? "advisory" : ""}`}
            role="alert"
          >
            <div className="leak-alert-content">
              <div className="leak-alert-icon" aria-hidden="true">
                {isAdvisoryOnly ? (
                  <Sparkles size={20} strokeWidth={2.2} />
                ) : (
                  <AlertTriangle size={20} strokeWidth={2.2} />
                )}
              </div>
              <div>
                <strong>{alertSummaryParts.join(" · ")}</strong>
                <p>
                  Affected zones: {affectedZonesSummary}
                  {isAdvisoryOnly
                    ? " · Valve not automatically closed"
                    : ""}
                </p>
              </div>
            </div>

            <a className="leak-alert-action" href="#leak-events-section">
              View leak events
            </a>
          </div>
        )}

        <section className="page-introduction">
          <div>
            <h2>Overview</h2>
            <p>Monitor your devices, water consumption, and leak events.</p>
          </div>
        </section>

        <div className="dashboard-layout">
          <div className="dashboard-primary">
            <DashboardStats dashboard={dashboard} />

            <section className="devices-section">
              <div className="section-heading main-section-heading">
                <div>
                  <h2>Devices</h2>
                  <p>Registered monitoring devices and their zones</p>
                </div>

                <div className="devices-heading-actions">
                  <span className="section-count">
                    {dashboard.devices.length}{" "}
                    {dashboard.devices.length === 1 ? "device" : "devices"}
                  </span>
                  <button
                    type="button"
                    className="primary-action-button"
                    onClick={() => setRegisterModalOpen(true)}
                  >
                    <Plus size={15} strokeWidth={2.2} />
                    <span>Register device</span>
                  </button>
                </div>
              </div>

              {dashboard.devices.length === 0 ? (
                <div className="empty-state">
                  <h3>No devices registered</h3>
                  <p>
                    Register an ESP32 controller to start monitoring water flow.
                  </p>
                  <button
                    type="button"
                    className="primary-action-button"
                    onClick={() => setRegisterModalOpen(true)}
                  >
                    <Plus size={15} strokeWidth={2.2} />
                    <span>Register your first device</span>
                  </button>
                </div>
              ) : (
                <div className="devices-list">
                  {dashboard.devices.map((device) => (
                    <DeviceCard
                      key={device.hardwareId}
                      device={device}
                      activeSensorLeakZoneIds={activeSensorLeaks
                        .filter(
                          (event) =>
                            event.deviceHardwareId === device.hardwareId,
                        )
                        .map((event) => event.zoneHardwareId)}
                      activeAiAnomalyZoneIds={activeAiAnomalies
                        .filter(
                          (event) =>
                            event.deviceHardwareId === device.hardwareId,
                        )
                        .map((event) => event.zoneHardwareId)}
                      onValveStateChanged={() => void refresh()}
                    />
                  ))}
                </div>
              )}
            </section>
          </div>

          <aside
            className="dashboard-sidebar"
            aria-label="Dashboard sidebar"
          >
            <LeakEventsPanel
              events={dashboard.leakEvents}
              loading={leakEventsLoading}
              error={leakEventsError}
              onRetry={() => void refresh()}
              onEventUpdated={updateLeakEvent}
            />
          </aside>
        </div>
      </main>

      <footer className="dashboard-footer">
        Smart Water Monitoring System
      </footer>

      {registerModalOpen && (
        <RegisterDeviceModal
          onClose={() => setRegisterModalOpen(false)}
          onRegistered={(result) => {
            setRegisterModalOpen(false);
            setRegistrationNotice(
              `Device ${result.name} (${result.hardwareId}) registered.`,
            );
            void refresh();
          }}
        />
      )}

      {registrationNotice && (
        <div className="command-toast success" role="status" aria-live="polite">
          <span>{registrationNotice}</span>
          <button
            type="button"
            className="toast-close"
            aria-label="Dismiss notification"
            onClick={() => setRegistrationNotice(null)}
          >
            ×
          </button>
        </div>
      )}
    </div>
  );
}

export default App;
