import { useEffect, useMemo, useState } from "react";
import { Droplets, ShieldAlert, Sparkles } from "lucide-react";
import { leakEventApi } from "../api/leakEventApi";
import type {
  LeakDetectionSource,
  LeakEventDto,
  LeakEventStatus,
  LeakSeverity,
} from "../types/dashboard";

interface Props {
  events: LeakEventDto[];
  loading?: boolean;
  error?: string | null;
  onRetry?: () => void;
  onEventUpdated?: (event: LeakEventDto) => void;
}

type StatusFilter = "All" | LeakEventStatus;
type SeverityFilter = "All" | LeakSeverity;
type SourceFilter = "All" | LeakDetectionSource;

const STATUS_FILTERS: StatusFilter[] = [
  "All",
  "Active",
  "Acknowledged",
  "Resolved",
];

const SEVERITY_FILTERS: SeverityFilter[] = [
  "All",
  "Critical",
  "High",
  "Medium",
  "Low",
];

const SOURCE_FILTERS: { value: SourceFilter; label: string }[] = [
  { value: "All", label: "All sources" },
  { value: "PhysicalSensor", label: "Physical Sensor" },
  { value: "AnomalyDetection", label: "AI Model" },
  { value: "RuleBased", label: "Rule Based" },
];

function formatDate(value: string): string {
  const date = new Date(value);

  if (Number.isNaN(date.getTime())) return "Invalid date";

  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(date);
}

function formatRelativeTime(value: string, nowMs: number): string {
  const timestamp = new Date(value).getTime();
  if (Number.isNaN(timestamp)) return "";

  const diffSeconds = Math.max(0, Math.floor((nowMs - timestamp) / 1000));
  if (diffSeconds < 60) return "Just now";

  const diffMinutes = Math.floor(diffSeconds / 60);
  if (diffMinutes < 60) return `${diffMinutes}m ago`;

  const diffHours = Math.floor(diffMinutes / 60);
  if (diffHours < 24) return `${diffHours}h ago`;

  const diffDays = Math.floor(diffHours / 24);
  return `${diffDays}d ago`;
}

function SourceBadge({ source }: { source: LeakDetectionSource }) {
  if (source === "AnomalyDetection") {
    return (
      <span
        className="leak-source-tag ai"
        title="Detected by on-device ESP32 AI model (advisory only; no automatic valve shutoff)"
      >
        <Sparkles size={12} strokeWidth={2.2} />
        <span>AI Model · Advisory</span>
      </span>
    );
  }

  if (source === "PhysicalSensor") {
    return (
      <span
        className="leak-source-tag sensor"
        title="Detected by physical leak/rain sensor (triggers automatic local valve shutoff)"
      >
        <Droplets size={12} strokeWidth={2.2} />
        <span>Physical Sensor · Auto-shutoff</span>
      </span>
    );
  }

  return (
    <span className="leak-source-tag rule">
      <ShieldAlert size={12} strokeWidth={2.2} />
      <span>Rule Based</span>
    </span>
  );
}

export default function LeakEventsPanel({
  events,
  loading = false,
  error = null,
  onRetry,
  onEventUpdated,
}: Props) {
  const [updatingId, setUpdatingId] = useState<string | null>(null);
  const [updateError, setUpdateError] = useState<string | null>(null);

  async function updateAlert(id: string, action: "acknowledge" | "resolve") {
    setUpdatingId(id);
    setUpdateError(null);
    try {
      onEventUpdated?.(await leakEventApi.updateAiAlert(id, action));
    } catch (error) {
      console.error("Failed to update AI alert:", error);
      setUpdateError(`Unable to ${action} the alert. Please try again.`);
    } finally {
      setUpdatingId(null);
    }
  }

  const [statusFilter, setStatusFilter] = useState<StatusFilter>("All");
  const [severityFilter, setSeverityFilter] = useState<SeverityFilter>("All");
  const [sourceFilter, setSourceFilter] = useState<SourceFilter>("All");
  const [nowMs, setNowMs] = useState<number>(() => Date.now());

  useEffect(() => {
    const intervalId = window.setInterval(() => {
      setNowMs(Date.now());
    }, 30_000);

    return () => {
      window.clearInterval(intervalId);
    };
  }, []);

  const statusCounts = useMemo(() => {
    const counts: Record<StatusFilter, number> = {
      All: events.length,
      Active: 0,
      Acknowledged: 0,
      Resolved: 0,
    };

    for (const event of events) {
      counts[event.status] += 1;
    }

    return counts;
  }, [events]);

  const filteredEvents = useMemo(() => {
    return [...events]
      .filter((event) => {
        if (statusFilter !== "All" && event.status !== statusFilter) {
          return false;
        }
        if (severityFilter !== "All" && event.severity !== severityFilter) {
          return false;
        }
        if (sourceFilter !== "All" && event.detectionSource !== sourceFilter) {
          return false;
        }
        return true;
      })
      .sort(
        (a, b) =>
          new Date(
            b.resolvedAt ?? b.acknowledgedAt ?? b.detectedAt,
          ).getTime() -
          new Date(
            a.resolvedAt ?? a.acknowledgedAt ?? a.detectedAt,
          ).getTime(),
      );
  }, [events, statusFilter, severityFilter, sourceFilter]);

  const hasActiveFilter =
    statusFilter !== "All" ||
    severityFilter !== "All" ||
    sourceFilter !== "All";

  return (
    <section className="panel" id="leak-events-section">
      <div className="panel-heading">
        <div>
          <h2>Leak events</h2>
          <p>
            Physical sensor shutoffs and on-device AI flow anomaly alerts
          </p>
        </div>

        <span className="event-count">
          {hasActiveFilter
            ? `${filteredEvents.length} of ${events.length} events`
            : `${events.length} ${events.length === 1 ? "event" : "events"}`}
        </span>
      </div>

      {events.length > 0 && (
        <div className="leak-filters-bar">
          <div
            className="segmented-control"
            role="group"
            aria-label="Filter leak events by status"
          >
            {STATUS_FILTERS.map((status) => (
              <button
                key={status}
                type="button"
                className={statusFilter === status ? "is-active" : ""}
                onClick={() => setStatusFilter(status)}
              >
                {status} ({statusCounts[status]})
              </button>
            ))}
          </div>

          <div className="leak-select-group">
            <label className="leak-severity-filter">
              <span>Source</span>
              <select
                className="leak-severity-select"
                value={sourceFilter}
                onChange={(event) =>
                  setSourceFilter(event.target.value as SourceFilter)
                }
              >
                {SOURCE_FILTERS.map((option) => (
                  <option key={option.value} value={option.value}>
                    {option.label}
                  </option>
                ))}
              </select>
            </label>

            <label className="leak-severity-filter">
              <span>Severity</span>
              <select
                className="leak-severity-select"
                value={severityFilter}
                onChange={(event) =>
                  setSeverityFilter(event.target.value as SeverityFilter)
                }
              >
                {SEVERITY_FILTERS.map((severity) => (
                  <option key={severity} value={severity}>
                    {severity === "All" ? "All severities" : severity}
                  </option>
                ))}
              </select>
            </label>
          </div>
        </div>
      )}

      {updateError && (
        <div className="leak-history-error" role="alert">
          <span>{updateError}</span>
        </div>
      )}

      {error && (
        <div className="leak-history-error" role="alert">
          <span>{error}</span>
          {onRetry && (
            <button
              type="button"
              className="refresh-button"
              onClick={onRetry}
              disabled={loading}
            >
              Retry
            </button>
          )}
        </div>
      )}

      {loading && events.length === 0 ? (
        <div className="leak-history-loading" role="status">
          <div className="loading-indicator" />
          <p>Loading leak events...</p>
        </div>
      ) : events.length === 0 && !error ? (
        <div className="empty-state">
          <h3>No leak events</h3>
          <p>No leak events have been reported.</p>
        </div>
      ) : events.length > 0 && filteredEvents.length === 0 ? (
        <div className="empty-state">
          <h3>No matching leak events</h3>
          <p>
            No leak events match the selected status, source, and severity
            filters.
          </p>
          <button
            type="button"
            className="refresh-button"
            onClick={() => {
              setStatusFilter("All");
              setSourceFilter("All");
              setSeverityFilter("All");
            }}
          >
            Reset filters
          </button>
        </div>
      ) : (
        <div className="leak-list" aria-live="polite" aria-relevant="additions text">
          {filteredEvents.map((event) => {
            const eventTime =
              event.status === "Resolved" && event.resolvedAt
                ? event.resolvedAt
                : event.detectedAt;
            const relativeTime = formatRelativeTime(eventTime, nowMs);
            const absoluteTime = formatDate(event.detectedAt);
            const clearedTime =
              event.status === "Resolved" && event.resolvedAt
                ? formatDate(event.resolvedAt)
                : null;

            return (
              <article className="leak-item" key={event.id}>
                <div className="leak-main">
                  <div className="leak-title">
                    <strong>
                      {event.deviceHardwareId} / {event.zoneHardwareId}
                    </strong>

                    <SourceBadge source={event.detectionSource} />

                    <span
                      className={`severity-badge ${event.severity.toLowerCase()}`}
                    >
                      {event.severity}
                    </span>
                  </div>

                  <span className="leak-date" title={absoluteTime}>
                    {clearedTime ? "Cleared" : "Detected"}{" "}
                    {relativeTime ? `${relativeTime} · ` : ""}
                    {clearedTime ?? absoluteTime}
                    {clearedTime && (
                      <span className="leak-detected-date">
                        {" "}
                        · Detected {absoluteTime}
                      </span>
                    )}
                  </span>

                  {event.detectionSource === "AnomalyDetection" &&
                    event.status !== "Resolved" && (
                      <div className="leak-actions">
                        {event.status === "Active" && (
                          <button
                            type="button"
                            className="ghost-link-button"
                            disabled={updatingId !== null}
                            onClick={() =>
                              void updateAlert(event.id, "acknowledge")
                            }
                          >
                            Acknowledge
                          </button>
                        )}
                        <button
                          type="button"
                          className="ghost-link-button"
                          disabled={updatingId !== null}
                          onClick={() => void updateAlert(event.id, "resolve")}
                        >
                          Resolve
                        </button>
                      </div>
                    )}
                </div>

                <span
                  className={`status-badge ${event.status.toLowerCase()}`}
                >
                  {event.status === "Resolved" ? "Cleared" : event.status}
                </span>
              </article>
            );
          })}
        </div>
      )}
    </section>
  );
}
