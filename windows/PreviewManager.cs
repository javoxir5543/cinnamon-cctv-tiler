/*
 * Live Fit preview for the Windows port. One no-activate overlay per monitor
 * covers the work area with a dark background and DWM thumbnails of every
 * previewed window. The real source windows sit at their full work-area size
 * behind the overlay; clicking a preview brings that source window forward at
 * its fitted rectangle above the overlay so it can be used normally. When
 * focus leaves, it goes back behind the overlay. The overlay itself never
 * takes focus, so other apps and popup dialogs stay above it.
 */
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace CctvTiler
{
    internal sealed class PreviewEntry
    {
        public IntPtr Source;
        public IntPtr Thumb;
        public IntRect Slot;
        public IntRect Dest;
        public bool Visible;
    }

    internal sealed class PreviewOverlay : Form
    {
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_APPWINDOW = 0x00040000;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int DragThreshold = 6;

        public IntRect Area;
        public Action<IntPtr> ActivateRequested;
        public Action<IntPtr, int, int> DropRequested;

        private readonly Dictionary<IntPtr, PreviewEntry> _entries = new Dictionary<IntPtr, PreviewEntry>();
        private bool _shown;
        private PreviewEntry _pressed;
        private bool _pressInDest;
        private Point _pressScreen;
        private IntRect _pressDest;
        private bool _dragging;
        private IntRect _dragDest;
        private bool _tracking;

        public PreviewOverlay()
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            ControlBox = false;
            MinimizeBox = false;
            MaximizeBox = false;
            Text = "";
            BackColor = Color.FromArgb(20, 20, 20);
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Default;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                cp.ExStyle &= ~WS_EX_APPWINDOW;
                return cp;
            }
        }

        public void SetArea(IntRect area)
        {
            if (area.W < 1 || area.H < 1) return;
            if (area.SameAs(Area, 0)) return;
            Area = area;
            Rectangle bounds = new Rectangle(area.X, area.Y, area.W, area.H);
            if (IsHandleCreated)
            {
                if (_shown) Win32.MoveWindowNoZOrder(Handle, area);
                else Bounds = bounds;
            }
            else
            {
                Bounds = bounds;
            }
        }

        public bool ShowSource(IntPtr source, IntRect slot, IntRect dest)
        {
            if (source == IntPtr.Zero || Area.W < 1 || Area.H < 1) return false;
            if (!IsHandleCreated)
            {
                IntPtr ignored = Handle;
                if (ignored == IntPtr.Zero) return false;
            }
            PreviewEntry entry;
            if (!_entries.TryGetValue(source, out entry))
            {
                IntPtr thumb = Win32.RegisterThumbnail(Handle, source);
                if (thumb == IntPtr.Zero) return false;
                entry = new PreviewEntry();
                entry.Source = source;
                entry.Thumb = thumb;
                _entries[source] = entry;
            }
            entry.Slot = slot;
            entry.Dest = dest;
            entry.Visible = true;
            ApplyDest(entry, dest);
            if (AnyVisible()) EnsureShown();
            else HideOverlay();
            return true;
        }

        public void HideSource(IntPtr source)
        {
            PreviewEntry entry;
            if (!_entries.TryGetValue(source, out entry)) return;
            entry.Visible = false;
            Win32.SetThumbnailVisible(entry.Thumb, false);
            if (!AnyVisible()) HideOverlay();
        }

        public void RemoveSource(IntPtr source)
        {
            PreviewEntry entry;
            if (!_entries.TryGetValue(source, out entry)) return;
            if (_pressed == entry) CancelDrag();
            entry.Visible = false;
            Win32.UnregisterThumbnail(entry.Thumb);
            _entries.Remove(source);
            if (!AnyVisible()) HideOverlay();
            Invalidate();
        }

        public void CloseOverlay()
        {
            CancelDrag();
            foreach (KeyValuePair<IntPtr, PreviewEntry> kv in _entries)
                Win32.UnregisterThumbnail(kv.Value.Thumb);
            _entries.Clear();
            _shown = false;
            try
            {
                if (Visible) Hide();
                Dispose();
            }
            catch { }
        }

        private bool AnyVisible()
        {
            foreach (KeyValuePair<IntPtr, PreviewEntry> kv in _entries)
                if (kv.Value.Visible) return true;
            return false;
        }

        private void EnsureShown()
        {
            if (_shown) return;
            Rectangle bounds = new Rectangle(Area.X, Area.Y, Math.Max(1, Area.W), Math.Max(1, Area.H));
            Bounds = bounds;
            Show();
            // Bottom of the normal z-order: preview sources go behind the
            // overlay while unrelated normal windows stay above it.
            Win32.PlaceWindowAtBottom(Handle, Area);
            _shown = true;
        }

        private void HideOverlay()
        {
            if (!_shown) return;
            CancelDrag();
            _shown = false;
            try { Hide(); }
            catch { }
        }

        private void ApplyDest(PreviewEntry entry, IntRect screenDest)
        {
            int localX = screenDest.X - Area.X;
            int localY = screenDest.Y - Area.Y;
            Win32.SetThumbnailRect(entry.Thumb, localX, localY, screenDest.W, screenDest.H);
        }

        private static bool Contains(IntRect rect, Point p)
        {
            return p.X >= rect.X && p.X < rect.Right && p.Y >= rect.Y && p.Y < rect.Bottom;
        }

        private PreviewEntry FindEntry(Point screenPoint, bool byDest)
        {
            foreach (KeyValuePair<IntPtr, PreviewEntry> kv in _entries)
            {
                PreviewEntry e = kv.Value;
                if (!e.Visible) continue;
                if (Contains(byDest ? e.Dest : e.Slot, screenPoint)) return e;
            }
            return null;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            CancelDrag();
            Point screen = PointToScreen(e.Location);
            PreviewEntry hit = FindEntry(screen, true);
            if (hit == null) hit = FindEntry(screen, false);
            if (hit == null) return;
            _pressed = hit;
            _pressScreen = screen;
            _pressDest = hit.Dest;
            _dragDest = hit.Dest;
            _pressInDest = Contains(hit.Dest, screen);
            _tracking = true;
            _dragging = false;
            try { Capture = true; }
            catch { }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point screen = PointToScreen(e.Location);
            if (!_tracking || _pressed == null)
            {
                PreviewEntry hover = FindEntry(screen, false);
                Cursor = hover != null ? Cursors.Hand : Cursors.Default;
                return;
            }
            if ((e.Button & MouseButtons.Left) == 0)
            {
                CancelDrag();
                return;
            }
            if (!_dragging)
            {
                if (!_pressInDest) return;
                if (Math.Abs(screen.X - _pressScreen.X) <= DragThreshold
                    && Math.Abs(screen.Y - _pressScreen.Y) <= DragThreshold) return;
                _dragging = true;
                Cursor = Cursors.SizeAll;
            }
            _dragDest = new IntRect(
                _pressDest.X + (screen.X - _pressScreen.X),
                _pressDest.Y + (screen.Y - _pressScreen.Y),
                _pressDest.W, _pressDest.H);
            if (_pressed.Visible && _pressed.Thumb != IntPtr.Zero)
                ApplyDest(_pressed, _dragDest);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !_tracking || _pressed == null) return;
            PreviewEntry item = _pressed;
            bool wasDragging = _dragging;
            IntRect moved = _dragDest;
            _pressed = null;
            _tracking = false;
            _dragging = false;
            try { if (Capture) Capture = false; }
            catch { }
            Cursor = Cursors.Default;
            if (wasDragging)
            {
                if (item.Visible && _entries.ContainsKey(item.Source))
                {
                    ApplyDest(item, item.Dest);
                    Invalidate();
                }
                if (DropRequested != null)
                    DropRequested(item.Source, moved.X + moved.W / 2, moved.Y + moved.H / 2);
            }
            else
            {
                if (ActivateRequested != null) ActivateRequested(item.Source);
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (Capture || (!_tracking && _pressed == null)) return;
            CancelDrag();
        }

        private void CancelDrag()
        {
            PreviewEntry item = _pressed;
            bool wasDragging = _dragging;
            _pressed = null;
            _tracking = false;
            _dragging = false;
            try { if (Capture) Capture = false; }
            catch { }
            Cursor = Cursors.Default;
            if (wasDragging && item != null && item.Visible && _entries.ContainsKey(item.Source))
            {
                ApplyDest(item, item.Dest);
                Invalidate();
            }
        }
    }

    internal sealed class PreviewManager
    {
        private readonly Dictionary<IntPtr, PreviewOverlay> _overlays = new Dictionary<IntPtr, PreviewOverlay>();
        private readonly Dictionary<IntPtr, PreviewOverlay> _sourceOverlay = new Dictionary<IntPtr, PreviewOverlay>();
        private readonly Action<IntPtr> _activate;
        private readonly Action<IntPtr, int, int> _drop;

        public PreviewManager(Action<IntPtr> activate, Action<IntPtr, int, int> drop)
        {
            _activate = activate;
            _drop = drop;
        }

        private PreviewOverlay EnsureOverlay(IntPtr monitor, IntRect area)
        {
            PreviewOverlay overlay;
            if (!_overlays.TryGetValue(monitor, out overlay))
            {
                overlay = new PreviewOverlay();
                overlay.ActivateRequested = _activate;
                overlay.DropRequested = _drop;
                _overlays[monitor] = overlay;
            }
            overlay.SetArea(area);
            return overlay;
        }

        public bool ShowPreview(IntPtr source, IntPtr monitor, IntRect area, IntRect slot, IntRect dest, out IntPtr overlayHandle)
        {
            overlayHandle = IntPtr.Zero;
            PreviewOverlay target = EnsureOverlay(monitor, area);
            PreviewOverlay old;
            if (_sourceOverlay.TryGetValue(source, out old) && old != target)
            {
                old.RemoveSource(source);
                _sourceOverlay.Remove(source);
            }
            if (!target.ShowSource(source, slot, dest))
            {
                _sourceOverlay.Remove(source);
                return false;
            }
            _sourceOverlay[source] = target;
            overlayHandle = target.Handle;
            return true;
        }

        public void HidePreview(IntPtr source)
        {
            PreviewOverlay overlay;
            if (_sourceOverlay.TryGetValue(source, out overlay)) overlay.HideSource(source);
        }

        public void RemoveSource(IntPtr source)
        {
            PreviewOverlay overlay;
            if (!_sourceOverlay.TryGetValue(source, out overlay)) return;
            _sourceOverlay.Remove(source);
            overlay.RemoveSource(source);
        }

        public IntPtr OverlayHandle(IntPtr monitor)
        {
            PreviewOverlay overlay;
            if (_overlays.TryGetValue(monitor, out overlay) && overlay.IsHandleCreated)
                return overlay.Handle;
            return IntPtr.Zero;
        }

        public void DisposeAll()
        {
            foreach (KeyValuePair<IntPtr, PreviewOverlay> kv in _overlays)
            {
                try { kv.Value.CloseOverlay(); }
                catch { }
            }
            _overlays.Clear();
            _sourceOverlay.Clear();
        }
    }
}
