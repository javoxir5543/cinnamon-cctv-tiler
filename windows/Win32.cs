/*
 * Win32 interop for the Windows port: enumerate normal top-level windows,
 * read DWM visible frames (excluding invisible resize borders), place them
 * on exact pixel rectangles and query monitor work areas.
 * Works on Windows 7 (DWM optional) through Windows 11.
 */
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace CctvTiler
{
    internal sealed class WindowSnapshot
    {
        public IntPtr Hwnd;
        public IntPtr Monitor;
        public string Title;
        public string ClassName;
        public string ProcessName;
        public string AppId;
        public uint Pid;
        public int Style;
        public IntRect Frame;
        public IntRect WorkArea;
    }

    internal static class Win32
    {
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DWM_THUMBNAIL_PROPERTIES
        {
            public uint dwFlags;
            public RECT rcDestination;
            public RECT rcSource;
            public byte opacity;
            [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
            [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
        }

        private const int GWL_STYLE = -16;
        private const int GWL_EXSTYLE = -20;
        private const int WS_THICKFRAME = 0x00040000;
        private const int WS_CAPTION = 0x00C00000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_APPWINDOW = 0x00040000;
        private const uint GW_OWNER = 4;
        private const uint GW_HWNDPREV = 3;
        private const uint GA_ROOTOWNER = 3;
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const int DWMWA_CLOAKED = 14;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint SWP_NOOWNERZORDER = 0x0200;
        private const int HWND_BOTTOM_VALUE = 1;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const int VK_LBUTTON = 0x01;
        private const uint DWM_TNP_RECTDESTINATION = 0x0001;
        private const uint DWM_TNP_OPACITY = 0x0004;
        private const uint DWM_TNP_VISIBLE = 0x0008;
        private const uint DWM_TNP_SOURCECLIENTAREAONLY = 0x0010;

        private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
            "ApplicationManager_ImmersiveShellWindow", "Windows.UI.Core.CoreWindow",
            "MultitaskingViewFrame", "ForegroundStaging",
            "TaskListThumbnailWnd", "DV2ControlHost"
        };

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int index);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong32(IntPtr hWnd, int index);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
        private static extern int DwmGetRect(IntPtr hwnd, int attr, out RECT value, int size);

        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")]
        private static extern int DwmGetInt(IntPtr hwnd, int attr, out int value, int size);

        [DllImport("dwmapi.dll")]
        private static extern int DwmIsCompositionEnabled(out int enabled);

        [DllImport("dwmapi.dll")]
        private static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr source, out IntPtr thumb);

        [DllImport("dwmapi.dll")]
        private static extern int DwmUnregisterThumbnail(IntPtr thumb);

        [DllImport("dwmapi.dll")]
        private static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES props);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);


        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern int GetApplicationUserModelId(IntPtr process, ref uint length, StringBuilder appId);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentProcessId();

        public static void SetCueBanner(IntPtr handle, string text)
        {
            try { SendMessage(handle, 0x1501, new IntPtr(1), text); }
            catch { }
        }

        public static void EnableDpiAwareness()
        {
            try { SetProcessDPIAware(); }
            catch { }
        }

        public static bool IsWindowAlive(IntPtr hwnd)
        {
            return hwnd != IntPtr.Zero && IsWindow(hwnd);
        }

        public static bool IsMinimized(IntPtr hwnd)
        {
            return IsIconic(hwnd);
        }

        public static bool IsMaximized(IntPtr hwnd)
        {
            return IsZoomed(hwnd);
        }

        public static bool LeftMouseButtonDown()
        {
            return (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
        }

        public static bool IsDwmCompositionEnabled()
        {
            try
            {
                int enabled;
                return DwmIsCompositionEnabled(out enabled) == 0 && enabled != 0;
            }
            catch
            {
                return false;
            }
        }

        public static IntPtr RegisterThumbnail(IntPtr destination, IntPtr source)
        {
            try
            {
                IntPtr thumb;
                if (DwmRegisterThumbnail(destination, source, out thumb) == 0) return thumb;
            }
            catch
            {
                // composition unavailable (e.g. Windows 7 Basic theme)
            }
            return IntPtr.Zero;
        }

        public static void UnregisterThumbnail(IntPtr thumb)
        {
            if (thumb == IntPtr.Zero) return;
            try { DwmUnregisterThumbnail(thumb); }
            catch { }
        }

        public static void SetThumbnailRect(IntPtr thumb, int x, int y, int w, int h)
        {
            if (thumb == IntPtr.Zero) return;
            try
            {
                DWM_THUMBNAIL_PROPERTIES props = new DWM_THUMBNAIL_PROPERTIES();
                props.dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_OPACITY
                    | DWM_TNP_VISIBLE | DWM_TNP_SOURCECLIENTAREAONLY;
                props.rcDestination = new RECT();
                props.rcDestination.Left = x;
                props.rcDestination.Top = y;
                props.rcDestination.Right = x + Math.Max(1, w);
                props.rcDestination.Bottom = y + Math.Max(1, h);
                props.opacity = 255;
                props.fVisible = true;
                props.fSourceClientAreaOnly = false;
                DwmUpdateThumbnailProperties(thumb, ref props);
            }
            catch { }
        }

        public static void SetThumbnailVisible(IntPtr thumb, bool visible)
        {
            if (thumb == IntPtr.Zero) return;
            try
            {
                DWM_THUMBNAIL_PROPERTIES props = new DWM_THUMBNAIL_PROPERTIES();
                props.dwFlags = DWM_TNP_VISIBLE;
                props.fVisible = visible;
                DwmUpdateThumbnailProperties(thumb, ref props);
            }
            catch { }
        }

        public static bool IsForegroundRelatedTo(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            if (fg == hwnd) return true;
            IntPtr cur = fg;
            for (int i = 0; i < 8; i++)
            {
                cur = GetWindow(cur, GW_OWNER);
                if (cur == IntPtr.Zero) break;
                if (cur == hwnd) return true;
            }
            return GetAncestor(fg, GA_ROOTOWNER) == hwnd;
        }

        public static bool ForceForeground(IntPtr hwnd)
        {
            if (!IsWindowAlive(hwnd) || IsIconic(hwnd)) return false;
            if (SetForegroundWindow(hwnd)) return true;
            IntPtr fg = GetForegroundWindow();
            uint pid;
            uint currentThread = GetCurrentThreadId();
            uint fgThread = 0;
            if (fg != IntPtr.Zero) fgThread = GetWindowThreadProcessId(fg, out pid);
            uint targetThread = GetWindowThreadProcessId(hwnd, out pid);
            bool attachedFg = false;
            bool attachedTarget = false;
            try
            {
                if (fgThread != 0 && fgThread != currentThread)
                    attachedFg = AttachThreadInput(currentThread, fgThread, true);
                if (targetThread != 0 && targetThread != currentThread)
                    attachedTarget = AttachThreadInput(currentThread, targetThread, true);
                BringWindowToTop(hwnd);
                bool ok = SetForegroundWindow(hwnd);
                try { SetFocus(hwnd); }
                catch { }
                if (!ok) SwitchToThisWindow(hwnd, true);
                return IsForegroundRelatedTo(hwnd);
            }
            catch
            {
                return false;
            }
            finally
            {
                if (attachedTarget) AttachThreadInput(currentThread, targetThread, false);
                if (attachedFg) AttachThreadInput(currentThread, fgThread, false);
            }
        }

        private static IntPtr GetWindowLongPtr(IntPtr hwnd, int index)
        {
            if (IntPtr.Size == 8) return GetWindowLongPtr64(hwnd, index);
            return new IntPtr(GetWindowLong32(hwnd, index));
        }

        private static IntRect ToIntRect(RECT r)
        {
            return new IntRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        }

        private static bool TryGetFrames(IntPtr hwnd, out RECT windowRect, out RECT visibleRect)
        {
            visibleRect = new RECT();
            if (!GetWindowRect(hwnd, out windowRect)) return false;
            RECT ext;
            try
            {
                int hr = DwmGetRect(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out ext, Marshal.SizeOf(typeof(RECT)));
                if (hr == 0 && ext.Right > ext.Left && ext.Bottom > ext.Top)
                {
                    visibleRect = ext;
                    return true;
                }
            }
            catch
            {
                // dwmapi unavailable; fall back to the raw window rectangle
            }
            visibleRect = windowRect;
            return true;
        }

        public static bool TryGetVisibleFrame(IntPtr hwnd, out IntRect frame)
        {
            frame = new IntRect();
            RECT wr, vis;
            if (!TryGetFrames(hwnd, out wr, out vis)) return false;
            if (vis.Right <= vis.Left || vis.Bottom <= vis.Top) return false;
            frame = ToIntRect(vis);
            return true;
        }

        /// <summary>Places the visible frame (DWM extended bounds) on target.</summary>
        public static bool PlaceVisibleFrame(IntPtr hwnd, IntRect target)
        {
            int x, y, w, h;
            if (!VisibleFrameToWindow(hwnd, target, out x, out y, out w, out h)) return false;
            return SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h,
                SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        private static bool VisibleFrameToWindow(IntPtr hwnd, IntRect target, out int x, out int y, out int w, out int h)
        {
            x = y = w = h = 0;
            RECT wr, vis;
            if (!TryGetFrames(hwnd, out wr, out vis)) return false;
            int ml = vis.Left - wr.Left;
            int mt = vis.Top - wr.Top;
            int mr = wr.Right - vis.Right;
            int mb = wr.Bottom - vis.Bottom;
            x = target.X - ml;
            y = target.Y - mt;
            w = target.W + ml + mr;
            h = target.H + mt + mb;
            if (w < 1) w = 1;
            if (h < 1) h = 1;
            return true;
        }

        /// <summary>Places the visible frame on target directly below the preview overlay.</summary>
        public static bool PlaceVisibleFrameBehind(IntPtr hwnd, IntRect target, IntPtr overlay)
        {
            if (overlay == IntPtr.Zero) return PlaceVisibleFrame(hwnd, target);
            int x, y, w, h;
            if (!VisibleFrameToWindow(hwnd, target, out x, out y, out w, out h)) return false;
            return SetWindowPos(hwnd, overlay, x, y, w, h,
                SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        /// <summary>
        /// Places the visible frame on target at the top of the normal z-order, above
        /// the preview overlay, without activating the window.
        /// </summary>
        public static bool PlaceVisibleFrameAboveOverlay(IntPtr hwnd, IntRect target, IntPtr overlay)
        {
            int x, y, w, h;
            if (!VisibleFrameToWindow(hwnd, target, out x, out y, out w, out h)) return false;
            return SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h,
                SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        public static void PromoteAboveOverlay(IntPtr hwnd, IntPtr overlay)
        {
            if (hwnd == IntPtr.Zero) return;
            if (!IsWindowAlive(hwnd)) return;
            IntPtr after = IntPtr.Zero;
            if (IsWindowAlive(overlay) && IsWindowVisible(overlay))
            {
                after = GetWindow(overlay, GW_HWNDPREV);
                if (after == hwnd) return;
            }
            SetWindowPos(hwnd, after, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        /// <summary>Places the overlay at the bottom of the normal z-order, above the desktop.</summary>
        public static bool PlaceWindowAtBottom(IntPtr hwnd, IntRect rect)
        {
            return SetWindowPos(hwnd, new IntPtr(HWND_BOTTOM_VALUE),
                rect.X, rect.Y, Math.Max(1, rect.W), Math.Max(1, rect.H),
                SWP_SHOWWINDOW | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        public static bool MoveWindowNoZOrder(IntPtr hwnd, IntRect rect)
        {
            return SetWindowPos(hwnd, IntPtr.Zero,
                rect.X, rect.Y, Math.Max(1, rect.W), Math.Max(1, rect.H),
                SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        private static bool IsCloaked(IntPtr hwnd)
        {
            try
            {
                int cloaked;
                int hr = DwmGetInt(hwnd, DWMWA_CLOAKED, out cloaked, sizeof(int));
                return hr == 0 && cloaked != 0;
            }
            catch
            {
                return false; // Windows 7 without the cloaking attribute
            }
        }

        private static string ReadTitle(IntPtr hwnd)
        {
            int len = GetWindowTextLength(hwnd);
            if (len <= 0) return "";
            StringBuilder sb = new StringBuilder(len + 2);
            GetWindowText(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        private static string ReadClass(IntPtr hwnd)
        {
            StringBuilder sb = new StringBuilder(256);
            int n = GetClassName(hwnd, sb, sb.Capacity);
            return n > 0 ? sb.ToString(0, n) : "";
        }

        private static void ReadProcess(IntPtr hwnd, out uint pid, out string processName, out string appId)
        {
            pid = 0;
            processName = "";
            appId = "";
            GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0) return;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return;
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int size = sb.Capacity;
                if (QueryFullProcessImageName(h, 0, sb, ref size))
                    processName = Path.GetFileName(sb.ToString());
                try
                {
                    StringBuilder id = new StringBuilder(512);
                    uint len = (uint)id.Capacity;
                    if (GetApplicationUserModelId(h, ref len, id) == 0 && len > 0)
                        appId = id.ToString();
                }
                catch (EntryPointNotFoundException)
                {
                    // Windows 7 has no app user model id API
                }
            }
            finally
            {
                CloseHandle(h);
            }
        }

        private static bool TryGetMonitor(IntPtr monitor, out IntRect work, out IntRect bounds)
        {
            MONITORINFO mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (GetMonitorInfo(monitor, ref mi))
            {
                work = ToIntRect(mi.rcWork);
                bounds = ToIntRect(mi.rcMonitor);
                return work.W > 0 && work.H > 0;
            }
            work = new IntRect();
            bounds = new IntRect();
            return false;
        }

        private static bool IsFullscreen(IntRect frame, IntRect work, IntRect bounds, int style)
        {
            bool coversBounds = frame.X <= bounds.X + 2 && frame.Y <= bounds.Y + 2
                && frame.Right >= bounds.Right - 2 && frame.Bottom >= bounds.Bottom - 2;
            if (!coversBounds) return false;
            bool workSmaller = work.X != bounds.X || work.Y != bounds.Y
                || work.W != bounds.W || work.H != bounds.H;
            if (workSmaller) return true;
            return (style & WS_CAPTION) != WS_CAPTION;
        }

        /// <summary>All normal, visible, tileable top-level windows on this desktop.</summary>
        public static List<WindowSnapshot> EnumerateTileable(uint ownPid, List<Exclusion> exclusions)
        {
            List<WindowSnapshot> found = new List<WindowSnapshot>();
            EnumWindows(delegate(IntPtr hwnd, IntPtr lparam)
            {
                if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
                if (GetWindow(hwnd, GW_OWNER) != IntPtr.Zero) return true;
                string title = ReadTitle(hwnd);
                if (title.Length == 0) return true;
                string cls = ReadClass(hwnd);
                if (ShellClasses.Contains(cls)) return true;

                int style = (int)GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
                int exStyle = (int)GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                if ((exStyle & WS_EX_TOOLWINDOW) != 0 && (exStyle & WS_EX_APPWINDOW) == 0) return true;
                if (IsCloaked(hwnd)) return true;
                if (IsZoomed(hwnd)) return true;
                if ((style & WS_THICKFRAME) == 0) return true;

                uint pid;
                string processName, appId;
                ReadProcess(hwnd, out pid, out processName, out appId);
                if (pid == 0 || pid == ownPid) return true;

                IntRect frame;
                if (!TryGetVisibleFrame(hwnd, out frame)) return true;
                if (frame.W < 1 || frame.H < 1) return true;

                IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
                IntRect work, bounds;
                if (!TryGetMonitor(monitor, out work, out bounds)) return true;
                if (IsFullscreen(frame, work, bounds, style)) return true;

                WindowIdentity identity = new WindowIdentity();
                identity.ClassName = cls;
                identity.ProcessName = processName;
                identity.AppId = appId;
                identity.Title = title;
                if (TilerCore.IsExcluded(identity, exclusions)) return true;

                WindowSnapshot snap = new WindowSnapshot();
                snap.Hwnd = hwnd;
                snap.Monitor = monitor;
                snap.Title = title;
                snap.ClassName = cls;
                snap.ProcessName = processName;
                snap.AppId = appId;
                snap.Pid = pid;
                snap.Style = style;
                snap.Frame = frame;
                snap.WorkArea = work;
                found.Add(snap);
                return true;
            }, IntPtr.Zero);
            return found;
        }
    }
}
