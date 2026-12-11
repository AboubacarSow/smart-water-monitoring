
import type { DashboardDto } from "../types/dashboard";

interface Props {
  dashboard: DashboardDto;
}

export default function DashboardStats({ dashboard }: Props) {
  const totalDevices = dashboard.devices.length;

  const onlineDevices = dashboard.devices.filter(
    (device) => device.status === "Online",
  ).length;

  const offlineDevices = dashboard.devices.filter(
    (device) => device.status === "Offline",
  ).length;

  const totalZones = dashboard.devices.reduce(
    (total, device) => total + device.zones.length,
    0,
  );

  const activeLeaks = dashboard.leakEvents.filter(
    (event) => event.status === "Active",
  ).length;

  const acknowledgedLeaks = dashboard.leakEvents.filter(
    (event) => event.status === "Acknowledged",
  ).length;

  return (
    <section className="stats-grid">
      <article className="stat-card">
        <span className="stat-label">Total devices</span>
        <strong className="stat-value">{totalDevices}</strong>
        <span className="stat-description">
          {onlineDevices} online · {offlineDevices} offline
        </span>
      </article>

      <article className="stat-card">
        <span className="stat-label">Monitored zones</span>
        <strong className="stat-value">{totalZones}</strong>
        <span className="stat-description">Across all devices</span>
      </article>

      <article className="stat-card">
        <span className="stat-label">Active leaks</span>
        <strong className={`stat-value ${activeLeaks > 0 ? "danger-text" : ""}`}>
          {activeLeaks}
        </strong>
        <span className="stat-description">Require attention</span>
      </article>

      <article className="stat-card">
        <span className="stat-label">Acknowledged leaks</span>
        <strong className="stat-value">{acknowledgedLeaks}</strong>
        <span className="stat-description">Awaiting resolution</span>
      </article>
    </section>
  );
}
