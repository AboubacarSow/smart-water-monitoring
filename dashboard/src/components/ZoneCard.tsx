import { useCallback, useEffect, useId, useRef, useState } from "react";
import type { DeviceZoneDto } from "../types/dashboard";
import type {
  ValveCommandDto,
  ValveCommandStatus,
  ValveCommandType,
  ValveState,
} from "../types/valveCommand";
import { valveCommandApi } from "../api/valveCommandApi";
import type { ValveDto, ValveReportedState } from "../types/valve";
import { valveApi } from "../api/valveApi";
import {
  Activity,
  AlertTriangle,
  Eye,
  History,
  Loader2,
  RefreshCw,
  Sparkles,
  X,
} from "lucide-react";
import ZoneTelemetryModal from "./ZoneTelemetryModal";

interface Props {
  deviceHardwareId: string;
  zone: DeviceZoneDto;
  hasActiveSensorLeak?: boolean;
  hasActiveAiAnomaly?: boolean;
  onValveStateChanged?: () => void;
}

interface ActiveCommandTracker {
  id: string;
  targetState: ValveState;
  type: ValveCommandType;
  status: ValveCommandStatus;
}

const COMMAND_POLL_INTERVAL_MS = 1500;
const COMMAND_POLL_MAX_ATTEMPTS = 12;

function formatDate(value: string | null): string {
  if (!value) return "Not reported";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "Invalid date";

  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(date);
}

function describeCommand(
  type: ValveCommandType,
  targetState: ValveState,
): { progress: string; done: string; name: string } {
  if (type === "ResetLockout") {
    return {
      progress: "Resetting lockout",
      done: "Lockout reset; the valve stays closed",
      name: "Reset lockout",
    };
  }
  if (type === "RecoverActuator") {
    return {
      progress: "Starting valve recovery",
      done: "Recovery started; checking that the flow stops",
      name: "Recover valve",
    };
  }
  return targetState === "Open"
    ? { progress: "Opening valve", done: "Valve opened", name: "Open valve" }
    : { progress: "Closing valve", done: "Valve closed", name: "Closed valve" };
}

function formatCommandId(value: string): string {
  return value.length > 12 ? `${value.slice(0, 8)}...` : value;
}

function FlowSparkline({
  points,
  onClick,
}: {
  points: number[];
  onClick: () => void;
}) {
  const gradientId = useId();
  if (points.length < 2) return null;

  const max = Math.max(...points, 1);
  const min = Math.min(...points, 0);
  const range = max - min || 1;
  const width = 124;
  const height = 32;

  const coords = points.map((val, idx) => {
    const x = (idx / (points.length - 1)) * (width - 6) + 3;
    const y = height - ((val - min) / range) * (height - 8) - 4;
    return { x, y };
  });

  const polylinePoints = coords
    .map((c) => `${c.x.toFixed(1)},${c.y.toFixed(1)}`)
    .join(" ");

  const areaPath =
    `M ${coords[0].x.toFixed(1)} ${height} ` +
    coords.map((c) => `L ${c.x.toFixed(1)} ${c.y.toFixed(1)}`).join(" ") +
    ` L ${coords[coords.length - 1].x.toFixed(1)} ${height} Z`;

  const last = coords[coords.length - 1];

  return (
    <button
      type="button"
      className="sparkline-button"
      onClick={onClick}
      title="Open interactive telemetry chart"
      aria-label="Open interactive telemetry chart"
    >
      <svg
        width={width}
        height={height}
        className="flow-sparkline"
        aria-hidden="true"
      >
        <defs>
          <linearGradient id={gradientId} x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="currentColor" stopOpacity="0.28" />
            <stop offset="100%" stopColor="currentColor" stopOpacity="0.02" />
          </linearGradient>
        </defs>
        <path d={areaPath} fill={`url(#${gradientId})`} />
        <polyline
          fill="none"
          stroke="currentColor"
          strokeWidth="2"
          strokeLinecap="round"
          strokeLinejoin="round"
          points={polylinePoints}
        />
        <circle cx={last.x} cy={last.y} r="2.75" fill="currentColor" />
      </svg>
    </button>
  );
}

export default function ZoneCard({
  deviceHardwareId,
  zone,
  hasActiveSensorLeak = false,
  hasActiveAiAnomaly = false,
  onValveStateChanged,
}: Props) {
  const measurement = zone.latestMeasurement;
  const flowMeasurements = [...zone.measurements].sort(
    (a, b) =>
      new Date(a.measuredAt).getTime() - new Date(b.measuredAt).getTime(),
  );

  const [showValveDetails, setShowValveDetails] = useState(false);
  const [valveDetails, setValveDetails] = useState<ValveDto | null>(null);
  const [valveDetailsLoading, setValveDetailsLoading] = useState(false);
  const [valveDetailsError, setValveDetailsError] = useState<string | null>(
    null,
  );

  const valveState: ValveReportedState =
    zone.valve?.reportedState ?? valveDetails?.reportedState ?? "Unknown";

  const [loading, setLoading] = useState(false);
  const [activeCommand, setActiveCommand] =
    useState<ActiveCommandTracker | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);
  const [feedbackType, setFeedbackType] = useState<"success" | "error" | null>(
    null,
  );

  const [historyOpen, setHistoryOpen] = useState(false);
  const [historyLoading, setHistoryLoading] = useState(false);
  const [historyError, setHistoryError] = useState<string | null>(null);
  const [commands, setCommands] = useState<ValveCommandDto[]>([]);

  const [telemetryOpen, setTelemetryOpen] = useState(false);

  const pollTimerRef = useRef<number | null>(null);
  const trackedCommandIdRef = useRef<string | null>(null);

  const stopCommandPolling = useCallback(() => {
    if (pollTimerRef.current !== null) {
      window.clearTimeout(pollTimerRef.current);
      pollTimerRef.current = null;
    }
    trackedCommandIdRef.current = null;
  }, []);

  const loadValveDetails = useCallback(async () => {
    setValveDetailsLoading(true);
    setValveDetailsError(null);

    try {
      const result = await valveApi.getByDeviceZone(
        deviceHardwareId,
        zone.hardwareId,
      );
      setValveDetails(result);
    } catch (error) {
      console.error("Failed to load valve details:", error);
      setValveDetails(null);
      setValveDetailsError("Unable to load valve details.");
    } finally {
      setValveDetailsLoading(false);
    }
  }, [deviceHardwareId, zone.hardwareId]);

  const startCommandPolling = useCallback(
    (commandId: string, targetState: ValveState, type: ValveCommandType) => {
      const schedulePoll = (attempt: number) => {
        pollTimerRef.current = window.setTimeout(async () => {
          if (trackedCommandIdRef.current !== commandId) return;

          try {
            const latestCommands = await valveCommandApi.getAllByDeviceZone(
              deviceHardwareId,
              zone.hardwareId,
              10,
            );
            if (trackedCommandIdRef.current !== commandId) return;

            setCommands(latestCommands);
            const matched = latestCommands.find(
              (item) => item.id === commandId,
            );

            if (matched) {
              if (matched.status === "Executed") {
                stopCommandPolling();
                setActiveCommand(null);
                setFeedback(
                  `${describeCommand(type, targetState).done} (${formatCommandId(commandId)})`,
                );
                setFeedbackType("success");
                void loadValveDetails();
                onValveStateChanged?.();
                return;
              }

              if (matched.status === "Failed") {
                stopCommandPolling();
                setActiveCommand(null);
                setFeedback(
                  matched.failureReason
                    ? `Command failed: ${matched.failureReason}`
                    : "Valve command failed on device.",
                );
                setFeedbackType("error");
                void loadValveDetails();
                onValveStateChanged?.();
                return;
              }

              if (matched.status === "Expired") {
                stopCommandPolling();
                setActiveCommand(null);
                setFeedback("Valve command expired before device responded.");
                setFeedbackType("error");
                return;
              }

              setActiveCommand({
                id: commandId,
                targetState,
                type,
                status: matched.status,
              });
            }

            if (attempt + 1 >= COMMAND_POLL_MAX_ATTEMPTS) {
              stopCommandPolling();
              setActiveCommand(null);
              setFeedback(
                `Command still pending (${formatCommandId(commandId)}). Check Command history.`,
              );
              setFeedbackType("success");
              return;
            }

            schedulePoll(attempt + 1);
          } catch (error) {
            console.error("Failed to poll valve command status:", error);
            if (attempt + 1 >= COMMAND_POLL_MAX_ATTEMPTS) {
              stopCommandPolling();
              setActiveCommand(null);
              return;
            }
            schedulePoll(attempt + 1);
          }
        }, COMMAND_POLL_INTERVAL_MS);
      };

      schedulePoll(0);
    },
    [
      deviceHardwareId,
      loadValveDetails,
      onValveStateChanged,
      stopCommandPolling,
      zone.hardwareId,
    ],
  );

  async function handleValveCommand(
    targetState: ValveState,
    type: ValveCommandType = "SetState",
  ) {
    stopCommandPolling();
    setLoading(true);
    setFeedback(null);
    setFeedbackType(null);

    try {
      const expiresAt = new Date(Date.now() + 60_000).toISOString();

      const result =
        type === "SetState"
          ? await valveCommandApi.registerValveCommand(
              deviceHardwareId,
              zone.hardwareId,
              { targetState, expiresAt },
            )
          : await valveCommandApi.registerSafetyCommand(
              deviceHardwareId,
              zone.hardwareId,
              type,
            );

      if (result.status === "Registered") {
        setFeedback(`Command queued (${formatCommandId(result.commandId)})`);
        setFeedbackType("success");
        setActiveCommand({
          id: result.commandId,
          targetState,
          type,
          status: "Pending",
        });
        trackedCommandIdRef.current = result.commandId;
        startCommandPolling(result.commandId, targetState, type);
      } else {
        setFeedback(`Registration failed: ${result.status}`);
        setFeedbackType("error");
      }
    } catch (error) {
      console.error("Valve command registration failed:", error);
      setFeedback("Unable to register valve command.");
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
      setHistoryError("Unable to load command history.");
    } finally {
      setHistoryLoading(false);
    }
  }

  async function openCommandHistory() {
    setHistoryOpen(true);
    await loadCommandHistory();
  }

  async function openValveDetails() {
    setShowValveDetails(true);
    await loadValveDetails();
  }

  const sortedCommands = [...commands].sort(
    (a, b) =>
      new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime(),
  );

  useEffect(() => {
    return () => {
      stopCommandPolling();
    };
  }, [stopCommandPolling]);

  useEffect(() => {
    if (!feedback) return;

    const timerId = window.setTimeout(() => {
      setFeedback(null);
      setFeedbackType(null);
    }, 5000);

    return () => {
      window.clearTimeout(timerId);
    };
  }, [feedback]);

  useEffect(() => {
    if (!showValveDetails && !historyOpen) return;

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setShowValveDetails(false);
        setHistoryOpen(false);
      }
    };

    window.addEventListener("keydown", handleKeyDown);
    return () => {
      window.removeEventListener("keydown", handleKeyDown);
    };
  }, [showValveDetails, historyOpen]);

  function handleLockoutReset() {
    if (
      window.confirm(
        `Reset the leak lockout for ${zone.name}? Make sure the leak is repaired. The valve stays closed until you open it.`,
      )
    ) {
      void handleValveCommand("Closed", "ResetLockout");
    }
  }

  const safety = zone.valve?.safety;
  const lockedOut = safety?.zoneState === "Lockout";
  const valveFault = safety?.actuatorStatus === "Fault";
  const recovering = safety?.recoveryPending ?? false;
  const commandBusy = loading || activeCommand !== null;

  return (
    <article
      className={`zone-card ${!zone.isEnabled ? "is-disabled" : ""} ${hasActiveSensorLeak ? "has-active-leak" : hasActiveAiAnomaly ? "has-ai-anomaly" : ""}`}
    >
      {/* 1. Clean Header: Identity + Single Authoritative Valve Status */}
      <div className="zone-header">
        <div>
          <div className="zone-title-group">
            <h4>{zone.name}</h4>
            <span className="zone-hardware-id">{zone.hardwareId}</span>
            {hasActiveSensorLeak && (
              <span
                className="zone-leak-badge"
                title="Physical sensor detected a leak and closed the valve"
              >
                <AlertTriangle size={12} strokeWidth={2.2} />
                <span>Sensor leak</span>
              </span>
            )}
            {lockedOut && (
              <span
                className="zone-leak-badge"
                title="The valve cannot be opened until the lockout is reset"
              >
                <AlertTriangle size={12} strokeWidth={2.2} />
                <span>Locked out</span>
              </span>
            )}
            {valveFault && (
              <span
                className="zone-leak-badge"
                title="Water kept flowing after the valve was closed"
              >
                <AlertTriangle size={12} strokeWidth={2.2} />
                <span>{recovering ? "Recovering valve" : "Valve fault"}</span>
              </span>
            )}
            {hasActiveAiAnomaly && (
              <span
                className="zone-ai-badge"
                title="On-device AI model detected a flow anomaly (advisory only)"
              >
                <Sparkles size={12} strokeWidth={2.2} />
                <span>AI anomaly</span>
              </span>
            )}
          </div>
          <span className="zone-substatus">
            {zone.isEnabled ? "Monitoring active" : "Zone disabled"} · Updated{" "}
            {formatDate(measurement?.measuredAt ?? null)}
          </span>
        </div>

        <span className={`valve-pill ${valveState.toLowerCase()}`}>
          <span className="valve-dot" />
          Valve: {valveState}
        </span>
      </div>

      <div className="zone-metrics">
        <div className="metric">
          <span className="metric-label">Flow rate</span>
          <div className="metric-value-row">
            <strong>
              {measurement
                ? measurement.flowRateLitersPerMinute.toFixed(2)
                : "—"}
            </strong>
            <span className="metric-unit">L/min</span>
          </div>
          <FlowSparkline
            points={flowMeasurements.map(
              (item) => item.flowRateLitersPerMinute,
            )}
            onClick={() => setTelemetryOpen(true)}
          />
        </div>

        <div className="metric">
          <span className="metric-label">Total volume</span>
          <div className="metric-value-row">
            <strong>
              {measurement ? measurement.totalVolumeLiters.toFixed(2) : "—"}
            </strong>
            <span className="metric-unit">Liters</span>
          </div>
        </div>
      </div>

      <div className="valve-controls">
        {activeCommand && (
          <div className="command-progress-banner" role="status">
            <Loader2 size={14} className="icon-spin" />
            <span>
              {
                describeCommand(activeCommand.type, activeCommand.targetState)
                  .progress
              }
              …
            </span>
            <span
              className={`command-status ${activeCommand.status.toLowerCase()}`}
            >
              {activeCommand.status}
            </span>
          </div>
        )}

        <div className="valve-actions">
          <button
            type="button"
            className="open-valve-button"
            disabled={
              commandBusy ||
              !zone.isEnabled ||
              valveState === "Open" ||
              lockedOut ||
              valveFault
            }
            onClick={() => void handleValveCommand("Open")}
          >
            {loading ? "Sending..." : "Open valve"}
          </button>

          <button
            type="button"
            className="close-valve-button"
            disabled={commandBusy || !zone.isEnabled || valveState === "Closed"}
            onClick={() => void handleValveCommand("Closed")}
          >
            {loading ? "Sending..." : "Close valve"}
          </button>
        </div>

        {(lockedOut || valveFault) && (
          <div className="valve-actions">
            {lockedOut && (
              <button
                type="button"
                className="close-valve-button"
                disabled={
                  commandBusy ||
                  !zone.isEnabled ||
                  safety?.leakStatus !== "Dry"
                }
                title={
                  safety?.leakStatus === "Dry"
                    ? undefined
                    : "Available once the leak sensor is dry"
                }
                onClick={handleLockoutReset}
              >
                Reset lockout
              </button>
            )}
            {valveFault && (
              <button
                type="button"
                className="close-valve-button"
                disabled={commandBusy || !zone.isEnabled || recovering}
                onClick={() =>
                  void handleValveCommand("Closed", "RecoverActuator")
                }
              >
                {recovering ? "Recovering..." : "Recover valve"}
              </button>
            )}
          </div>
        )}

        <div className="zone-utility-bar">
          <button
            type="button"
            className="ghost-link-button"
            onClick={() => setTelemetryOpen(true)}
          >
            <Activity size={14} />
            <span>Telemetry chart</span>
          </button>

          <div className="zone-utility-group">
            <button
              type="button"
              className="ghost-link-button"
              onClick={() => void openValveDetails()}
            >
              <Eye size={14} />
              <span>Valve details</span>
            </button>

            <button
              type="button"
              className="ghost-link-button"
              onClick={() => void openCommandHistory()}
            >
              <History size={14} />
              <span>History</span>
            </button>
          </div>
        </div>
      </div>

      {/* Compact Toast Feedback */}
      {feedback && (
        <div
          className={`command-toast ${feedbackType}`}
          role={feedbackType === "error" ? "alert" : "status"}
          aria-live="polite"
        >
          <span>{feedback}</span>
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

      {/* Interactive Telemetry Chart Modal */}
      {telemetryOpen && (
        <ZoneTelemetryModal
          deviceHardwareId={deviceHardwareId}
          zoneHardwareId={zone.hardwareId}
          zoneName={zone.name}
          liveMeasurements={zone.measurements}
          onClose={() => setTelemetryOpen(false)}
        />
      )}

      {/* Valve Details Modal */}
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
            onClick={(e) => e.stopPropagation()}
          >
            <div className="modal-header">
              <div>
                <h2 id="valve-details-title">Valve details</h2>
                <p>
                  {zone.name} ({zone.hardwareId})
                </p>
              </div>
              <button
                type="button"
                className="modal-close-button"
                onClick={() => setShowValveDetails(false)}
                aria-label="Close details"
              >
                <X size={18} />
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
                  <strong
                    className={`valve-pill ${valveDetails.reportedState.toLowerCase()}`}
                  >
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
              </div>
            ) : (
              <p className="details-message">No valve details available.</p>
            )}
          </section>
        </div>
      )}

      {/* Command History Modal */}
      {historyOpen && (
        <div className="modal-overlay" onClick={() => setHistoryOpen(false)}>
          <section
            className="valve-details-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="command-history-title"
            onClick={(e) => e.stopPropagation()}
          >
            <div className="modal-header">
              <div>
                <h2 id="command-history-title">Command history</h2>
                <p>
                  {zone.name} · Latest {commands.length} commands
                </p>
              </div>
              <div className="modal-header-actions">
                <button
                  type="button"
                  className="ghost-link-button"
                  disabled={historyLoading}
                  onClick={() => void loadCommandHistory()}
                >
                  <RefreshCw
                    size={14}
                    className={historyLoading ? "icon-spin" : ""}
                  />
                  <span>{historyLoading ? "Refreshing" : "Refresh"}</span>
                </button>
                <button
                  type="button"
                  className="modal-close-button"
                  onClick={() => setHistoryOpen(false)}
                  aria-label="Close history"
                >
                  <X size={18} />
                </button>
              </div>
            </div>

            {historyLoading && commands.length === 0 ? (
              <p className="details-message">Loading command history...</p>
            ) : historyError ? (
              <p className="details-message error">{historyError}</p>
            ) : sortedCommands.length === 0 ? (
              <p className="details-message">
                No valve commands registered for this zone yet.
              </p>
            ) : (
              <ul className="command-list">
                {sortedCommands.map((command) => (
                  <li className="command-item" key={command.id}>
                    <div className="command-item-header">
                      <div>
                        <strong>{describeCommand(command.type, command.targetState).name}</strong>
                        <span className="command-id">
                          {formatCommandId(command.id)}
                        </span>
                      </div>
                      <span
                        className={`command-status ${command.status.toLowerCase()}`}
                      >
                        {command.status}
                      </span>
                    </div>
                    <div className="command-dates">
                      <span>Created: {formatDate(command.createdAt)}</span>
                      {command.executedAt && (
                        <span>Executed: {formatDate(command.executedAt)}</span>
                      )}
                    </div>
                    {command.status === "Failed" && command.failureReason && (
                      <p className="command-failure">{command.failureReason}</p>
                    )}
                  </li>
                ))}
              </ul>
            )}
          </section>
        </div>
      )}
    </article>
  );
}
