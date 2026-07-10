// FinSight idle-timeout tracker.
// Resets a timer on user activity. Fires `OnWarn` `warningMs` before timeout,
// and `OnTimeout` when the idle period elapses.
let _timeoutMs = 0;
let _warningMs = 0;
let _dotnet = null;
let _warnTimer = null;
let _logoutTimer = null;
const _events = ['mousemove', 'mousedown', 'keydown', 'touchstart', 'scroll'];

function clearTimers() {
    if (_warnTimer) clearTimeout(_warnTimer);
    if (_logoutTimer) clearTimeout(_logoutTimer);
}

function schedule() {
    clearTimers();
    _warnTimer = setTimeout(() => {
        if (_dotnet) _dotnet.invokeMethodAsync('OnWarn');
    }, Math.max(0, _timeoutMs - _warningMs));
    _logoutTimer = setTimeout(() => {
        if (_dotnet) _dotnet.invokeMethodAsync('OnTimeout');
    }, _timeoutMs);
}

function onActivity() {
    schedule();
}

export function start(dotnet, timeoutMs, warningMs) {
    _dotnet = dotnet;
    _timeoutMs = timeoutMs;
    _warningMs = warningMs;
    _events.forEach(e => window.addEventListener(e, onActivity, { passive: true }));
    schedule();
}

// Called when the user dismisses the warning ("stay signed in").
export function reset() {
    schedule();
}

export function stop() {
    clearTimers();
    _events.forEach(e => window.removeEventListener(e, onActivity));
    _dotnet = null;
}
