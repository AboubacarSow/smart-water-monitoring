// @vitest-environment jsdom

import { act, createElement } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { dashboardApi } from "../api/dashboardApi";
import { leakEventApi } from "../api/leakEventApi";
import type {
  DashboardDto,
  LeakEventDto,
  ValveStateRecordedEvent,
} from "../types/dashboard";
import { useDashboard } from "./useDashboard";
import { useDashboardConnection } from "./useDashboardConnection";
import LeakEventsPanel from "../components/LeakEventsPanel";

const signalrMock = vi.hoisted(() => {
  const handlers = new Map<string, (event: unknown) => void>();
  const connection: {
    state: number;
    on: ReturnType<typeof vi.fn>;
    off: ReturnType<typeof vi.fn>;
    onreconnecting: ReturnType<typeof vi.fn>;
    onreconnected: ReturnType<typeof vi.fn>;
    onclose: ReturnType<typeof vi.fn>;
    start: ReturnType<typeof vi.fn>;
    stop: ReturnType<typeof vi.fn>;
    reconnectedHandler?: () => void;
  } = {
    state: 0,
    on: vi.fn((name: string, handler: (event: unknown) => void) => {
      handlers.set(name, handler);
    }),
    off: vi.fn((name: string, handler: (event: unknown) => void) => {
      if (handlers.get(name) === handler) handlers.delete(name);
    }),
    onreconnecting: vi.fn(),
    onreconnected: vi.fn((handler: () => void) => {
      connection.reconnectedHandler = handler;
    }),
    onclose: vi.fn(),
    start: vi.fn(async () => {
      connection.state = 1;
    }),
    stop: vi.fn(async () => {
      connection.state = 0;
    }),
  };
  const builder = {
    withUrl: vi.fn(() => builder),
    withAutomaticReconnect: vi.fn(() => builder),
    configureLogging: vi.fn(() => builder),
    build: vi.fn(() => connection),
  };

  return { handlers, connection, builder };
});

vi.mock("@microsoft/signalr", () => ({
  HubConnectionBuilder: function HubConnectionBuilder() {
    return signalrMock.builder;
  },
  HubConnectionState: { Disconnected: 0 },
  LogLevel: { Information: 2 },
}));

vi.mock("../api/dashboardApi", () => ({
  dashboardApi: { getDashboard: vi.fn() },
}));

vi.mock("../api/leakEventApi", () => ({
  leakEventApi: { getAll: vi.fn() },
}));

const historicalEvent: LeakEventDto = {
  id: "historical-1",
  deviceHardwareId: "ESP32-001",
  zoneHardwareId: "zone-1",
  detectionSource: "PhysicalSensor",
  severity: "High",
  status: "Active",
  detectedAt: "2026-12-20T10:00:00Z",
  acknowledgedAt: null,
  resolvedAt: null,
};

const liveEvent: LeakEventDto = {
  ...historicalEvent,
  id: "live-1",
  severity: "Critical",
  detectedAt: "2026-12-20T10:01:00Z",
};

const dashboardData: DashboardDto = {
  devices: [
    {
      hardwareId: "ESP32-001",
      name: "Water Monitor",
      firmwareVersion: null,
      status: "Online",
      lastSeenAt: null,
      zones: [
        {
          hardwareId: "zone-1",
          name: "Garden",
          isEnabled: true,
          valve: {
            reportedState: "Closed",
            lastReportedAt: "2026-12-20T10:00:00Z",
          },
          latestMeasurement: null,
          measurements: [],
        },
      ],
    },
  ],
  leakEvents: [],
};

const valveStateEvent: ValveStateRecordedEvent = {
  deviceHardwareId: "ESP32-001",
  zoneHardwareId: "zone-1",
  reportedState: "Open",
  reportedAt: "2026-12-20T10:01:00Z",
};

function DashboardHarness() {
  const dashboardState = useDashboard();
  const connectionState = useDashboardConnection(
    dashboardState.updateTelemetry,
    dashboardState.updateLeakEvent,
    dashboardState.updateValveState,
    dashboardState.updateDeviceStatus,
    () => {
      void dashboardState.refresh();
    },
  );

  return createElement(
    "div",
    null,
    createElement(
      "span",
      { "data-testid": "valve-state" },
      dashboardState.dashboard?.devices[0]?.zones[0]?.valve?.reportedState,
    ),
    createElement(
      "span",
      { "data-testid": "device-status" },
      dashboardState.dashboard?.devices[0]?.status,
    ),
    createElement(
      "span",
      { "data-testid": "connection-status" },
      connectionState.connectionStatus,
    ),
    createElement(LeakEventsPanel, {
      events: dashboardState.dashboard?.leakEvents ?? [],
      loading: dashboardState.leakEventsLoading,
      error: dashboardState.leakEventsError,
    }),
  );
}

describe("dashboard leak event connection", () => {
  let container: HTMLDivElement;
  let root: Root | null;

  beforeEach(() => {
    signalrMock.handlers.clear();
    signalrMock.connection.state = 0;
    signalrMock.connection.reconnectedHandler = undefined;
    vi.clearAllMocks();
    vi.mocked(dashboardApi.getDashboard).mockResolvedValue(dashboardData);
    vi.mocked(leakEventApi.getAll).mockResolvedValue([historicalEvent]);
    container = document.createElement("div");
    document.body.append(container);
    root = createRoot(container);
    (globalThis as typeof globalThis & {
      IS_REACT_ACT_ENVIRONMENT: boolean;
    }).IS_REACT_ACT_ENVIRONMENT = true;
  });

  afterEach(async () => {
    if (root) {
      await act(async () => {
        root?.unmount();
      });
      root = null;
    }
    container.remove();
  });

  it("loads history, displays live events once, refreshes on reconnect, and cleans up", async () => {
    await act(async () => {
      root?.render(createElement(DashboardHarness));
      await new Promise((resolve) => setTimeout(resolve, 0));
    });

    expect(container.textContent).toContain("ESP32-001 / zone-1");
    expect(container.textContent).toContain("High");
    expect(container.querySelector("[data-testid='valve-state']")?.textContent)
      .toBe("Closed");
    expect(container.querySelector("[data-testid='connection-status']")?.textContent)
      .toBe("Connected");
    expect(dashboardApi.getDashboard).toHaveBeenCalledTimes(1);
    expect(leakEventApi.getAll).toHaveBeenCalledTimes(1);

    const leakEventHandler = signalrMock.handlers.get("LeakEventRecorded");
    expect(leakEventHandler).toBeDefined();

    await act(async () => {
      leakEventHandler?.(liveEvent);
    });

    expect(container.textContent).toContain("Critical");
    expect(container.textContent).toContain("2 events");

    const valveStateHandler = signalrMock.handlers.get("ValveStateRecorded");
    expect(valveStateHandler).toBeDefined();

    await act(async () => {
      valveStateHandler?.(valveStateEvent);
    });

    expect(container.querySelector("[data-testid='valve-state']")?.textContent)
      .toBe("Open");

    await act(async () => {
      valveStateHandler?.({
        ...valveStateEvent,
        reportedState: "Closed",
        reportedAt: "2026-12-20T10:00:30Z",
      });
    });

    expect(container.querySelector("[data-testid='valve-state']")?.textContent)
      .toBe("Open");

    await act(async () => {
      leakEventHandler?.(liveEvent);
    });

    expect(container.textContent).toContain("2 events");

    await act(async () => {
      signalrMock.connection.reconnectedHandler?.();
      await new Promise((resolve) => setTimeout(resolve, 0));
    });

    expect(dashboardApi.getDashboard).toHaveBeenCalledTimes(2);
    expect(leakEventApi.getAll).toHaveBeenCalledTimes(2);

    await act(async () => {
      root?.unmount();
    });
    root = null;

    expect(signalrMock.connection.off).toHaveBeenCalledWith(
      "LeakEventRecorded",
      leakEventHandler,
    );
    expect(signalrMock.connection.off).toHaveBeenCalledWith(
      "ValveStateRecorded",
      valveStateHandler,
    );
    expect(signalrMock.connection.stop).toHaveBeenCalledTimes(1);
  });

  it("shows a device going offline and back online live", async () => {
    await act(async () => {
      root?.render(createElement(DashboardHarness));
      await new Promise((resolve) => setTimeout(resolve, 0));
    });
    const status = () =>
      container.querySelector("[data-testid='device-status']")?.textContent;
    const send = (deviceStatus: string) =>
      act(async () => {
        signalrMock.handlers.get("DeviceStatusRecorded")?.({
          deviceHardwareId: "ESP32-001",
          status: deviceStatus,
          lastSeenAt: "2026-12-20T10:02:00Z",
        });
      });

    expect(status()).toBe("Online");
    await send("Offline");
    expect(status()).toBe("Offline");
    await send("Online");
    expect(status()).toBe("Online");
  });

  it("shows loading, empty, error, and cleared states", async () => {
    await act(async () => {
      root?.render(
        createElement(LeakEventsPanel, {
          events: [],
          loading: true,
        }),
      );
    });
    expect(container.textContent).toContain("Loading leak events");

    await act(async () => {
      root?.render(createElement(LeakEventsPanel, { events: [] }));
    });
    expect(container.textContent).toContain("No leak events");

    await act(async () => {
      root?.render(
        createElement(LeakEventsPanel, {
          events: [],
          error: "History unavailable",
          onRetry: vi.fn(),
        }),
      );
    });
    expect(container.textContent).toContain("History unavailable");
    expect(container.textContent).toContain("Retry");

    const clearedEvent: LeakEventDto = {
      ...historicalEvent,
      status: "Resolved",
      resolvedAt: "2026-12-20T10:05:00Z",
    };
    await act(async () => {
      root?.render(
        createElement(LeakEventsPanel, {
          events: [clearedEvent],
        }),
      );
    });
    expect(container.textContent).toContain("Cleared");
    expect(container.textContent).toContain("Detected");
  });

  it("retains live events received while historical data is loading", async () => {
    let resolveDashboard!: (data: DashboardDto) => void;
    vi.mocked(dashboardApi.getDashboard).mockReturnValue(
      new Promise((resolve) => {
        resolveDashboard = resolve;
      }),
    );

    await act(async () => {
      root?.render(createElement(DashboardHarness));
      await new Promise((resolve) => setTimeout(resolve, 0));
    });

    const leakEventHandler = signalrMock.handlers.get("LeakEventRecorded");
    expect(leakEventHandler).toBeDefined();

    await act(async () => {
      leakEventHandler?.(liveEvent);
      leakEventHandler?.(liveEvent);
    });

    await act(async () => {
      resolveDashboard(dashboardData);
      await new Promise((resolve) => setTimeout(resolve, 0));
    });

    expect(container.textContent).toContain("2 events");
    expect(container.textContent).toContain("Critical");
  });
});
