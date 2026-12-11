
import { useCallback, useEffect, useState } from "react";
import { dashboardApi } from "../api/dashboardApi";
import type { DashboardDto } from "../types/dashboard";
import type { TelemetryRecordedEvent } from "../types/telemetry";

interface UseDashboardResult {
  dashboard: DashboardDto | null;
  loading: boolean;
  error: string | null;
  refresh: () => Promise<void>;
  updateTelemetry: (event: TelemetryRecordedEvent) => void;
}

export function useDashboard(): UseDashboardResult {
  const [dashboard, setDashboard] = useState<DashboardDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const refresh = useCallback(async () => {
    setLoading(true);
    setError(null);

    try {
      const data = await dashboardApi.getDashboard();
      setDashboard(data);
    } catch {
      setError("Unable to load dashboard data.");
    } finally {
      setLoading(false);
    }
  }, []);

   const updateTelemetry = useCallback(
    (event: TelemetryRecordedEvent) => {
      console.log("[Dashboard] Telemetry event received:", event);
      setDashboard((current) => {
        if (!current) return current;

        return {
          ...current,
          devices: current.devices.map((device) => {
            if (device.hardwareId !== event.deviceHardwareId) {
              return device;
            }

            return {
              ...device,
              zones: device.zones.map((zone) => {
                if (zone.hardwareId !== event.zoneHardwareId) {
                  return zone;
                }

                const currentMeasurement = zone.latestMeasurement;

                // Ignore an older or duplicate event.
                if (
                  currentMeasurement &&
                  new Date(event.measuredAt).getTime() <=
                    new Date(currentMeasurement.measuredAt).getTime()
                ) {
                  return zone;
                }

                return {
                  ...zone,
                  latestMeasurement: {
                    measurementId: event.measurementId,
                    flowRateLitersPerMinute:
                      event.flowRateLitersPerMinute,
                    totalVolumeLiters: event.totalVolumeLiters,
                    measuredAt: event.measuredAt,
                  },
                };
              }),
            };
          }),
        };
      });
    },
    [],
  );

  useEffect(() => {
    void refresh();
  }, [refresh]);

  return {
    dashboard,
    loading,
    error,
    refresh,
    updateTelemetry,
  };
}
