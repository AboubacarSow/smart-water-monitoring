
import { useEffect, useState } from "react";
import {
  HubConnection,
  HubConnectionBuilder,
  LogLevel,
} from "@microsoft/signalr";
import type { ConnectionStatus } from "../types/dashboard";
import type { TelemetryRecordedEvent } from "../types/telemetry";

interface UseDashboardConnectionResult {
  connectionStatus: ConnectionStatus;
}

export function useDashboardConnection(
    onTelemetryRecorded: (event: TelemetryRecordedEvent) => void
): UseDashboardConnectionResult {
  const [connectionStatus, setConnectionStatus] =
    useState<ConnectionStatus>("Connecting");



  useEffect(() => {
    const baseUrl = import.meta.env.VITE_API_BASE_URL;
    const connection: HubConnection = new HubConnectionBuilder()
      .withUrl(`${baseUrl}/hubs/dashboard`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Information)
      .build();

    
    connection.on("TelemetryRecorded", onTelemetryRecorded);


    connection.onreconnecting(() => {
      setConnectionStatus("Reconnecting");
    });

    connection.onreconnected(() => {
      setConnectionStatus("Connected");
    });

    connection.onclose(() => {
      setConnectionStatus("Disconnected");
    });
    let isMounted = true;
    const startConnection = async () => {
      try {
        await connection.start().then(() => {
          if (isMounted) {
            setConnectionStatus("Connected");
          }
        });
      } catch (error) {
        console.error("SignalR connection failed:", error);
        setConnectionStatus("Disconnected");
      }
    };

    void startConnection();

    return () => {
      isMounted = false;
      connection.off("TelemetryRecorded", onTelemetryRecorded);
      void connection.stop();
    };
  }, [onTelemetryRecorded]);

  return { connectionStatus };
}
