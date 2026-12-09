#pragma once

#include "ZoneId.h"
#include "ZoneState.h"
#include "ValveState.h"
#include "LeakStatus.h"
#include "ActuatorStatus.h"

class Zone {
public:
    explicit Zone(ZoneId id);

    ZoneId getId() const;

    ZoneState getState() const;
    ValveState getValveState() const;
    LeakStatus getLeakStatus() const;
    ActuatorStatus getActuatorStatus() const;

    void setState(ZoneState state);
    void setValveState(ValveState state);
    void setLeakStatus(LeakStatus status);
    void setActuatorStatus(ActuatorStatus status);


private:
    ZoneId id;

    ZoneState state;
    ValveState valveState;
    LeakStatus leakStatus;
    ActuatorStatus actuatorStatus;
};