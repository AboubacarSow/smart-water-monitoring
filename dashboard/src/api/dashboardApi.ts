
import { apiClient } from "./client";
import type { DashboardDto } from "../types/dashboard";

export const dashboardApi = {
  async getDashboard(): Promise<DashboardDto> {
    const response = await apiClient.get<DashboardDto>("/api/dashboard");
    return response.data;
  },
};
