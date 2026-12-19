
import DashboardHeader from "./components/DashboardHeader";
import DashboardStats from "./components/DashboardStats";
import DeviceCard from "./components/DeviceCard";
import LeakEventsPanel from "./components/LeakEventsPanel";
import { useDashboard } from "./hooks/useDashboard";
import { useDashboardConnection } from "./hooks/useDashboardConnection";
import "./App.css";

function App() {
  const {
    dashboard,
    loading,
    error,
    refresh,
    updateTelemetry,
  } = useDashboard();

  const { connectionStatus } = useDashboardConnection(updateTelemetry, () => {
    void refresh();
  });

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

        <section className="page-introduction">
          <div>
            <h2>Overview</h2>
            <p>Monitor your devices, water consumption, and leak events.</p>
          </div>
        </section>

        <DashboardStats dashboard={dashboard} />

        <section className="devices-section">
          <div className="section-heading main-section-heading">
            <div>
              <h2>Devices</h2>
              <p>Registered monitoring devices and their zones</p>
            </div>

            <span className="section-count">
              {dashboard.devices.length}{" "}
              {dashboard.devices.length === 1 ? "device" : "devices"}
            </span>
          </div>

          {dashboard.devices.length === 0 ? (
            <div className="empty-state">
              <h3>No devices registered</h3>
              <p>Registered devices will appear here.</p>
            </div>
          ) : (
            <div className="devices-list">
              {dashboard.devices.map((device) => (
                <DeviceCard
                  key={device.hardwareId}
                  device={device}
                  onValveStateChanged={() => void refresh()}
                />
              ))}
            </div>
          )}
        </section>

        <LeakEventsPanel events={dashboard.leakEvents} />
      </main>

      <footer className="dashboard-footer">
        Smart Water Monitoring System
      </footer>
    </div>
  );
}

export default App;
