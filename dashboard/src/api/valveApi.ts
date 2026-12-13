import { apiClient } from "./client";
import type { ValveDto } from "../types/valve";

const getValveUrl = (valveId: string): string =>
  `/api/valves/${encodeURIComponent(valveId)}`;

const getByDeviceUrl = (
  deviceHardwareId: string,
  limit?: number,
): string => {
  const path = `/api/devices/${encodeURIComponent(deviceHardwareId)}/valves`;
  return limit === undefined
    ? path
    : `${path}?${new URLSearchParams({ limit: String(limit) })}`;
};

const getByDeviceZoneUrl = (
  deviceHardwareId: string,
  zoneHardwareId: string,
): string =>
  `/api/devices/${encodeURIComponent(deviceHardwareId)}/zones/${encodeURIComponent(zoneHardwareId)}/valve`;

export const valveApi = {
  async get(valveId: string): Promise<ValveDto> {
    const response = await apiClient.get<ValveDto>(getValveUrl(valveId));
    return response.data;
  },

  async getByDevice(
    deviceHardwareId: string,
    limit?: number,
  ): Promise<ValveDto[]> {
    const response = await apiClient.get<ValveDto[]>(
      getByDeviceUrl(deviceHardwareId, limit),
    );
    return response.data;
  },

  async getByDeviceZone(
    deviceHardwareId: string,
    zoneHardwareId: string,
  ): Promise<ValveDto> {
    const response = await apiClient.get<ValveDto>(
      getByDeviceZoneUrl(deviceHardwareId, zoneHardwareId),
    );
    return response.data;
  },
};