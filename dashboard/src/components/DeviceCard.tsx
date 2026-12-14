
import { Cpu } from "lucide-react";
import type { DashboardDeviceDto } from "../types/dashboard";
import ZoneCard from "./ZoneCard";

interface Props {
  device: DashboardDeviceDto;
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

export default function DeviceCard({ device }: Props) {
  return (
    <article className="device-card">
      <div className="device-header">
        <div className="device-information">
          <div className="device-title-row">
            <div className="device-icon" aria-hidden="true">
              <Cpu size={18} strokeWidth={2} />
            </div>
            <div>
              <h3>{device.name}</h3>
              <span className="device-hardware-id">{device.hardwareId}</span>
            </div>
          </div>

          <p className="device-hardware-id">{device.hardwareId}</p>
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
          <span>{device.zones.length} zones</span>
        </div>

        {device.zones.length === 0 ? (
          <p className="empty-message">No zones registered.</p>
        ) : (
          <div className="zones-grid">
            {device.zones.map((zone) => (
              <ZoneCard 
                key={zone.hardwareId} 
                deviceHardwareId={device.hardwareId} 
                zone={zone} 
              />
            ))}
          </div>
        )}
      </div>
    </article>
  );
}
