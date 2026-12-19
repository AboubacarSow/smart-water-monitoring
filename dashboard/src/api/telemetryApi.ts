import { apiClient } from "./client";
import type { TelemetryDto } from "../types/dashboard";

export interface ZoneTelemetryQueryOptions {
  from?: string;
  to?: string;
  limit?: number;
}

export const telemetryApi = {
  async getZoneTelemetry(
    deviceHardwareId: string,
    zoneHardwareId: string,
    options: ZoneTelemetryQueryOptions = {},
  ): Promise<TelemetryDto[]> {
    const params = new URLSearchParams();
    if (options.from) params.set("from", options.from);
    if (options.to) params.set("to", options.to);
    if (options.limit !== undefined) params.set("limit", String(options.limit));

    const queryString = params.toString();
    const basePath = `/api/devices/${encodeURIComponent(deviceHardwareId)}/zones/${encodeURIComponent(zoneHardwareId)}/telemetry`;
    const url = queryString ? `${basePath}?${queryString}` : basePath;

    const response = await apiClient.get<TelemetryDto[]>(url);
    return response.data;
  },
};
