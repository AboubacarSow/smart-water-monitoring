#include "Zone.h"

Zone::Zone(ZoneId id)
    : id(id),
      state(ZoneState::Normal),
      valveState(ValveState::Closed),
      leakStatus(LeakStatus::Unknown),
      actuatorStatus(ActuatorStatus::Unknown) {
}

ZoneId Zone::getId() const {
    return id;
}

ZoneState Zone::getState() const {
    return state;
}

ValveState Zone::getValveState() const {
    return valveState;
}

LeakStatus Zone::getLeakStatus() const {
    return leakStatus;
}

ActuatorStatus Zone::getActuatorStatus() const {
    return actuatorStatus;
}

void Zone::setState(ZoneState state) {
    this->state = state;
}

void Zone::setValveState(ValveState state) {
    this->valveState = state;
}

void Zone::setLeakStatus(LeakStatus status) {
    this->leakStatus = status;
}

void Zone::setActuatorStatus(ActuatorStatus status) {
    this->actuatorStatus = status;
}

