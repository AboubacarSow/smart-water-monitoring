
import { useEffect, useState } from "react";
import type { DeviceZoneDto } from "../types/dashboard";
import type { ValveCommandDto, ValveState } from "../types/valveCommand";
import { valveCommandApi } from "../api/valveCommandApi";
import type { ValveDto, ValveReportedState } from "../types/valve";
import { valveApi } from "../api/valveApi";
import { Eye, X } from "lucide-react";

interface Props {
  deviceHardwareId: string,
  zone: DeviceZoneDto;
}

function formatDate(value: string | null): string {
  if (!value) return "Not reported";

  const date = new Date(value);

  if (Number.isNaN(date.getTime())) return "Invalid date";

  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(date);
}



function formatCommandId(value: string): string {
  return value.length > 12 ? `${value.slice(0, 8)}...` : value;
}

export default function ZoneCard({
  deviceHardwareId,
  zone }: Props) {
  const measurement = zone.latestMeasurement;
  const [showValveDetails, setShowValveDetails] = useState(false);

  const [valveDetails, setValveDetails] = useState<ValveDto | null>(null);
  const [valveDetailsLoading, setValveDetailsLoading] = useState(true);
  const [valveDetailsError, setValveDetailsError] = useState<string | null>(null);
  const valveState: ValveReportedState =
    valveDetails?.reportedState ??
    zone.valve?.reportedState ??
    "Unknown";

  const [loading, setLoading] = useState(false);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [feedbackType, setFeedbackType] = useState<
    "success" | "error" | null
  >(null);

  const [historyOpen, setHistoryOpen] = useState(false);
  const [historyLoading, setHistoryLoading] = useState(false);
  const [historyError, setHistoryError] = useState<string | null>(null);
  const [commands, setCommands] = useState<ValveCommandDto[]>([]);



  async function handleValveCommand(targetState: ValveState) {
    setLoading(true);
    setFeedback(null);
    setFeedbackType(null);

    try {
      const expiresAt = new Date(
        Date.now() + 60_000,
      ).toISOString();

      const result = await valveCommandApi.registerValveCommand(
        deviceHardwareId,
        zone.hardwareId,
        {
          targetState,
          expiresAt,
        },
      );

      if (result.status === "Registered") {
        setFeedback(
          `Command registered successfully. Command ID: ${result.commandId}`,
        );
        setFeedbackType("success");
      } else {
        setFeedback(`Command registration failed: ${result.status}`);
        setFeedbackType("error");
      }
    } catch (error) {
      console.error("Valve command registration failed:", error);

      setFeedback(
        "Unable to register valve command. Please try again.",
      );
      setFeedbackType("error");
    } finally {
      setLoading(false);
    }
  }



  async function loadCommandHistory() {
    setHistoryLoading(true);
    setHistoryError(null);

    try {
      const result = await valveCommandApi.getAllByDeviceZone(
        deviceHardwareId,
        zone.hardwareId,
        10,
      );

      setCommands(result);
    } catch (error) {
      console.error("Failed to load valve command history:", error);
      setHistoryError("Unable to load command history. Please try again.");
    } finally {
      setHistoryLoading(false);
    }
  }

  async function toggleCommandHistory() {
    if (historyOpen) {
      setHistoryOpen(false);
      return;
    }

    setHistoryOpen(true);
    await loadCommandHistory();
  }



  const sortedCommands = [...commands].sort(
    (a, b) =>
      new Date(b.createdAt).getTime() -
      new Date(a.createdAt).getTime(),
  );




  useEffect(() => {
    let cancelled = false;

    async function loadValveDetails() {
      setValveDetailsLoading(true);
      setValveDetailsError(null);

      try {
        const result = await valveApi.getByDeviceZone(
          deviceHardwareId,
          zone.hardwareId,
        );

        if (!cancelled) {
          setValveDetails(result);
        }
      } catch (error) {
        console.error("Failed to load valve details:", error);

        if (!cancelled) {
          setValveDetails(null);
          setValveDetailsError("Unable to load valve details.");
        }
      } finally {
        if (!cancelled) {
          setValveDetailsLoading(false);
        }
      }
    }

    void loadValveDetails();

    return () => {
      cancelled = true;
    };
  }, [deviceHardwareId, zone.hardwareId]);

  return (
    <article className="zone-card">
      <div className="zone-header">
        <div>
          <h4>{zone.name}</h4>
          <span className="zone-hardware-id">{zone.hardwareId}</span>
        </div>

        <span
          className={`status-badge ${zone.isEnabled ? "enabled" : "disabled"}`}
        >
          {zone.isEnabled ? "Enabled" : "Disabled"}
        </span>
      </div>

      <div className="zone-metrics">
        <div className="metric">
          <span className="metric-label">Flow rate</span>
          <strong>
            {measurement
              ? `${measurement.flowRateLitersPerMinute.toFixed(2)}`
              : "—"}
          </strong>
          <span className="metric-unit">L/min</span>
        </div>

        <div className="metric">
          <span className="metric-label">Total volume</span>
          <strong>
            {measurement
              ? measurement.totalVolumeLiters.toFixed(2)
              : "—"}
          </strong>
          <span className="metric-unit">Liters</span>
        </div>
      </div>

      <div className="valve-details">
        <div className="section-heading">
          <h3>Valve details</h3>
          <span className={`valve-state ${valveState.toLowerCase()}`}>
            {valveState}
          </span>
        </div>
        <button
          type="button"
          className="view-details-button"
          onClick={() => setShowValveDetails(true)}
        >
          <Eye size={16} />
          <span>View details</span>
        </button>


      </div>

      <div className="zone-footer">
        <div className="valve-information">
          <span className="metric-label">Reported valve state</span>
          <span className={`valve-state ${valveState.toLowerCase()}`}>
            {valveState}
          </span>
        </div>

        <div className="measurement-time">
          <span className="metric-label">Last measurement</span>
          <span>{formatDate(measurement?.measuredAt ?? null)}</span>
        </div>
      </div>

      <div className="valve-controls">
        <span className="metric-label">Valve controls</span>

        <div className="valve-actions">
          <button
            type="button"
            className="open-valve-button"
            disabled={
              loading ||
              !zone.isEnabled ||
              valveState === "Open"
            }
            onClick={() => void handleValveCommand("Open")}
          >
            {loading ? "Processing..." : "Open valve"}
          </button>

          <button
            type="button"
            className="close-valve-button"
            disabled={
              loading ||
              !zone.isEnabled ||
              valveState === "Closed"
            }
            onClick={() => void handleValveCommand("Closed")}
          >
            {loading ? "Processing..." : "Close valve"}
          </button>
        </div>
      </div>

      {feedback && (
        <div
          className={`command-toast ${feedbackType}`}
          role={feedbackType === "error" ? "alert" : "status"}
          aria-live="polite"
        >
          <div>
            <strong>
              {feedbackType === "success"
                ? "Command registered"
                : "Command failed"}
            </strong>
            <p>{feedback}</p>
          </div>

          <button
            type="button"
            className="toast-close"
            aria-label="Dismiss notification"
            onClick={() => {
              setFeedback(null);
              setFeedbackType(null);
            }}
          >
            ×
          </button>
        </div>
      )}

      <div className="command-history">
        <div className="history-heading">
          <span className="metric-label">Valve command history</span>

          <button
            type="button"
            className="history-toggle"
            onClick={() => void toggleCommandHistory()}
            aria-expanded={historyOpen}
          >
            {historyOpen ? "Hide history" : "View history"}
          </button>
        </div>

        {historyOpen && (
          <div className="history-content">
            <div className="history-toolbar">
              <span>
                Latest {commands.length} command
                {commands.length === 1 ? "" : "s"}
              </span>

              <button
                type="button"
                className="refresh-button"
                disabled={historyLoading}
                onClick={() => void loadCommandHistory()}
              >
                {historyLoading ? "Refreshing..." : "Refresh"}
              </button>
            </div>

            {historyLoading && commands.length === 0 && (
              <p className="history-message">Loading command history...</p>
            )}

            {historyError && (
              <p className="history-error">{historyError}</p>
            )}

            {!historyLoading &&
              !historyError &&
              commands.length === 0 && (
                <p className="history-message">
                  No valve commands have been registered for this zone.
                </p>
              )}

            {sortedCommands.length > 0 && (
              <ul className="command-list">
                {sortedCommands.map((command) => (
                  <li className="command-item" key={command.id}>
                    <div className="command-item-header">
                      <div className="command-target">
                        <strong>{command.targetState} valve</strong>
                        <span className="command-id">
                          ID: {formatCommandId(command.id)}
                        </span>
                      </div>

                      <span
                        className={`command-status ${command.status.toLowerCase()}`}
                      >
                        {command.status}
                      </span>
                    </div>

                    <div className="command-dates">
                      <div>
                        <span>Created</span>
                        <time>{formatDate(command.createdAt)}</time>
                      </div>

                      <div>
                        <span>Expires</span>
                        <time>{formatDate(command.expiresAt)}</time>
                      </div>

                      {command.acknowledgedAt && (
                        <div>
                          <span>Acknowledged</span>
                          <time>{formatDate(command.acknowledgedAt)}</time>
                        </div>
                      )}

                      {command.executedAt && (
                        <div>
                          <span>Executed</span>
                          <time>{formatDate(command.executedAt)}</time>
                        </div>
                      )}
                    </div>

                    {command.status === "Failed" &&
                      command.failureReason && (
                        <p className="command-failure">
                          {command.failureReason}
                        </p>
                      )}
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}
      </div>

      {showValveDetails && (
        <div
          className="modal-overlay"
          onClick={() => setShowValveDetails(false)}
        >
          <section
            className="valve-details-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="valve-details-title"
            onClick={(event) => event.stopPropagation()}
          >
            <div className="modal-header">
              <div>
                <h2 id="valve-details-title">Valve details</h2>
                <p>{zone.name}</p>
              </div>

              <button
                type="button"
                className="modal-close-button"
                onClick={() => setShowValveDetails(false)}
                aria-label="Close details"
              >
                <X size={20} />
              </button>
            </div>

            {valveDetailsLoading ? (
              <p className="details-message">Loading valve details...</p>
            ) : valveDetailsError ? (
              <p className="details-message error">{valveDetailsError}</p>
            ) : valveDetails ? (
              <div className="modal-details-grid">
                <div className="modal-detail-item">
                  <span>Valve ID</span>
                  <strong>{valveDetails.id}</strong>
                </div>

                <div className="modal-detail-item">
                  <span>Device</span>
                  <strong>{valveDetails.deviceHardwareId}</strong>
                </div>

                <div className="modal-detail-item">
                  <span>Zone</span>
                  <strong>{valveDetails.zoneHardwareId}</strong>
                </div>

                <div className="modal-detail-item">
                  <span>Reported state</span>
                  <strong className={`valve-state ${valveDetails.reportedState.toLowerCase()}`}>
                    {valveDetails.reportedState}
                  </strong>
                </div>

                <div className="modal-detail-item">
                  <span>Last reported</span>
                  <strong>{formatDate(valveDetails.lastReportedAt)}</strong>
                </div>

                <div className="modal-detail-item">
                  <span>Last state change</span>
                  <strong>{formatDate(valveDetails.lastStateChangedAt)}</strong>
                </div>

                <div className="modal-detail-item">
                  <span>Created at</span>
                  <strong>{formatDate(valveDetails.createdAt)}</strong>
                </div>
              </div>
            ) : (
              <p className="details-message">No valve details available.</p>
            )}
          </section>
        </div>
      )}
    </article>
  );
}
