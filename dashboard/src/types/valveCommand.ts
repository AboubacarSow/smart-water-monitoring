export interface ValveCommandRequest{
    targetState : ValveState,
    expiresAt : string,

}

export type ValveState = "Open" | "Closed";

export type ValveCommandType = "SetState" | "ResetLockout" | "RecoverActuator";

export type RegisterValveCommandStatus = 
    | "Registered"
    | "DeviceNotFound"
    | "ZoneNotFound"
    | "ValveNotFound"
    | "ZoneDisabled"
    | "InvalidExpiration";

export interface RegisterValveCommandResult {
    status : RegisterValveCommandStatus,
    commandId : string
}


export type ValveCommandStatus = "Pending" | "Acknowledged" | "Executed" | "Failed" | "Expired";


export interface ValveCommandDto {
    id : string,
    deviceHardwareId : string,
    zoneHardwareId : string ,
    targetState : ValveState,
    type : ValveCommandType,
    status : ValveCommandStatus,
    createdAt : string,
    expiresAt : string,
    acknowledgedAt : string | null,
    executedAt : string | null,
    failedAt : string | null,
    failureReason : string | null

}

