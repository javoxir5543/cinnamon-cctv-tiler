/*
 * Tiling loop for the Windows port. Every tick: list tileable windows, group
 * them per monitor, solve the active preset for each group, then place each
 * window in its slot (Fit OFF = fill the slot, Fit ON = whole monitor aspect
 * contained and centred in the slot). Stable insertion order keeps tiles from
 * shuffling when focus changes. Minimized, maximized and fullscreen windows are
 * left out of the layout; windows that become minimized, maximized or
 * fullscreen between enumeration and placement are skipped for that tick.
 */
using System;
using System.Collections.Generic;
using System.Linq;

namespace CctvTiler
{
    internal sealed class TilingEngine
    {
        public TilerSettings Settings;
        public long TickCount { get; private set; }

        private sealed class Track
        {
            public long Seq;
            public IntRect LastAttemptTarget;
            public IntRect LastAttemptBefore;
            public long LastAttemptTick;
            public bool HasAttempt;
            public IntRect LastPlaced;
            public bool HasPlaced;
        }

        private readonly Dictionary<IntPtr, Track> _tracks = new Dictionary<IntPtr, Track>();
        private long _nextSeq;

        public void ResetTracking()
        {
            _tracks.Clear();
            _nextSeq = 0;
        }

        public void Tick()
        {
            TickCount++;
            TilerSettings s = Settings;
            if (s == null) return;
            if (!s.Enabled)
            {
                _tracks.Clear();
                return;
            }
            // Never fight an active mouse drag/resize.
            if (Win32.LeftMouseButtonDown()) return;

            List<WindowSnapshot> windows = Win32.EnumerateTileable(Win32.GetCurrentProcessId(), s.Exclusions);
            if (windows.Count == 0)
            {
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
            for (int i = 0; i < stale.Count; i++) _tracks.Remove(stale[i]);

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

            foreach (KeyValuePair<IntPtr, List<WindowSnapshot>> kv in groups)
            {
                List<WindowSnapshot> group = kv.Value;
                IntRect area = group[0].WorkArea;
                List<IntRect> slots = TilerCore.Slots(s, area, group.Count);
                if (slots.Count < group.Count) continue; // lone window left untouched
                // A window the user dropped on another tile swaps places with it.
                // Wait for the next tick so every window is placed in the new order.
                if (TrySwapDragged(group, slots)) return;
                for (int i = 0; i < group.Count; i++)
                {
                    WindowSnapshot w = group[i];
                    if (Win32.IsMinimized(w.Hwnd) || Win32.IsMaximized(w.Hwnd)) continue;
                    IntRect target = TilerCore.FitRect(slots[i], area, s.Fit);
                    Track track = _tracks[w.Hwnd];

                    if (w.Frame.SameAs(target, 2))
                    {
                        track.LastAttemptTarget = target;
                        track.LastAttemptBefore = w.Frame;
                        track.LastPlaced = target;
                        track.HasPlaced = true;
                        track.HasAttempt = false;
                        continue;
                    }

                    // An app with a minimum size can refuse a too-small target.
                    // Do not hammer it every tick: retry only when the target or
                    // the window's own frame changes, or after a short pause.
                    if (track.HasAttempt
                        && track.LastAttemptTarget.SameAs(target, 0)
                        && w.Frame.SameAs(track.LastAttemptBefore, 2)
                        && TickCount - track.LastAttemptTick < 12)
                    {
                        continue;
                    }

                    track.LastAttemptTarget = target;
                    track.LastAttemptBefore = w.Frame;
                    track.LastAttemptTick = TickCount;
                    track.HasAttempt = true;
                    track.LastPlaced = target;
                    track.HasPlaced = true;
                    if (Win32.IsWindowAlive(w.Hwnd)) Win32.PlaceVisibleFrame(w.Hwnd, target);
                }
            }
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
                // Only a moved frame is a drag; a layout change leaves the frame
                // exactly where it was last placed.
                if (Math.Abs(w.Frame.X - track.LastPlaced.X) <= 24
                    && Math.Abs(w.Frame.Y - track.LastPlaced.Y) <= 24) continue;
                int target = TilerCore.SlotIndexAtCenter(slots, w.Frame);
                if (target < 0 || target >= group.Count || target == i) continue;

                IntPtr other = group[target].Hwnd;
                Track otherTrack = _tracks[other];
                long seq = track.Seq;
                track.Seq = otherTrack.Seq;
                otherTrack.Seq = seq;
                track.HasPlaced = false;
                otherTrack.HasPlaced = false;
                track.HasAttempt = false;
                otherTrack.HasAttempt = false;
                return true;
            }
            return false;
        }
    }
}
