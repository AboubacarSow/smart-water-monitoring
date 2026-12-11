
export interface TelemetryRecordedEvent {
  measurementId: string;
  deviceHardwareId: string;
  zoneHardwareId: string;
  flowRateLitersPerMinute: number;
  totalVolumeLiters: number;
  measuredAt: string;
}
