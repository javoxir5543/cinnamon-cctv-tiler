#!/usr/bin/env python3
"""Input bridge for cctv-fit@local.

Compositor-scaling a window makes X deliver pointer coordinates unscaled.
This helper shapes each scaled window's input region to its visible tile,
grabs pointer buttons on that window, and replays the click, drag or wheel
event at the logical coordinates inside the real (unscaled) window.
"""

import json
import os
import select
import signal
import sys
import time

from Xlib import X, display, protocol
from Xlib.ext import shape
from Xlib import error as xerror

BUTTONS = range(1, 10)
EVENT_MASK = (X.ButtonPressMask | X.ButtonReleaseMask
              | X.PointerMotionMask | X.EnterWindowMask)
POLL_MS = 0.05


class FitInput:
    def __init__(self, state_path):
        self.state_path = state_path
        self.display = display.Display()
        self.display.set_error_handler(lambda *_: None)
        self.root = self.display.screen().root
        self.tracked = {}      # xid -> state dict
        self.windows = {}      # xid -> X window resource
        self.last_raw = None
        self.active = None     # (xid, state snapshot)
        self.last_shape_check = 0.0
        self.last_state_load = 0.0
        self.grabbed = set()   # xids we currently hold a pointer grab on
        self._net_active = self.display.intern_atom("_NET_ACTIVE_WINDOW")

    def _safe_sync(self):
        try:
            self.display.sync()
        except xerror.XError:
            pass

    def _window(self, xid):
        win = self.windows.get(xid)
        if win is None:
            win = self.display.create_resource_object("window", xid)
            self.windows[xid] = win
        return win

    def _grab(self, xid):
        win = self._window(xid)
        for btn in BUTTONS:
            try:
                win.grab_button(
                    btn, X.AnyModifier, False, EVENT_MASK,
                    X.GrabModeAsync, X.GrabModeAsync, X.NONE, X.NONE)
                self.display.sync()
            except xerror.XError:
                # A grab may already belong to another client (e.g. the WM).
                pass

    def _ungrab(self, xid):
        win = self.windows.get(xid)
        if win is None:
            return
        for btn in BUTTONS:
            try:
                win.ungrab_button(btn, X.AnyModifier)
                self.display.sync()
            except xerror.XError:
                pass

    def _shape(self, xid, st):
        win = self.windows.get(xid)
        if win is None:
            return
        # Input shapes are in the window's untransformed X coordinates.
        rect = (
            int(round(st["vx"] - st["ax"])),
            int(round(st["vy"] - st["ay"])),
            max(1, int(round(st["vw"]))),
            max(1, int(round(st["vh"]))),
        )
        try:
            win.shape_rectangles(shape.SO.Set, shape.SK.Input, 0, 0, 0, [rect])
            self.display.sync()
        except (xerror.XError, Exception):
            pass
        self._safe_sync()

    def _reset_shape(self, xid):
        win = self.windows.get(xid)
        if win is None:
            return
        try:
            win.shape_mask(shape.SO.Set, shape.SK.Input, 0, 0, X.NONE)
            self.display.sync()
        except xerror.XError:
            pass

    def _drop(self, xid):
        if self.active and self.active[0] == xid:
            self.active = None
        self._ungrab(xid)
        self._reset_shape(xid)
        self.tracked.pop(xid, None)
        self.grabbed.discard(xid)
        self.windows.pop(xid, None)

    def _load_state(self):
        try:
            with open(self.state_path, encoding="utf-8") as fh:
                raw = fh.read()
        except OSError:
            return
        if raw == self.last_raw:
            return
        try:
            payload = json.loads(raw)
            entries = payload.get("windows", [])
            if not isinstance(entries, list):
                return
        except (ValueError, AttributeError):
            return
        self.last_raw = raw

        wanted = {}
        for entry in entries:
            try:
                xid = int(entry["xid"])
                st = {
                    "ax": float(entry["ax"]), "ay": float(entry["ay"]),
                    "sx": float(entry["sx"]), "sy": float(entry["sy"]),
                    "tx": float(entry["tx"]), "ty": float(entry["ty"]),
                    "vx": float(entry["vx"]), "vy": float(entry["vy"]),
                    "vw": float(entry["vw"]), "vh": float(entry["vh"]),
                }
            except (KeyError, TypeError, ValueError):
                continue
            if not st["sx"] or not st["sy"]:
                continue
            wanted[xid] = st

        for xid in list(self.tracked):
            if xid not in wanted:
                self._drop(xid)

        for xid, st in wanted.items():
            old = self.tracked.get(xid)
            self.tracked[xid] = st
            self._window(xid)
            if old is None:
                self._shape(xid, st)
                self._grab(xid)
                self.grabbed.add(xid)
            elif (old["vx"], old["vy"], old["vw"], old["vh"]) != (
                    st["vx"], st["vy"], st["vw"], st["vh"]):
                self._shape(xid, st)

    def _focus(self, xid):
        ev = protocol.event.ClientMessage(
            window=self.root, client_type=self._net_active, data=(32, [2, X.CurrentTime, 0, 0, 0]))
        try:
            self.root.send_event(
                ev, event_mask=X.SubstructureRedirectMask | X.SubstructureNotifyMask)
            self.display.sync()
        except xerror.XError:
            pass

    def _ensure_shapes(self, force=False):
        now = time.monotonic()
        if not force and now - self.last_shape_check < 0.25:
            return
        self.last_shape_check = now
        for xid in list(self.tracked):
            if xid not in self.grabbed:
                # A grab can be taken over by another client; reassert it.
                self._grab(xid)
                self.grabbed.add(xid)
        for xid, st in list(self.tracked.items()):
            win = self.windows.get(xid)
            if win is None:
                continue
            rect = (
                int(round(st["vx"] - st["ax"])),
                int(round(st["vy"] - st["ay"])),
                max(1, int(round(st["vw"]))),
                max(1, int(round(st["vh"]))),
            )
            try:
                cur = win.shape_get_rectangles(shape.SK.Input)
                rects = cur.rectangles
                if len(rects) == 1 and (
                        rects[0].x, rects[0].y, rects[0].width, rects[0].height) == rect:
                    continue
            except xerror.XError:
                continue
            try:
                win.shape_rectangles(shape.SO.Set, shape.SK.Input, 0, 0, 0, [rect])
                self.display.sync()
            except xerror.XError:
                pass

    def _local(self, st, rx, ry):
        lx = (rx - st["ax"] - st["tx"]) / st["sx"]
        ly = (ry - st["ay"] - st["ty"]) / st["sy"]
        return int(round(lx)), int(round(ly))

    @staticmethod
    def _mask(detail):
        """The state mask for a held button, 1 -> Button1Mask, ... 9 -> Button9Mask."""
        return (1 << (7 + detail)) if detail >= 1 else 0

    def _send_motion(self, win, ev, x, y, state):
        try:
            win.send_event(protocol.event.MotionNotify(
                time=ev.time, root=self.root, window=win, child=X.NONE,
                same_screen=1, root_x=ev.root_x, root_y=ev.root_y,
                event_x=x, event_y=y, state=state, detail=0,
            ), event_mask=0, propagate=False)
            self.display.sync()
        except xerror.XError:
            pass

    def _send_button(self, win, ev, x, y, press, state):
        cls = protocol.event.ButtonPress if press else protocol.event.ButtonRelease
        try:
            win.send_event(cls(
                time=ev.time, root=self.root, window=win, child=X.NONE,
                same_screen=1, root_x=ev.root_x, root_y=ev.root_y,
                event_x=x, event_y=y, state=state, detail=ev.detail,
            ), event_mask=0, propagate=False)
            self.display.sync()
        except xerror.XError:
            pass

    def _handle(self, ev):
        xid = getattr(ev, "window", None)
        if xid is not None:
            xid = xid.id
        if ev.type == X.ButtonPress:
            st = self.tracked.get(xid)
            if st is None:
                return
            self.active = (xid, st)
            win = self._window(xid)
            self._focus(xid)
            x, y = self._local(st, ev.root_x, ev.root_y)
            # Deliver a motion at the press point first, then the press, both
            # with clean states. Chrome needs the position settled by a motion
            # before it turns the press/release into a click.
            self._send_motion(win, ev, x, y, 0)
            self._send_button(win, ev, x, y, True, 0)
            if ev.detail in (4, 5):
                # Wheel buttons are a full click in X: deliver the release too,
                # Chrome only turns them into a wheel event when the click ends
                # on the same window.
                self._send_button(win, ev, x, y, False, self._mask(ev.detail))
                self.active = None
        elif ev.type == X.MotionNotify:
            if not self.active:
                return
            xid, st = self.active
            win = self.windows.get(xid)
            if win is None:
                return
            x, y = self._local(st, ev.root_x, ev.root_y)
            # A drag keeps Button1 held, so the motion carries that mask.
            self._send_motion(win, ev, x, y, self._mask(1))
        elif ev.type == X.ButtonRelease:
            if not self.active:
                return
            xid, st = self.active
            self.active = None
            # For a drag the release may land on another tile; forward it to the
            # window that actually received the press, or Chrome keeps grabbing.
            if ev.detail not in (4, 5):
                win = self.windows.get(xid)
                if win is not None:
                    x, y = self._local(st, ev.root_x, ev.root_y)
                    self._send_button(win, ev, x, y, False, self._mask(ev.detail))

    def cleanup(self, *_args):
        for xid in list(self.tracked):
            self._drop(xid)
        self._safe_sync()
        try:
            self.display.close()
        except Exception:
            pass
        os._exit(0)

    def run(self):
        signal.signal(signal.SIGTERM, self.cleanup)
        signal.signal(signal.SIGINT, self.cleanup)
        signal.signal(signal.SIGHUP, self.cleanup)
        fd = self.display.fileno()
        try:
            self.display.shape_query_version()
            self.display.sync()
        except xerror.XError:
            # No Shape extension: leave clicks alone rather than misroute them.
            return
        while True:
            now = time.monotonic()
            if now - self.last_state_load >= 0.15:
                self.last_state_load = now
                self._load_state()
            self._ensure_shapes()
            if self.display.pending_events():
                while self.display.pending_events():
                    self._handle(self.display.next_event())
                continue
            try:
                select.select([fd], [], [], POLL_MS)
            except (OSError, ValueError):
                time.sleep(POLL_MS)


def main():
    if len(sys.argv) < 2:
        return 2
    FitInput(sys.argv[1]).run()
    return 0


if __name__ == "__main__":
    sys.exit(main())
