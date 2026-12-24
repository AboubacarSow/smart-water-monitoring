import type { ValveState } from "./valveCommand";

export type DeviceStatus = "Offline" | "Online" | "Unknown";


export type LeakEventStatus = "Active" | "Acknowledged" | "Resolved";

export type LeakSeverity = "Low" | "Medium" | "High" | "Critical";

export type ConnectionStatus = 
 | "Disconnected"  
 | "Connecting"  
 | "Connected" 
 | "Reconnecting";

export type LeakDetectionSource =
  | "PhysicalSensor"
  | "RuleBased"
  | "AnomalyDetection";

export interface TelemetryDto {
  messageId?: string;
  measurementId?: string;
  flowRateLitersPerMinute: number;
  totalVolumeLiters: number;
  measuredAt: string;
}

export interface ZoneSafety {
  zoneState: "Normal" | "LeakDetected" | "Closing" | "Lockout" | "SafeClosed";
  leakStatus: "Unknown" | "Dry" | "Wet" | "Fault";
  actuatorStatus: "Unknown" | "Healthy" | "Fault";
  recoveryPending: boolean;
}

export interface ValveReportedStateDto {
  reportedState: ValveState;
  lastReportedAt: string | null;
  safety?: ZoneSafety | null;
}

export interface ValveStateRecordedEvent {
  deviceHardwareId: string;
  zoneHardwareId: string;
  reportedState: ValveState;
  reportedAt: string;
  safety?: ZoneSafety | null;
}

export interface DeviceStatusRecordedEvent {
  deviceHardwareId: string;
  status: DeviceStatus;
  lastSeenAt: string | null;
}

export interface DeviceZoneDto {
  hardwareId: string;
  name: string;
  isEnabled: boolean;
  valve: ValveReportedStateDto | null;
  latestMeasurement: TelemetryDto | null;
  measurements : TelemetryDto[]
}

export interface DashboardDeviceDto {
  hardwareId: string;
  name: string;
  firmwareVersion: string | null;
  status: DeviceStatus;
  lastSeenAt: string | null;
  zones: DeviceZoneDto[];
}

export interface LeakEventDto {
  id: string;
  deviceHardwareId: string;
  zoneHardwareId: string;
  detectionSource: LeakDetectionSource;
  severity: LeakSeverity;
  status: LeakEventStatus;
  detectedAt: string;
  acknowledgedAt: string | null;
  resolvedAt: string | null;
}

export interface DashboardDto {
  devices: DashboardDeviceDto[];
  leakEvents: LeakEventDto[];
}
