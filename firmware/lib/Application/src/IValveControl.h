#pragma once

class IValveControl {
public:
    virtual ~IValveControl() = default;

    virtual bool open() = 0;
    virtual bool close() = 0;
};