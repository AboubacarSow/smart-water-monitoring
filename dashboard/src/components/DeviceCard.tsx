
import { Cpu } from "lucide-react";
import type { DashboardDeviceDto } from "../types/dashboard";
import ZoneCard from "./ZoneCard";

interface Props {
  device: DashboardDeviceDto;
  activeSensorLeakZoneIds?: string[];
  activeAiAnomalyZoneIds?: string[];
  onValveStateChanged?: () => void;
}

function formatDate(value: string | null): string {
  if (!value) return "Never";

  const date = new Date(value);

  if (Number.isNaN(date.getTime())) return "Invalid date";

  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(date);
}

export default function DeviceCard({
  device,
  activeSensorLeakZoneIds = [],
  activeAiAnomalyZoneIds = [],
  onValveStateChanged,
}: Props) {
  return (
    <article className="device-card">
      <div className="device-header">
        <div className="device-information">
          <div className="device-title-row">
            <div className="device-icon" aria-hidden="true">
              <Cpu size={18} strokeWidth={2} />
            </div>
            <div>
              <div className="device-name-status">
                <h3>{device.name}</h3>
                <span
                  className={`status-badge ${device.status.toLowerCase()}`}
                >
                  {device.status}
                </span>
              </div>
              <span className="device-hardware-id">{device.hardwareId}</span>
            </div>
          </div>
        </div>

        <div className="device-metadata">
          <span>Firmware</span>
          <strong>{device.firmwareVersion ?? "Unknown"}</strong>
          <span>Last seen: {formatDate(device.lastSeenAt)}</span>
        </div>
      </div>

      <div className="zones-section">
        <div className="section-heading">
          <h4>Zones</h4>
          <span>
            {device.zones.length} {device.zones.length === 1 ? "zone" : "zones"}
          </span>
        </div>

        {device.zones.length === 0 ? (
          <p className="empty-message">No zones registered.</p>
        ) : (
          <div
            className={`zones-grid ${device.zones.length === 1 ? "single-zone" : ""}`}
          >
            {device.zones.map((zone) => (
              <ZoneCard
                key={zone.hardwareId}
                deviceHardwareId={device.hardwareId}
                zone={zone}
                hasActiveSensorLeak={activeSensorLeakZoneIds.includes(
                  zone.hardwareId,
                )}
                hasActiveAiAnomaly={activeAiAnomalyZoneIds.includes(
                  zone.hardwareId,
                )}
                onValveStateChanged={onValveStateChanged}
              />
            ))}
          </div>
        )}
      </div>
    </article>
  );
}
