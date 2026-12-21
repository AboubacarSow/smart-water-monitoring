import type { LeakEventDto } from "../types/dashboard";

function latestEventTimestamp(event: LeakEventDto): number {
  const timestamp = Date.parse(
    event.resolvedAt ?? event.acknowledgedAt ?? event.detectedAt,
  );
  return Number.isNaN(timestamp) ? 0 : timestamp;
}

export function mergeLeakEvents(
  ...eventLists: readonly (readonly LeakEventDto[])[]
): LeakEventDto[] {
  const eventsById = new Map<string, LeakEventDto>();

  for (const events of eventLists) {
    for (const event of events) {
      const current = eventsById.get(event.id);
      if (
        !current ||
        latestEventTimestamp(event) >= latestEventTimestamp(current)
      ) {
        eventsById.set(event.id, event);
      }
    }
  }

  return [...eventsById.values()].sort(
    (left, right) =>
      latestEventTimestamp(right) - latestEventTimestamp(left) ||
      Date.parse(right.detectedAt) - Date.parse(left.detectedAt),
  );
}
