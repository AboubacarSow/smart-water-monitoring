import { describe, expect, it } from "vitest";
import type { LeakEventDto } from "../types/dashboard";
import { mergeLeakEvents } from "./leakEvents";

const activeEvent: LeakEventDto = {
  id: "leak-1",
  deviceHardwareId: "ESP32-001",
  zoneHardwareId: "zone-1",
  detectionSource: "PhysicalSensor",
  severity: "High",
  status: "Active",
  detectedAt: "2026-12-20T10:00:00Z",
  acknowledgedAt: null,
  resolvedAt: null,
};

describe("mergeLeakEvents", () => {
  it("deduplicates by event id and keeps the newest status", () => {
    const resolvedEvent: LeakEventDto = {
      ...activeEvent,
      status: "Resolved",
      resolvedAt: "2026-12-20T10:05:00Z",
    };

    const events = mergeLeakEvents(
      [activeEvent],
      [resolvedEvent, activeEvent],
    );

    expect(events).toEqual([resolvedEvent]);
  });

  it("keeps the raised severity when an older copy arrives later", () => {
    const raised: LeakEventDto = { ...activeEvent, severity: "Critical" };

    expect(mergeLeakEvents([raised], [activeEvent])).toEqual([raised]);
  });

  it("sorts events by their latest transition in reverse chronological order", () => {
    const otherEvent: LeakEventDto = {
      ...activeEvent,
      id: "leak-2",
      detectedAt: "2026-12-20T10:03:00Z",
    };
    const resolvedEvent: LeakEventDto = {
      ...activeEvent,
      status: "Resolved",
      resolvedAt: "2026-12-20T10:05:00Z",
    };

    expect(mergeLeakEvents([activeEvent, otherEvent, resolvedEvent]).map(
      (event) => event.id,
    )).toEqual(["leak-1", "leak-2"]);
  });
});
