
import type { ConnectionStatus } from "../types/dashboard";

interface Props {
  status: ConnectionStatus;
}

const statusLabels: Record<ConnectionStatus, string> = {
  Connecting: "Connecting",
  Connected: "Live connection",
  Reconnecting: "Reconnecting",
  Disconnected: "Disconnected",
};

export default function ConnectionIndicator({ status }: Props) {
  return (
    <div className={`connection-indicator ${status.toLowerCase()}`}>
      <span className="connection-dot" />
      <span>{statusLabels[status]}</span>
    </div>
  );
}
