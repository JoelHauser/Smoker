"""Stall watchdog for the long authoring runs (author.py; Joel, 2026-11-27: an audit run sat silent for 35 minutes in
the classic-match light-up, an hour lost).

Every write to stdout/stderr counts as progress. If nothing is written for `minutes`, the watchdog prints every
thread's stack (so the log says WHERE it hung), marks the log with "STALLED", and exits the process with code 3: a
hang becomes a failed run with its cause, never a silent one.

    import stall; stall.arm(minutes)      # first thing in main(); minutes <= 0 disables it
"""
import faulthandler
import os
import sys
import threading
import time

_last = time.monotonic()
_lock = threading.Lock()


class _Tap:
    def __init__(self, stream):
        self._s = stream

    def write(self, text):
        global _last
        if text:
            with _lock:
                _last = time.monotonic()
        return self._s.write(text)

    def flush(self):
        return self._s.flush()

    def __getattr__(self, name):
        return getattr(self._s, name)


def touch():
    """Progress without printing (a long loop that is known to be fine can call this)."""
    global _last
    with _lock:
        _last = time.monotonic()


def arm(minutes):
    if minutes is None or minutes <= 0:
        return
    sys.stdout = _Tap(sys.stdout)
    sys.stderr = _Tap(sys.stderr)
    limit = minutes * 60.0

    def watch():
        while True:
            time.sleep(15)
            with _lock:
                idle = time.monotonic() - _last
            if idle > limit:
                err = sys.__stderr__
                err.write(f"\nSTALLED: no output for {idle / 60:.1f} min (limit {minutes} min); every thread's stack:\n")
                err.flush()
                faulthandler.dump_traceback(file=err, all_threads=True)
                err.flush()
                os._exit(3)

    threading.Thread(target=watch, name="stall-watchdog", daemon=True).start()
