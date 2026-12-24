import { apiClient } from "./client";
import type { LeakEventDto } from "../types/dashboard";

const HISTORICAL_EVENT_LIMIT = 500;

export const leakEventApi = {
  async getAll(): Promise<LeakEventDto[]> {
    const response = await apiClient.get<LeakEventDto[]>(
      `/api/leak-events?limit=${HISTORICAL_EVENT_LIMIT}`,
    );
    return response.data;
  },

  async updateAiAlert(
    id: string,
    action: "acknowledge" | "resolve",
  ): Promise<LeakEventDto> {
    const response = await apiClient.post<LeakEventDto>(
      `/api/leak-events/${encodeURIComponent(id)}/${action}`,
    );
    return response.data;
  },
};
