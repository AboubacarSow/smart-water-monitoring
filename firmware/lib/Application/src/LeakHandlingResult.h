#pragma once

enum class LeakHandlingResult {
    NoClosureRequired,
    ClosureApplied,
    ClosureFailed
};