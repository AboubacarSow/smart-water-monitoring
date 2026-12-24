import { apiClient } from "./client";

import type { ValveCommandRequest, RegisterValveCommandResult, ValveCommandDto } from "../types/valveCommand";

    const REGISTER_URL  = (
        deviceHardwareId : string,
        zoneHardwareId : string
    ): string => `/api/devices/${encodeURIComponent(deviceHardwareId)}/zones/${encodeURIComponent(zoneHardwareId)}/valve-commands`;


    const GET_ALL_BY_DEVICE =(
        deviceHardwareId : string,
        limit : number
    ) : string =>`/api/devices/${encodeURIComponent(deviceHardwareId)}/valve-commands?limit=${limit}`

    const GET_ALL_BY_DEVICE_ZONE = (
        deviceHardwareId : string,
        zoneHardwareId : string,
        limit : number
    ) : string =>`/api/devices/${encodeURIComponent(deviceHardwareId)}/zones/${encodeURIComponent(zoneHardwareId)}/valve-commands?limit=${limit}`;

    export const valveCommandApi = {

    async registerValveCommand(deviceHardwareId: string, zoneHardwareId: string ,request : ValveCommandRequest) 
    : Promise<RegisterValveCommandResult>
    {
        const response = await apiClient.post<RegisterValveCommandResult>
        (REGISTER_URL(deviceHardwareId,zoneHardwareId),
        request);
        return response.data;
    },

    async registerSafetyCommand(
        deviceHardwareId: string,
        zoneHardwareId: string,
        type: "ResetLockout" | "RecoverActuator",
    ): Promise<RegisterValveCommandResult> {
        const path = type === "ResetLockout" ? "lockout-reset" : "actuator-recovery";
        const response = await apiClient.post<RegisterValveCommandResult>(
            `/api/devices/${encodeURIComponent(deviceHardwareId)}/zones/${encodeURIComponent(zoneHardwareId)}/${path}`,
        );
        return response.data;
    },

    async getAllByDeviceZone(deviceHardwareId: string , 
        zoneHardwaredId: string,
        limit : number)
    : Promise<ValveCommandDto[]>{
        const response = await apiClient.get<ValveCommandDto[]>(
            GET_ALL_BY_DEVICE_ZONE(deviceHardwareId,zoneHardwaredId,limit)
        );

        return response.data;
    },

    async getAllByDevice(deviceHardwareId: string , 
        limit : number)
    : Promise<ValveCommandDto[]>{
        const response = await apiClient.get<ValveCommandDto[]>(
            GET_ALL_BY_DEVICE(deviceHardwareId,limit)
        );

        return response.data;
    }
} 