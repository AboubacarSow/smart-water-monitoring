
import type { DeviceZoneDto } from "../types/dashboard";

interface Props {
  zone: DeviceZoneDto;
}

function formatDate(value: string | null): string {
  if (!value) return "Not reported";

  const date = new Date(value);

  if (Number.isNaN(date.getTime())) return "Invalid date";

  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(date);
}

export default function ZoneCard({ zone }: Props) {
  const measurement = zone.latestMeasurement;
  const valveState = zone.valve?.reportedState ?? "Unavailable";

  return (
    <article className="zone-card">
      <div className="zone-header">
        <div>
          <h4>{zone.name}</h4>
          <span className="zone-hardware-id">{zone.hardwareId}</span>
        </div>

        <span
          className={`status-badge ${zone.isEnabled ? "enabled" : "disabled"}`}
        >
          {zone.isEnabled ? "Enabled" : "Disabled"}
        </span>
      </div>

      <div className="zone-metrics">
        <div className="metric">
          <span className="metric-label">Flow rate</span>
          <strong>
            {measurement
              ? `${measurement.flowRateLitersPerMinute.toFixed(2)}`
              : "—"}
          </strong>
          <span className="metric-unit">L/min</span>
        </div>

        <div className="metric">
          <span className="metric-label">Total volume</span>
          <strong>
            {measurement
              ? measurement.totalVolumeLiters.toFixed(2)
              : "—"}
          </strong>
          <span className="metric-unit">Liters</span>
        </div>
      </div>

      <div className="zone-footer">
        <div className="valve-information">
          <span className="metric-label">Reported valve state</span>
          <span
            className={`valve-state ${valveState.toLowerCase()}`}
          >
            {valveState}
          </span>
        </div>

        <div className="measurement-time">
          <span className="metric-label">Last measurement</span>
          <span>{formatDate(measurement?.measuredAt ?? null)}</span>
        </div>
      </div>
    </article>
  );
}
