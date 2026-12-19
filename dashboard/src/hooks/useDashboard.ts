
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

const MAX_LIVE_MEASUREMENTS = 30;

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

  const updateTelemetry = useCallback((event: TelemetryRecordedEvent) => {
    setDashboard((current) => {
      if (!current) return current;

      const eventTime = new Date(event.measuredAt).getTime();

      return {
        ...current,
        devices: current.devices.map((device) => {
          if (device.hardwareId !== event.deviceHardwareId) {
            return device;
          }

          const currentLastSeen = device.lastSeenAt
            ? new Date(device.lastSeenAt).getTime()
            : 0;
          const nextLastSeenAt =
            !Number.isNaN(eventTime) && eventTime >= currentLastSeen
              ? event.measuredAt
              : device.lastSeenAt;

          return {
            ...device,
            status: "Online",
            lastSeenAt: nextLastSeenAt,
            zones: device.zones.map((zone) => {
              if (zone.hardwareId !== event.zoneHardwareId) {
                return zone;
              }

              const currentMeasurement = zone.latestMeasurement;

              const currentId =
                currentMeasurement?.messageId ??
                currentMeasurement?.measurementId;

              // Ignore an older or duplicate event.
              if (
                currentMeasurement &&
                (currentId === event.measurementId ||
                  eventTime <=
                    new Date(currentMeasurement.measuredAt).getTime())
              ) {
                return zone;
              }

              const nextMeasurement = {
                messageId: event.measurementId,
                measurementId: event.measurementId,
                flowRateLitersPerMinute: event.flowRateLitersPerMinute,
                totalVolumeLiters: event.totalVolumeLiters,
                measuredAt: event.measuredAt,
              };

              const existingMeasurements = zone.measurements ?? [];
              const deduplicated = existingMeasurements.filter(
                (item) =>
                  (item.messageId ?? item.measurementId) !==
                  event.measurementId,
              );
              const nextMeasurements = [...deduplicated, nextMeasurement]
                .sort(
                  (a, b) =>
                    new Date(a.measuredAt).getTime() -
                    new Date(b.measuredAt).getTime(),
                )
                .slice(-MAX_LIVE_MEASUREMENTS);

              return {
                ...zone,
                latestMeasurement: nextMeasurement,
                measurements: nextMeasurements,
              };
            }),
          };
        }),
      };
    });
  }, []);

  useEffect(() => {
    let cancelled = false;

    const loadInitial = async () => {
      try {
        const data = await dashboardApi.getDashboard();
        if (!cancelled) {
          setDashboard(data);
          setError(null);
        }
      } catch {
        if (!cancelled) {
          setError("Unable to load dashboard data.");
        }
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    };

    void loadInitial();

    return () => {
      cancelled = true;
    };
  }, []);

  return {
    dashboard,
    loading,
    error,
    refresh,
    updateTelemetry,
  };
}
