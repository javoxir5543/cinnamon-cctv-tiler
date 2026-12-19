/*
 * Tiling loop for the Windows port. Every tick: list tileable windows, group
 * them per monitor, solve the active preset for each group, then place each
 * window in its slot. Stable insertion order keeps tiles from shuffling when
 * focus changes. Minimized, maximized and fullscreen windows are left out of
 * the layout; windows that become minimized, maximized or fullscreen between
 * enumeration and placement are skipped for that tick.
 *
 * Fit OFF fills each slot natively. Fit ON shows live DWM thumbnail previews
 * scaled into each tile: the source window sits at full work-area size behind
 * a per-monitor overlay, and clicking a preview brings that window forward in
 * its slot for normal interaction. When focus leaves it returns to preview.
 * Without DWM composition (Windows 7 Basic) Fit ON falls back to native
 * resizing.
 */
using System;
using System.Collections.Generic;
using System.Linq;

namespace CctvTiler
{
    internal enum PreviewState
    {
        None,
        Behind,
        Active
    }

    internal sealed class TilingEngine
    {
        public TilerSettings Settings;
        public long TickCount { get; private set; }
        public event Action TickRequested;

        private sealed class Track
        {
            public long Seq;
            public IntRect LastAttemptTarget;
            public IntRect LastAttemptBefore;
            public long LastAttemptTick;
            public bool HasAttempt;
            public IntRect LastPlaced;
            public bool HasPlaced;
            public PreviewState Preview;
            public bool PreviewFailed;
            public IntPtr PreviewOverlay;
            public IntRect PreviewArea;
            public IntRect PreviewSlot;
            public IntRect PreviewDest;
        }

        private sealed class GroupLayout
        {
            public IntPtr Monitor;
            public List<IntPtr> Hwnds = new List<IntPtr>();
            public List<IntRect> Slots = new List<IntRect>();
        }

        private sealed class GroupPlan
        {
            public List<WindowSnapshot> Group;
            public List<IntRect> Slots;
            public IntRect Area;
        }

        private readonly Dictionary<IntPtr, Track> _tracks = new Dictionary<IntPtr, Track>();
        private readonly List<GroupLayout> _layouts = new List<GroupLayout>();
        private readonly PreviewManager _preview;
        private long _nextSeq;

        public TilingEngine()
        {
            _preview = new PreviewManager(OnPreviewActivate, OnPreviewDrop);
        }

        public void ResetTracking()
        {
            ReleaseAllPreviewsToSlots();
            _preview.DisposeAll();
            _layouts.Clear();
            _tracks.Clear();
            _nextSeq = 0;
        }

        public void Shutdown()
        {
            ReleaseAllPreviewsToSlots();
            _preview.DisposeAll();
            _layouts.Clear();
            _tracks.Clear();
        }

        public void Tick()
        {
            TickCount++;
            TilerSettings s = Settings;
            if (s == null) return;
            if (!s.Enabled)
            {
                ReleaseAllPreviewsToSlots();
                _preview.DisposeAll();
                _layouts.Clear();
                _tracks.Clear();
                return;
            }
            // Never fight an active mouse drag/resize.
            if (Win32.LeftMouseButtonDown()) return;

            _layouts.Clear();
            List<WindowSnapshot> windows = Win32.EnumerateTileable(Win32.GetCurrentProcessId(), s.Exclusions);
            if (windows.Count == 0)
            {
                ReleaseAllPreviewsToSlots();
                _preview.DisposeAll();
                _layouts.Clear();
                _tracks.Clear();
                return;
            }

            HashSet<IntPtr> live = new HashSet<IntPtr>();
            for (int i = 0; i < windows.Count; i++) live.Add(windows[i].Hwnd);
            List<IntPtr> stale = new List<IntPtr>();
            foreach (KeyValuePair<IntPtr, Track> kv in _tracks)
            {
                if (!live.Contains(kv.Key)) stale.Add(kv.Key);
            }
            for (int i = 0; i < stale.Count; i++)
            {
                IntPtr h = stale[i];
                Track t = _tracks[h];
                ReleaseStale(h, t);
                _tracks.Remove(h);
            }

            // Assign a stable sequence the first time a window is seen.
            for (int i = 0; i < windows.Count; i++)
            {
                IntPtr h = windows[i].Hwnd;
                if (!_tracks.ContainsKey(h))
                {
                    Track t = new Track();
                    t.Seq = _nextSeq++;
                    _tracks[h] = t;
                }
            }
            windows = windows.OrderBy(w => _tracks[w.Hwnd].Seq).ToList();

            // Group per monitor.
            Dictionary<IntPtr, List<WindowSnapshot>> groups = new Dictionary<IntPtr, List<WindowSnapshot>>();
            foreach (WindowSnapshot w in windows)
            {
                List<WindowSnapshot> group;
                if (!groups.TryGetValue(w.Monitor, out group))
                {
                    group = new List<WindowSnapshot>();
                    groups[w.Monitor] = group;
                }
                group.Add(w);
            }

            bool previewAvailable = s.Fit && Win32.IsDwmCompositionEnabled();

            List<GroupPlan> plans = new List<GroupPlan>();
            foreach (KeyValuePair<IntPtr, List<WindowSnapshot>> kv in groups)
            {
                List<WindowSnapshot> group = kv.Value;
                IntRect area = group[0].WorkArea;
                List<IntRect> slots = TilerCore.Slots(s, area, group.Count);
                if (slots.Count < group.Count)
                {
                    // A lone window in leave mode (or no valid area): it must not
                    // stay hidden behind a preview overlay.
                    for (int i = 0; i < group.Count; i++) ReleasePreviewToVisible(group[i].Hwnd);
                    continue;
                }
                GroupLayout layout = new GroupLayout();
                layout.Monitor = kv.Key;
                for (int i = 0; i < group.Count; i++)
                {
                    layout.Hwnds.Add(group[i].Hwnd);
                    layout.Slots.Add(slots[i]);
                }
                _layouts.Add(layout);
                GroupPlan plan = new GroupPlan();
                plan.Group = group;
                plan.Slots = slots;
                plan.Area = area;
                plans.Add(plan);
            }

            for (int p = 0; p < plans.Count; p++)
            {
                GroupPlan plan = plans[p];
                // A window the user dropped on another tile swaps places with it.
                // Wait for the next tick so every window is placed in the new order.
                if (TrySwapDragged(plan.Group, plan.Slots)) return;
                for (int i = 0; i < plan.Group.Count; i++)
                {
                    WindowSnapshot w = plan.Group[i];
                    if (Win32.IsMinimized(w.Hwnd) || Win32.IsMaximized(w.Hwnd)) continue;
                    Track track = _tracks[w.Hwnd];
                    if (previewAvailable && !track.PreviewFailed)
                    {
                        PlacePreview(s, w, track, plan.Slots[i], plan.Area);
                    }
                    else
                    {
                        if (!s.Fit) track.PreviewFailed = false;
                        PlaceLegacy(s, w, track, plan.Slots[i], plan.Area);
                    }
                }
            }
        }

        private bool RetryBlockedNow(Track track, IntRect target, IntRect frame)
        {
            return track.HasAttempt
                && track.LastAttemptTarget.SameAs(target, 0)
                && frame.SameAs(track.LastAttemptBefore, 2)
                && TickCount - track.LastAttemptTick < 12;
        }

        private void PlacePreview(TilerSettings s, WindowSnapshot w, Track track, IntRect slot, IntRect area)
        {
            bool active = Win32.IsForegroundRelatedTo(w.Hwnd);
            track.PreviewArea = area;
            track.PreviewSlot = slot;
            IntRect fit = TilerCore.FitRect(slot, area, true);
            track.PreviewDest = fit;

            if (active)
            {
                // The focused window is shown natively at its fitted tile
                // rectangle so the user can interact with it; its preview
                // thumbnail stays hidden.
                IntRect target = fit;
                _preview.HidePreview(w.Hwnd);
                IntPtr overlay = track.PreviewOverlay;
                if (overlay == IntPtr.Zero) overlay = _preview.OverlayHandle(w.Monitor);
                bool transition = track.Preview != PreviewState.Active || track.PreviewOverlay != overlay;
                bool needsPlace = transition || !w.Frame.SameAs(target, 2);
                if (needsPlace && (transition || !RetryBlockedNow(track, target, w.Frame)))
                {
                    bool mismatch = !w.Frame.SameAs(target, 2);
                    track.LastAttemptTarget = target;
                    track.LastAttemptBefore = w.Frame;
                    track.LastAttemptTick = TickCount;
                    track.HasAttempt = mismatch;
                    if (Win32.IsWindowAlive(w.Hwnd))
                    {
                        if (overlay != IntPtr.Zero)
                            Win32.PlaceVisibleFrameAboveOverlay(w.Hwnd, target, overlay);
                        else
                            Win32.PlaceVisibleFrame(w.Hwnd, target);
                    }
                }
                track.Preview = PreviewState.Active;
                track.PreviewOverlay = overlay;
                track.LastPlaced = target;
                track.HasPlaced = true;
                return;
            }

            // Not in the foreground: park behind the overlay at full work-area
            // size (the logical size Fit scales down), and show its live preview.
            IntPtr oldOverlay = track.PreviewOverlay;
            IntPtr overlayHandle;
            if (!_preview.ShowPreview(w.Hwnd, w.Monitor, area, slot, fit, out overlayHandle))
            {
                // DWM thumbnails unavailable for this window: fall back to native
                // Fit resizing and keep the window visible above the overlay.
                track.PreviewFailed = true;
                if (oldOverlay != IntPtr.Zero) Win32.PromoteAboveOverlay(w.Hwnd, oldOverlay);
                _preview.RemoveSource(w.Hwnd);
                track.Preview = PreviewState.None;
                track.PreviewOverlay = IntPtr.Zero;
                track.HasAttempt = false;
                track.HasPlaced = false;
                PlaceLegacy(s, w, track, slot, area);
                return;
            }

            bool behind = track.Preview == PreviewState.Behind && track.PreviewOverlay == overlayHandle;
            bool needsPark = !behind || !w.Frame.SameAs(area, 2);
            if (needsPark && !(behind && RetryBlockedNow(track, area, w.Frame)))
            {
                track.LastAttemptTarget = area;
                track.LastAttemptBefore = w.Frame;
                track.LastAttemptTick = TickCount;
                track.HasAttempt = !w.Frame.SameAs(area, 2);
                if (Win32.IsWindowAlive(w.Hwnd))
                    Win32.PlaceVisibleFrameBehind(w.Hwnd, area, overlayHandle);
            }
            track.Preview = PreviewState.Behind;
            track.PreviewOverlay = overlayHandle;
        }

        private void PlaceLegacy(TilerSettings s, WindowSnapshot w, Track track, IntRect slot, IntRect area)
        {
            if (track.Preview != PreviewState.None)
            {
                bool wasBehind = track.Preview == PreviewState.Behind;
                IntPtr overlay = track.PreviewOverlay;
                _preview.RemoveSource(w.Hwnd);
                if (wasBehind && overlay != IntPtr.Zero) Win32.PromoteAboveOverlay(w.Hwnd, overlay);
                track.Preview = PreviewState.None;
                track.PreviewOverlay = IntPtr.Zero;
                track.HasAttempt = false;
                track.HasPlaced = false;
            }
            IntRect target = TilerCore.FitRect(slot, area, s.Fit);

            if (w.Frame.SameAs(target, 2))
            {
                track.LastAttemptTarget = target;
                track.LastAttemptBefore = w.Frame;
                track.LastPlaced = target;
                track.HasPlaced = true;
                track.HasAttempt = false;
                return;
            }

            // An app with a minimum size can refuse a too-small target.
            // Do not hammer it every tick: retry only when the target or
            // the window's own frame changes, or after a short pause.
            if (RetryBlockedNow(track, target, w.Frame))
            {
                track.LastPlaced = target;
                track.HasPlaced = true;
                return;
            }

            track.LastAttemptTarget = target;
            track.LastAttemptBefore = w.Frame;
            track.LastAttemptTick = TickCount;
            track.HasAttempt = true;
            track.LastPlaced = target;
            track.HasPlaced = true;
            if (Win32.IsWindowAlive(w.Hwnd)) Win32.PlaceVisibleFrame(w.Hwnd, target);
        }

        private void ReleasePreviewToVisible(IntPtr hwnd)
        {
            Track track;
            if (!_tracks.TryGetValue(hwnd, out track) || track.Preview == PreviewState.None) return;
            bool wasBehind = track.Preview == PreviewState.Behind;
            IntPtr overlay = track.PreviewOverlay;
            IntRect restore = RestoreRect(track);
            _preview.RemoveSource(hwnd);
            if (wasBehind && Win32.IsWindowAlive(hwnd) && !Win32.IsMinimized(hwnd))
            {
                if (restore.W > 0 && restore.H > 0)
                    Win32.PlaceVisibleFrame(hwnd, restore);
                if (overlay != IntPtr.Zero) Win32.PromoteAboveOverlay(hwnd, overlay);
            }
            track.Preview = PreviewState.None;
            track.PreviewOverlay = IntPtr.Zero;
            track.HasAttempt = false;
            track.HasPlaced = false;
        }

        private static IntRect RestoreRect(Track track)
        {
            if (track.PreviewDest.W > 0 && track.PreviewDest.H > 0) return track.PreviewDest;
            if (track.PreviewSlot.W > 0 && track.PreviewSlot.H > 0) return track.PreviewSlot;
            return track.PreviewArea;
        }

        private void ReleaseStale(IntPtr hwnd, Track track)
        {
            if (track.Preview == PreviewState.None) return;
            bool wasBehind = track.Preview == PreviewState.Behind;
            IntPtr overlay = track.PreviewOverlay;
            _preview.RemoveSource(hwnd);
            if (wasBehind && Win32.IsWindowAlive(hwnd) && !Win32.IsMinimized(hwnd))
            {
                if (Win32.IsMaximized(hwnd))
                {
                    if (overlay != IntPtr.Zero) Win32.PromoteAboveOverlay(hwnd, overlay);
                }
                else
                {
                    IntRect restore = RestoreRect(track);
                    if (restore.W > 0 && restore.H > 0)
                        Win32.PlaceVisibleFrame(hwnd, restore);
                    if (overlay != IntPtr.Zero) Win32.PromoteAboveOverlay(hwnd, overlay);
                }
            }
            track.Preview = PreviewState.None;
            track.PreviewOverlay = IntPtr.Zero;
        }

        private void ReleaseAllPreviewsToSlots()
        {
            foreach (KeyValuePair<IntPtr, Track> kv in _tracks)
            {
                Track track = kv.Value;
                if (track.Preview == PreviewState.Behind
                    && Win32.IsWindowAlive(kv.Key) && !Win32.IsMinimized(kv.Key))
                {
                    IntRect r = RestoreRect(track);
                    if (r.W > 0 && r.H > 0) Win32.PlaceVisibleFrame(kv.Key, r);
                }
                track.Preview = PreviewState.None;
                track.PreviewOverlay = IntPtr.Zero;
            }
        }

        private void OnPreviewActivate(IntPtr source)
        {
            Track track;
            if (!_tracks.TryGetValue(source, out track)) return;
            if (track.Preview != PreviewState.Behind) return;
            if (track.PreviewSlot.W < 1 || track.PreviewSlot.H < 1) return;
            IntRect target = RestoreRect(track);
            IntPtr overlay = track.PreviewOverlay;
            _preview.HidePreview(source);
            if (Win32.IsWindowAlive(source))
            {
                if (overlay != IntPtr.Zero)
                    Win32.PlaceVisibleFrameAboveOverlay(source, target, overlay);
                else
                    Win32.PlaceVisibleFrame(source, target);
            }
            track.Preview = PreviewState.Active;
            track.PreviewOverlay = overlay;
            track.LastPlaced = target;
            track.HasPlaced = true;
            track.HasAttempt = false;
            track.LastAttemptTarget = target;
            track.LastAttemptBefore = target;
            track.LastAttemptTick = TickCount;
            Win32.ForceForeground(source);
            if (TickRequested != null) TickRequested();
        }

        private void OnPreviewDrop(IntPtr source, int screenX, int screenY)
        {
            Track track;
            if (!_tracks.TryGetValue(source, out track) || track.Preview != PreviewState.Behind) return;
            GroupLayout layout = null;
            for (int i = 0; i < _layouts.Count; i++)
            {
                GroupLayout g = _layouts[i];
                for (int j = 0; j < g.Hwnds.Count; j++)
                {
                    if (g.Hwnds[j] == source)
                    {
                        layout = g;
                        break;
                    }
                }
                if (layout != null) break;
            }
            if (layout == null) return;
            int targetIdx = TilerCore.SlotIndexAtPoint(layout.Slots, screenX, screenY);
            if (targetIdx < 0 || targetIdx >= layout.Hwnds.Count) return;
            IntPtr target = layout.Hwnds[targetIdx];
            if (target == source) return;
            Track other;
            if (!_tracks.TryGetValue(target, out other)) return;
            SwapSequences(track, other);
            if (TickRequested != null) TickRequested();
        }

        private static void SwapSequences(Track a, Track b)
        {
            long seq = a.Seq;
            a.Seq = b.Seq;
            b.Seq = seq;
            a.HasPlaced = false;
            b.HasPlaced = false;
            a.HasAttempt = false;
            b.HasAttempt = false;
        }

        /// <summary>
        /// After a mouse drag, swap the dragged window's sequence with the window
        /// whose slot now contains the dragged window's centre. Returns true when
        /// a swap happened; the next tick re-enumerates and places the new order.
        /// </summary>
        private bool TrySwapDragged(List<WindowSnapshot> group, List<IntRect> slots)
        {
            for (int i = 0; i < group.Count; i++)
            {
                WindowSnapshot w = group[i];
                Track track = _tracks[w.Hwnd];
                if (!track.HasPlaced) continue;
                if (track.Preview == PreviewState.Behind) continue;
                // Only a moved frame is a drag; a layout change leaves the frame
                // exactly where it was last placed.
                if (Math.Abs(w.Frame.X - track.LastPlaced.X) <= 24
                    && Math.Abs(w.Frame.Y - track.LastPlaced.Y) <= 24) continue;
                int target = TilerCore.SlotIndexAtCenter(slots, w.Frame);
                if (target < 0 || target >= group.Count || target == i) continue;

                IntPtr other = group[target].Hwnd;
                Track otherTrack = _tracks[other];
                SwapSequences(track, otherTrack);
                return true;
            }
            return false;
        }
    }
}
