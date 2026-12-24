
import { useCallback, useEffect, useRef, useState } from "react";
import { dashboardApi } from "../api/dashboardApi";
import { leakEventApi } from "../api/leakEventApi";
import type {
  DashboardDto,
  DeviceStatusRecordedEvent,
  ValveStateRecordedEvent,
} from "../types/dashboard";
import type { LeakEventDto } from "../types/dashboard";
import type { TelemetryRecordedEvent } from "../types/telemetry";
import { mergeLeakEvents } from "../utils/leakEvents";

interface UseDashboardResult {
  dashboard: DashboardDto | null;
  loading: boolean;
  error: string | null;
  leakEventsLoading: boolean;
  leakEventsError: string | null;
  refresh: () => Promise<void>;
  updateTelemetry: (event: TelemetryRecordedEvent) => void;
  updateLeakEvent: (event: LeakEventDto) => void;
  updateValveState: (event: ValveStateRecordedEvent) => void;
  updateDeviceStatus: (event: DeviceStatusRecordedEvent) => void;
}

const MAX_LIVE_MEASUREMENTS = 30;

function applyValveStateEvent(
  dashboard: DashboardDto,
  event: ValveStateRecordedEvent,
): DashboardDto {
  const eventTime = new Date(event.reportedAt).getTime();
  if (Number.isNaN(eventTime)) return dashboard;

  return {
    ...dashboard,
    devices: dashboard.devices.map((device) => {
      if (device.hardwareId !== event.deviceHardwareId) {
        return device;
      }

      return {
        ...device,
        zones: device.zones.map((zone) => {
          if (zone.hardwareId !== event.zoneHardwareId) {
            return zone;
          }

          const lastReportedAt = zone.valve?.lastReportedAt;
          if (
            lastReportedAt &&
            eventTime < new Date(lastReportedAt).getTime()
          ) {
            return zone;
          }

          return {
            ...zone,
            valve: {
              reportedState: event.reportedState,
              lastReportedAt: event.reportedAt,
              safety: event.safety ?? null,
            },
          };
        }),
      };
    }),
  };
}

function applyDeviceStatusEvent(
  dashboard: DashboardDto,
  event: DeviceStatusRecordedEvent,
): DashboardDto {
  return {
    ...dashboard,
    devices: dashboard.devices.map((device) =>
      device.hardwareId === event.deviceHardwareId
        ? {
            ...device,
            status: event.status,
            lastSeenAt: event.lastSeenAt ?? device.lastSeenAt,
          }
        : device,
    ),
  };
}

export function useDashboard(): UseDashboardResult {
  const [dashboard, setDashboard] = useState<DashboardDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [leakEventsLoading, setLeakEventsLoading] = useState(true);
  const [leakEventsError, setLeakEventsError] = useState<string | null>(null);
  const dashboardRef = useRef<DashboardDto | null>(null);
  const pendingLeakEventsRef = useRef(new Map<string, LeakEventDto>());
  const pendingValveStatesRef = useRef(
    new Map<string, ValveStateRecordedEvent>(),
  );
  // Status events received while a refresh is in flight: they are newer than
  // the snapshot being loaded, so they are applied on top of it.
  const statusEventsDuringRefreshRef = useRef(
    new Map<string, DeviceStatusRecordedEvent>(),
  );
  const mountedRef = useRef(false);
  const refreshSequenceRef = useRef(0);

  const commitDashboard = useCallback((nextDashboard: DashboardDto) => {
    dashboardRef.current = nextDashboard;
    setDashboard(nextDashboard);
  }, []);

  const refresh = useCallback(async () => {
    setLoading(true);
    setError(null);
    setLeakEventsLoading(true);
    setLeakEventsError(null);

    const requestId = ++refreshSequenceRef.current;
    statusEventsDuringRefreshRef.current.clear();
    const [dashboardResult, leakEventsResult] = await Promise.allSettled([
      dashboardApi.getDashboard(),
      leakEventApi.getAll(),
    ]);

    if (!mountedRef.current || requestId !== refreshSequenceRef.current) {
      return;
    }

    const historicalEvents =
      leakEventsResult.status === "fulfilled"
        ? leakEventsResult.value
        : undefined;
    const pendingEvents = [...pendingLeakEventsRef.current.values()];

    if (dashboardResult.status === "fulfilled") {
      const currentEvents = dashboardRef.current?.leakEvents ?? [];
      const dashboardWithLatestDeviceStatuses = [
        ...statusEventsDuringRefreshRef.current.values(),
      ].reduce(applyDeviceStatusEvent, dashboardResult.value);
      const dashboardWithLatestValveStates = [
        ...pendingValveStatesRef.current.values(),
      ].reduce(applyValveStateEvent, dashboardWithLatestDeviceStatuses);

      commitDashboard({
        ...dashboardWithLatestValveStates,
        leakEvents: mergeLeakEvents(
          historicalEvents ?? [],
          dashboardWithLatestValveStates.leakEvents,
          currentEvents,
          pendingEvents,
        ),
      });
      pendingLeakEventsRef.current.clear();
    } else {
      setError("Unable to load dashboard data.");

      const currentDashboard = dashboardRef.current;
      if (currentDashboard && historicalEvents) {
        commitDashboard({
          ...currentDashboard,
          leakEvents: mergeLeakEvents(
            historicalEvents,
            currentDashboard.leakEvents,
            pendingEvents,
          ),
        });
        pendingLeakEventsRef.current.clear();
      }
    }

    if (leakEventsResult.status === "rejected") {
      setLeakEventsError("Unable to load leak event history.");
    }

    setLoading(false);
    setLeakEventsLoading(false);
  }, [commitDashboard]);

  const updateTelemetry = useCallback((event: TelemetryRecordedEvent) => {
    const current = dashboardRef.current;
    if (!current) return;

    const eventTime = new Date(event.measuredAt).getTime();

    const nextDashboard = {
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
          status: "Online" as const,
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
                (item.messageId ?? item.measurementId) !== event.measurementId,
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

    commitDashboard(nextDashboard);
  }, [commitDashboard]);

  const updateLeakEvent = useCallback(
    (event: LeakEventDto) => {
      const current = dashboardRef.current;
      if (!current) {
        pendingLeakEventsRef.current.set(event.id, event);
        return;
      }

      commitDashboard({
        ...current,
        leakEvents: mergeLeakEvents(current.leakEvents, [event]),
      });
    },
    [commitDashboard],
  );

  const updateValveState = useCallback(
    (event: ValveStateRecordedEvent) => {
      const eventTime = new Date(event.reportedAt).getTime();
      if (Number.isNaN(eventTime)) return;

      const key = JSON.stringify([
        event.deviceHardwareId,
        event.zoneHardwareId,
      ]);
      const previousEvent = pendingValveStatesRef.current.get(key);
      if (
        previousEvent &&
        eventTime < new Date(previousEvent.reportedAt).getTime()
      ) {
        return;
      }

      pendingValveStatesRef.current.set(key, event);

      const current = dashboardRef.current;
      if (!current) return;

      commitDashboard(applyValveStateEvent(current, event));
    },
    [commitDashboard],
  );

  const updateDeviceStatus = useCallback(
    (event: DeviceStatusRecordedEvent) => {
      statusEventsDuringRefreshRef.current.set(event.deviceHardwareId, event);

      const current = dashboardRef.current;
      if (current) commitDashboard(applyDeviceStatusEvent(current, event));
    },
    [commitDashboard],
  );

  useEffect(() => {
    mountedRef.current = true;
    const initialLoadTimer = window.setTimeout(() => {
      void refresh();
    }, 0);

    return () => {
      window.clearTimeout(initialLoadTimer);
      mountedRef.current = false;
    };
  }, [refresh]);

  return {
    dashboard,
    loading,
    error,
    leakEventsLoading,
    leakEventsError,
    refresh,
    updateTelemetry,
    updateLeakEvent,
    updateValveState,
    updateDeviceStatus,
  };
}
