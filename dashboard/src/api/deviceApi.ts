import { apiClient } from "./client";

export interface RegisterZoneRequest {
  hardwareZoneId: string;
  name: string;
}

export interface RegisterDeviceRequest {
  hardwareId: string;
  name: string;
  firmwareVersion?: string | null;
  zones: RegisterZoneRequest[];
}

export interface RegisteredZoneResult {
  id: string;
  hardwareZoneId: string;
  name: string;
}

export interface RegisterDeviceResult {
  id: string;
  hardwareId: string;
  name: string;
  zones: RegisteredZoneResult[];
}

export const deviceApi = {
  async registerDevice(
    request: RegisterDeviceRequest,
  ): Promise<RegisterDeviceResult> {
    const response = await apiClient.post<RegisterDeviceResult>(
      "/api/devices/register",
      request,
    );
    return response.data;
  },
};
