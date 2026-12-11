
import ConnectionIndicator from "./ConnectionIndicator";
import type { ConnectionStatus } from "../types/dashboard";

interface Props {
  connectionStatus: ConnectionStatus;
  onRefresh: () => void;
  refreshing: boolean;
}

export default function DashboardHeader({
  connectionStatus,
  onRefresh,
  refreshing,
}: Props) {
  return (
    <header className="dashboard-header">
      <div className="brand">
        <div className="brand-icon">SW</div>
        <div>
          <h1>Smart Water</h1>
          <p>Water monitoring system</p>
        </div>
      </div>

      <div className="header-actions">
        <ConnectionIndicator status={connectionStatus} />

        <button
          className="refresh-button"
          onClick={onRefresh}
          disabled={refreshing}
          type="button"
        >
          {refreshing ? "Refreshing..." : "Refresh"}
        </button>
      </div>
    </header>
  );
}
