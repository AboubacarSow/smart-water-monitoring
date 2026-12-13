import type { ValveState } from "./valveCommand";

export type ValveReportedState = ValveState | "Unknown";

export interface ValveDto {
  id: string;
  deviceHardwareId: string;
  zoneHardwareId: string;
  zoneName: string;
  reportedState: ValveReportedState;
  lastReportedAt: string | null;
  lastStateChangedAt: string | null;
  createdAt: string;
}
