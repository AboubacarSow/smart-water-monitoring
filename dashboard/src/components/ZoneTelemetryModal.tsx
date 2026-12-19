import { useCallback, useEffect, useId, useMemo, useState } from "react";
import { RefreshCw, X } from "lucide-react";
import { telemetryApi } from "../api/telemetryApi";
import type { TelemetryDto } from "../types/dashboard";

type TimeRangeKey = "15m" | "1h" | "6h" | "24h" | "all";
type MetricKey = "flow" | "volume";

interface Props {
  deviceHardwareId: string;
  zoneHardwareId: string;
  zoneName: string;
  liveMeasurements: TelemetryDto[];
  onClose: () => void;
}

const TIME_RANGES: { key: TimeRangeKey; label: string; minutes: number | null }[] = [
  { key: "15m", label: "15m", minutes: 15 },
  { key: "1h", label: "1h", minutes: 60 },
  { key: "6h", label: "6h", minutes: 360 },
  { key: "24h", label: "24h", minutes: 1440 },
  { key: "all", label: "All", minutes: null },
];

function getMeasurementKey(item: TelemetryDto): string {
  return item.messageId ?? item.measurementId ?? item.measuredAt;
}

function formatAxisTime(value: string, includeDate: boolean): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "";

  return new Intl.DateTimeFormat(undefined, {
    ...(includeDate ? { month: "short", day: "numeric" } : {}),
    hour: "2-digit",
    minute: "2-digit",
    second: includeDate ? undefined : "2-digit",
  }).format(date);
}

function formatFullDate(value: string): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return "Invalid date";

  return new Intl.DateTimeFormat(undefined, {
    dateStyle: "medium",
    timeStyle: "medium",
  }).format(date);
}

export default function ZoneTelemetryModal({
  deviceHardwareId,
  zoneHardwareId,
  zoneName,
  liveMeasurements,
  onClose,
}: Props) {
  const gradientId = useId();
  const [range, setRange] = useState<TimeRangeKey>("1h");
  const [metric, setMetric] = useState<MetricKey>("flow");
  const [history, setHistory] = useState<TelemetryDto[]>([]);
  const [cutoffMs, setCutoffMs] = useState<number | null>(null);
  const [refreshTick, setRefreshTick] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [hoveredIndex, setHoveredIndex] = useState<number | null>(null);

  const handleRangeChange = useCallback((nextRange: TimeRangeKey) => {
    setRange(nextRange);
    setHoveredIndex(null);
    setLoading(true);
    setError(null);
  }, []);

  const handleManualRefresh = useCallback(() => {
    setLoading(true);
    setError(null);
    setRefreshTick((tick) => tick + 1);
  }, []);

  useEffect(() => {
    let cancelled = false;
    const rangeConfig = TIME_RANGES.find((r) => r.key === range);
    const nextCutoff =
      rangeConfig && rangeConfig.minutes !== null
        ? Date.now() - rangeConfig.minutes * 60_000
        : null;
    const from =
      nextCutoff !== null ? new Date(nextCutoff).toISOString() : undefined;

    const fetchTelemetry = async () => {
      try {
        const data = await telemetryApi.getZoneTelemetry(
          deviceHardwareId,
          zoneHardwareId,
          { from, limit: 200 },
        );
        if (!cancelled) {
          setHistory(data);
          setCutoffMs(nextCutoff);
          setError(null);
        }
      } catch (err) {
        console.error("Failed to load zone telemetry:", err);
        if (!cancelled) {
          setError("Unable to load telemetry history.");
        }
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    };

    void fetchTelemetry();

    return () => {
      cancelled = true;
    };
  }, [deviceHardwareId, zoneHardwareId, range, refreshTick]);

  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        onClose();
      }
    };

    window.addEventListener("keydown", handleKeyDown);
    return () => {
      window.removeEventListener("keydown", handleKeyDown);
    };
  }, [onClose]);

  const points = useMemo(() => {
    const merged = new Map<string, TelemetryDto>();

    for (const item of history) {
      merged.set(getMeasurementKey(item), item);
    }

    for (const item of liveMeasurements) {
      const ts = new Date(item.measuredAt).getTime();
      if (cutoffMs !== null && !Number.isNaN(ts) && ts < cutoffMs) {
        continue;
      }
      merged.set(getMeasurementKey(item), item);
    }

    return Array.from(merged.values()).sort(
      (a, b) =>
        new Date(a.measuredAt).getTime() - new Date(b.measuredAt).getTime(),
    );
  }, [history, liveMeasurements, cutoffMs]);

  const stats = useMemo(() => {
    if (points.length === 0) {
      return null;
    }

    const flows = points.map((p) => p.flowRateLitersPerMinute);
    const latest = points[points.length - 1];
    const first = points[0];
    const avgFlow = flows.reduce((sum, val) => sum + val, 0) / flows.length;
    const peakFlow = Math.max(...flows);
    const volumeDelta = Math.max(
      0,
      latest.totalVolumeLiters - first.totalVolumeLiters,
    );

    return {
      latestFlow: latest.flowRateLitersPerMinute,
      avgFlow,
      peakFlow,
      volumeDelta,
      latestVolume: latest.totalVolumeLiters,
      count: points.length,
    };
  }, [points]);

  const chartGeometry = useMemo(() => {
    const width = 620;
    const height = 220;
    const padLeft = 48;
    const padRight = 14;
    const padTop = 16;
    const padBottom = 28;
    const innerWidth = width - padLeft - padRight;
    const innerHeight = height - padTop - padBottom;

    if (points.length === 0) {
      return null;
    }

    const values = points.map((p) =>
      metric === "flow" ? p.flowRateLitersPerMinute : p.totalVolumeLiters,
    );
    const rawMin = Math.min(...values);
    const rawMax = Math.max(...values);

    const minVal = metric === "flow" ? 0 : Math.floor(rawMin * 10) / 10;
    const maxVal =
      rawMax === minVal ? minVal + 1 : rawMax + (rawMax - minVal) * 0.1;
    const valRange = maxVal - minVal || 1;

    const coords = points.map((point, index) => {
      const value =
        metric === "flow"
          ? point.flowRateLitersPerMinute
          : point.totalVolumeLiters;
      const x =
        points.length === 1
          ? padLeft + innerWidth / 2
          : padLeft + (index / (points.length - 1)) * innerWidth;
      const y =
        padTop + innerHeight - ((value - minVal) / valRange) * innerHeight;
      return { x, y, value, point };
    });

    const linePath = coords
      .map((c, idx) => `${idx === 0 ? "M" : "L"} ${c.x.toFixed(1)} ${c.y.toFixed(1)}`)
      .join(" ");

    const areaPath =
      coords.length > 1
        ? `${linePath} L ${coords[coords.length - 1].x.toFixed(1)} ${(padTop + innerHeight).toFixed(1)} L ${coords[0].x.toFixed(1)} ${(padTop + innerHeight).toFixed(1)} Z`
        : "";

    const yTicks = [0, 0.5, 1].map((ratio) => {
      const value = minVal + valRange * ratio;
      const y = padTop + innerHeight - ratio * innerHeight;
      return { value, y };
    });

    return {
      width,
      height,
      padLeft,
      padRight,
      padTop,
      padBottom,
      innerWidth,
      innerHeight,
      coords,
      linePath,
      areaPath,
      yTicks,
    };
  }, [points, metric]);

  const activeIndex =
    hoveredIndex !== null && hoveredIndex < points.length
      ? hoveredIndex
      : points.length > 0
        ? points.length - 1
        : null;
  const activePoint = activeIndex !== null ? points[activeIndex] : null;
  const activeCoord =
    activeIndex !== null && chartGeometry
      ? chartGeometry.coords[activeIndex]
      : null;

  const includeDateOnAxis = range === "24h" || range === "all";

  function handleChartPointerMove(event: React.MouseEvent<SVGSVGElement>) {
    if (!chartGeometry || chartGeometry.coords.length === 0) return;

    const rect = event.currentTarget.getBoundingClientRect();
    if (rect.width <= 0) return;

    const svgX = ((event.clientX - rect.left) / rect.width) * chartGeometry.width;

    let closestIdx = 0;
    let closestDist = Infinity;
    for (let i = 0; i < chartGeometry.coords.length; i++) {
      const dist = Math.abs(chartGeometry.coords[i].x - svgX);
      if (dist < closestDist) {
        closestDist = dist;
        closestIdx = i;
      }
    }
    setHoveredIndex(closestIdx);
  }

  return (
    <div className="modal-overlay" onClick={onClose}>
      <section
        className="valve-details-modal telemetry-modal"
        role="dialog"
        aria-modal="true"
        aria-labelledby="telemetry-modal-title"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="modal-header">
          <div>
            <h2 id="telemetry-modal-title">Telemetry chart</h2>
            <p>
              {zoneName} ({zoneHardwareId}) · {deviceHardwareId}
            </p>
          </div>

          <div className="modal-header-actions">
            <button
              type="button"
              className="ghost-link-button"
              disabled={loading}
              onClick={handleManualRefresh}
            >
              <RefreshCw size={14} className={loading ? "icon-spin" : ""} />
              <span>{loading ? "Loading" : "Refresh"}</span>
            </button>
            <button
              type="button"
              className="modal-close-button"
              onClick={onClose}
              aria-label="Close telemetry chart"
            >
              <X size={18} />
            </button>
          </div>
        </div>

        <div className="chart-toolbar">
          <div className="segmented-control" role="group" aria-label="Metric">
            <button
              type="button"
              className={metric === "flow" ? "is-active" : ""}
              onClick={() => setMetric("flow")}
            >
              Flow rate (L/min)
            </button>
            <button
              type="button"
              className={metric === "volume" ? "is-active" : ""}
              onClick={() => setMetric("volume")}
            >
              Total volume (L)
            </button>
          </div>

          <div className="segmented-control" role="group" aria-label="Time range">
            {TIME_RANGES.map((item) => (
              <button
                key={item.key}
                type="button"
                className={range === item.key ? "is-active" : ""}
                onClick={() => handleRangeChange(item.key)}
              >
                {item.label}
              </button>
            ))}
          </div>
        </div>

        {stats && (
          <div className="chart-kpi-grid">
            <div className="chart-kpi">
              <span>Latest flow</span>
              <strong>{stats.latestFlow.toFixed(2)} L/min</strong>
            </div>
            <div className="chart-kpi">
              <span>Average flow</span>
              <strong>{stats.avgFlow.toFixed(2)} L/min</strong>
            </div>
            <div className="chart-kpi">
              <span>Peak flow</span>
              <strong>{stats.peakFlow.toFixed(2)} L/min</strong>
            </div>
            <div className="chart-kpi">
              <span>Range volume</span>
              <strong>+{stats.volumeDelta.toFixed(2)} L</strong>
            </div>
          </div>
        )}

        {loading && points.length === 0 ? (
          <div className="chart-empty-state">
            <div className="loading-indicator" />
            <p className="details-message">Loading telemetry history...</p>
          </div>
        ) : error ? (
          <div className="chart-empty-state">
            <p className="details-message error">{error}</p>
            <button
              type="button"
              className="refresh-button"
              onClick={handleManualRefresh}
            >
              Try again
            </button>
          </div>
        ) : !chartGeometry || points.length === 0 ? (
          <div className="chart-empty-state">
            <p className="details-message">
              No telemetry measurements found for this time range.
            </p>
          </div>
        ) : (
          <div className="telemetry-chart-card">
            {activePoint && (
              <div className="chart-hover-bar">
                <span className="chart-hover-time">
                  {hoveredIndex !== null ? "Selected" : "Latest"}:{" "}
                  {formatFullDate(activePoint.measuredAt)}
                </span>
                <div className="chart-hover-values">
                  <span>
                    Flow:{" "}
                    <strong>
                      {activePoint.flowRateLitersPerMinute.toFixed(2)} L/min
                    </strong>
                  </span>
                  <span>
                    Volume:{" "}
                    <strong>
                      {activePoint.totalVolumeLiters.toFixed(2)} L
                    </strong>
                  </span>
                </div>
              </div>
            )}

            <svg
              viewBox={`0 0 ${chartGeometry.width} ${chartGeometry.height}`}
              className="telemetry-chart-svg"
              role="img"
              aria-label={`${zoneName} ${metric === "flow" ? "flow rate" : "total volume"} chart`}
              onMouseMove={handleChartPointerMove}
              onMouseLeave={() => setHoveredIndex(null)}
            >
              <defs>
                <linearGradient id={gradientId} x1="0" y1="0" x2="0" y2="1">
                  <stop
                    offset="0%"
                    stopColor="currentColor"
                    stopOpacity="0.26"
                  />
                  <stop
                    offset="100%"
                    stopColor="currentColor"
                    stopOpacity="0.02"
                  />
                </linearGradient>
              </defs>

              {chartGeometry.yTicks.map((tick, idx) => (
                <g key={idx}>
                  <line
                    x1={chartGeometry.padLeft}
                    y1={tick.y}
                    x2={chartGeometry.width - chartGeometry.padRight}
                    y2={tick.y}
                    className="chart-gridline"
                  />
                  <text
                    x={chartGeometry.padLeft - 8}
                    y={tick.y + 4}
                    textAnchor="end"
                    className="chart-axis-label"
                  >
                    {tick.value.toFixed(1)}
                  </text>
                </g>
              ))}

              {chartGeometry.areaPath && (
                <path
                  d={chartGeometry.areaPath}
                  fill={`url(#${gradientId})`}
                />
              )}

              {chartGeometry.coords.length > 1 && (
                <path
                  d={chartGeometry.linePath}
                  fill="none"
                  stroke="currentColor"
                  strokeWidth="2.25"
                  strokeLinecap="round"
                  strokeLinejoin="round"
                />
              )}

              {activeCoord && (
                <>
                  <line
                    x1={activeCoord.x}
                    y1={chartGeometry.padTop}
                    x2={activeCoord.x}
                    y2={chartGeometry.padTop + chartGeometry.innerHeight}
                    className="chart-crosshair"
                  />
                  <circle
                    cx={activeCoord.x}
                    cy={activeCoord.y}
                    r="4.5"
                    className="chart-active-dot"
                  />
                </>
              )}

              <text
                x={chartGeometry.padLeft}
                y={chartGeometry.height - 6}
                textAnchor="start"
                className="chart-axis-label"
              >
                {formatAxisTime(points[0].measuredAt, includeDateOnAxis)}
              </text>
              {points.length > 2 && (
                <text
                  x={chartGeometry.padLeft + chartGeometry.innerWidth / 2}
                  y={chartGeometry.height - 6}
                  textAnchor="middle"
                  className="chart-axis-label"
                >
                  {formatAxisTime(
                    points[Math.floor(points.length / 2)].measuredAt,
                    includeDateOnAxis,
                  )}
                </text>
              )}
              {points.length > 1 && (
                <text
                  x={chartGeometry.width - chartGeometry.padRight}
                  y={chartGeometry.height - 6}
                  textAnchor="end"
                  className="chart-axis-label"
                >
                  {formatAxisTime(
                    points[points.length - 1].measuredAt,
                    includeDateOnAxis,
                  )}
                </text>
              )}
            </svg>

            <div className="chart-footnote">
              <span>{points.length} samples shown</span>
              <span>Hover over the chart to inspect individual readings</span>
            </div>
          </div>
        )}
      </section>
    </div>
  );
}
