
import { useEffect, useState } from "react";
import ConnectionIndicator from "./ConnectionIndicator";
import type { ConnectionStatus } from "../types/dashboard";
import { Moon, RefreshCw, Sun } from "lucide-react";


interface Props {
  connectionStatus: ConnectionStatus;
  onRefresh: () => void;
  refreshing: boolean;
}

type Theme = "light" | "dark";

function getInitialTheme(): Theme {
  const savedTheme = localStorage.getItem("smart-water-theme");

  return savedTheme === "dark" ? "dark" : "light";
}

export default function DashboardHeader({
  connectionStatus,
  onRefresh,
  refreshing,
}: Props) {
  const [theme, setTheme] = useState<Theme>(getInitialTheme);

  useEffect(() => {
    document.documentElement.dataset.theme = theme;
    localStorage.setItem("smart-water-theme", theme);
  }, [theme]);

  function toggleTheme() {
    setTheme((current) => current === "light" ? "dark" : "light");
  }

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
          className="theme-toggle"
          type="button"
          onClick={toggleTheme}
          aria-label={`Switch to ${theme === "light" ? "dark" : "light"} mode`}
          title={`Switch to ${theme === "light" ? "dark" : "light"} mode`}
        >
            {theme === "light" ? (
            <Moon size={19} strokeWidth={2} />
          ) : (
            <Sun size={19} strokeWidth={2} />
          )}
        </button>

        <button
          className="refresh-button header-icon-button"
          onClick={onRefresh}
          disabled={refreshing}
          type="button"
          aria-label="Refresh dashboard"
          title="Refresh dashboard"
        >
          <RefreshCw
            size={18}
            strokeWidth={2}
            className={refreshing ? "icon-spin" : ""}
          />
        </button>
      </div>
    </header>
  );
}
