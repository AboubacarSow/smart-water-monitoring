
import type { LeakEventDto } from "../types/dashboard";

interface Props {
  events: LeakEventDto[];
}

function formatDate(value: string): string {
  const date = new Date(value);

  if (Number.isNaN(date.getTime())) return "Invalid date";

  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(date);
}

export default function LeakEventsPanel({ events }: Props) {
  const sortedEvents = [...events].sort(
    (a, b) =>
      new Date(b.detectedAt).getTime() -
      new Date(a.detectedAt).getTime(),
  );

  return (
    <section className="panel" id="leak-events-section">
      <div className="panel-heading">
        <div>
          <h2>Leak events</h2>
          <p>Detection and resolution history</p>
        </div>

        <span className="event-count">{events.length} events</span>
      </div>

      {sortedEvents.length === 0 ? (
        <div className="empty-state">
          <h3>No leak events</h3>
          <p>No leak events have been reported.</p>
        </div>
      ) : (
        <div className="leak-list">
          {sortedEvents.map((event) => (
            <article className="leak-item" key={event.id}>
              <div className="leak-main">
                <div className="leak-title">
                  <strong>
                    {event.deviceHardwareId} / {event.zoneHardwareId}
                  </strong>

                  <span
                    className={`severity-badge ${event.severity.toLowerCase()}`}
                  >
                    {event.severity}
                  </span>
                </div>

                <p>
                  {event.detectionSource.replace(/([a-z])([A-Z])/g, "$1 $2")}
                </p>

                <span className="leak-date">
                  Detected: {formatDate(event.detectedAt)}
                </span>
              </div>

              <span
                className={`status-badge ${event.status.toLowerCase()}`}
              >
                {event.status}
              </span>
            </article>
          ))}
        </div>
      )}
    </section>
  );
}
