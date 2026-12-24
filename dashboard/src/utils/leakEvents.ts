import type { LeakEventDto } from "../types/dashboard";

function latestEventTimestamp(event: LeakEventDto): number {
  const timestamp = Date.parse(
    event.resolvedAt ?? event.acknowledgedAt ?? event.detectedAt,
  );
  return Number.isNaN(timestamp) ? 0 : timestamp;
}

const STATUS_ORDER = ["Active", "Acknowledged", "Resolved"];
const SEVERITY_ORDER = ["Low", "Medium", "High", "Critical"];

// Status only moves forward and severity only rises, so the more advanced
// copy of an event is always the newer one.
function progress(event: LeakEventDto): number {
  return (
    STATUS_ORDER.indexOf(event.status) * SEVERITY_ORDER.length +
    SEVERITY_ORDER.indexOf(event.severity)
  );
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
        progress(event) >= progress(current)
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
