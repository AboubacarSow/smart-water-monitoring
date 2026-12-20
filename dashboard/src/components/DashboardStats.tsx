import { AlertTriangle, Cpu, Droplets, Gauge } from "lucide-react";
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

  const allZones = dashboard.devices.flatMap((device) => device.zones);
  const totalZones = allZones.length;

  const totalFlowRate = allZones.reduce(
    (sum, zone) => sum + (zone.latestMeasurement?.flowRateLitersPerMinute ?? 0),
    0,
  );

  const totalVolume = allZones.reduce(
    (sum, zone) => sum + (zone.latestMeasurement?.totalVolumeLiters ?? 0),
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
        <div className="stat-card-header">
          <span className="stat-label">Devices &amp; zones</span>
          <span className="stat-icon accent" aria-hidden="true">
            <Cpu size={16} strokeWidth={2} />
          </span>
        </div>
        <strong className="stat-value">{totalDevices}</strong>
        <span className="stat-description">
          {onlineDevices} online · {offlineDevices} offline · {totalZones}{" "}
          {totalZones === 1 ? "zone" : "zones"}
        </span>
      </article>

      <article className="stat-card">
        <div className="stat-card-header">
          <span className="stat-label">Live flow rate</span>
          <span className="stat-icon accent" aria-hidden="true">
            <Gauge size={16} strokeWidth={2} />
          </span>
        </div>
        <div className="stat-value-row">
          <strong className="stat-value">{totalFlowRate.toFixed(2)}</strong>
          <span className="stat-value-unit">L/min</span>
        </div>
        <span className="stat-description">
          Combined across monitored zones
        </span>
      </article>

      <article className="stat-card">
        <div className="stat-card-header">
          <span className="stat-label">Total consumption</span>
          <span className="stat-icon success" aria-hidden="true">
            <Droplets size={16} strokeWidth={2} />
          </span>
        </div>
        <div className="stat-value-row">
          <strong className="stat-value">{totalVolume.toFixed(2)}</strong>
          <span className="stat-value-unit">L</span>
        </div>
        <span className="stat-description">Cumulative metered volume</span>
      </article>

      <article
        className={`stat-card ${activeLeaks > 0 ? "has-danger" : ""}`}
      >
        <div className="stat-card-header">
          <span className="stat-label">Active leaks</span>
          <span
            className={`stat-icon ${activeLeaks > 0 ? "danger" : "success"}`}
            aria-hidden="true"
          >
            <AlertTriangle size={16} strokeWidth={2} />
          </span>
        </div>
        <strong className={`stat-value ${activeLeaks > 0 ? "danger-text" : ""}`}>
          {activeLeaks}
        </strong>
        <span className="stat-description">
          {activeLeaks > 0
            ? `Require attention · ${acknowledgedLeaks} acknowledged`
            : acknowledgedLeaks > 0
              ? `${acknowledgedLeaks} acknowledged`
              : "All zones clear"}
        </span>
      </article>
    </section>
  );
}
