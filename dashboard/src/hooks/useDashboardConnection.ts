
import { useEffect, useRef, useState } from "react";
import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@microsoft/signalr";
import type { ConnectionStatus } from "../types/dashboard";
import type { TelemetryRecordedEvent } from "../types/telemetry";
import type { LeakEventDto } from "../types/dashboard";
import type {
  DeviceStatusRecordedEvent,
  ValveStateRecordedEvent,
} from "../types/dashboard";

interface UseDashboardConnectionResult {
  connectionStatus: ConnectionStatus;
}

export function useDashboardConnection(
  onTelemetryRecorded: (event: TelemetryRecordedEvent) => void,
  onLeakEventRecorded: (event: LeakEventDto) => void,
  onValveStateRecorded: (event: ValveStateRecordedEvent) => void,
  onDeviceStatusRecorded: (event: DeviceStatusRecordedEvent) => void,
  onReconnected?: () => void,
): UseDashboardConnectionResult {
  const [connectionStatus, setConnectionStatus] =
    useState<ConnectionStatus>("Connecting");
  const onReconnectedRef = useRef(onReconnected);

  useEffect(() => {
    onReconnectedRef.current = onReconnected;
  }, [onReconnected]);

  useEffect(() => {
    const baseUrl = import.meta.env.VITE_API_BASE_URL;
    const connection: HubConnection = new HubConnectionBuilder()
      .withUrl(`${baseUrl}/hubs/dashboard`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Information)
      .build();

    connection.on("TelemetryRecorded", onTelemetryRecorded);
    connection.on("LeakEventRecorded", onLeakEventRecorded);
    connection.on("ValveStateRecorded", onValveStateRecorded);
    connection.on("DeviceStatusRecorded", onDeviceStatusRecorded);

    connection.onreconnecting(() => {
      setConnectionStatus("Reconnecting");
    });

    connection.onreconnected(() => {
      setConnectionStatus("Connected");
      onReconnectedRef.current?.();
    });

    connection.onclose(() => {
      setConnectionStatus("Disconnected");
    });

    let isMounted = true;
    let retryTimerId: number | undefined;

    const scheduleStartRetry = () => {
      if (!isMounted || retryTimerId !== undefined) return;

      retryTimerId = window.setTimeout(() => {
        retryTimerId = undefined;
        void startConnection();
      }, 5000);
    };

    const startConnection = async () => {
      if (
        !isMounted ||
        connection.state !== HubConnectionState.Disconnected
      ) {
        return;
      }

      setConnectionStatus("Connecting");
      try {
        await connection.start();
        if (isMounted) {
          setConnectionStatus("Connected");
        }
      } catch (error) {
        console.error("SignalR connection failed:", error);
        if (isMounted) {
          setConnectionStatus("Disconnected");
        }
        scheduleStartRetry();
      }
    };

    connection.onclose(() => {
      if (isMounted) {
        setConnectionStatus("Disconnected");
      }
      scheduleStartRetry();
    });

    void startConnection();

    return () => {
      isMounted = false;
      if (retryTimerId !== undefined) {
        window.clearTimeout(retryTimerId);
      }
      connection.off("TelemetryRecorded", onTelemetryRecorded);
      connection.off("LeakEventRecorded", onLeakEventRecorded);
      connection.off("ValveStateRecorded", onValveStateRecorded);
      connection.off("DeviceStatusRecorded", onDeviceStatusRecorded);
      void connection.stop();
    };
  }, [
    onTelemetryRecorded,
    onLeakEventRecorded,
    onValveStateRecorded,
    onDeviceStatusRecorded,
  ]);

  return { connectionStatus };
}
