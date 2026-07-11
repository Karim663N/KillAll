using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.IO;
using System.Windows.Forms;

namespace Close_all
{
    public partial class Form1 : Form
    {
        private Button btnCloseAll;

        public Form1()
        {
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            // Create and assign a high-contrast pause icon (dark background + shadow) so it remains visible on a white taskbar
            try
            {
                var ic = CreatePauseIcon(256);
                if (ic != null)
                {
                    this.Icon = ic;
                    // save the generated icon to disk so the .ico can be reused or embedded later
                    try
                    {
                        var path = Path.Combine(Application.StartupPath, "closeall.ico");
                        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
                        ic.Save(fs);
                    }
                    catch
                    {
                        // ignore save failures
                    }
                }
            }
            catch
            {
                // ignore icon creation failures
            }

            // Hide the form immediately and act without confirmation:
            // - If no window is under the cursor, exit immediately (do nothing).
            // - If a window is pointed, post WM_CLOSE to it immediately and exit.
            this.Hide();

            // brief pause to ensure the form is hidden and the cursor has stabilized
            try { System.Threading.Thread.Sleep(100); } catch { }

            var target = GetWindowUnderCursor();
            if (target == IntPtr.Zero)
            {
                Environment.Exit(0);
                return;
            }

            // Close the target and exit immediately
            CloseAllForegroundWindowProcesses(target);
            Environment.Exit(0);
        }

        private void btnCloseAll_Click(object sender, EventArgs e)
        {
            var res = MessageBox.Show("are you sure you want to close all apps", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;

            // Give the user a short moment to move the mouse to the target window
            WaitForCursorMove(2000);
            var target = GetWindowUnderCursor();
            CloseAllForegroundWindowProcesses(target);
        }

        private void WaitForCursorMove(int milliseconds)
        {
            try
            {
                System.Threading.Thread.Sleep(milliseconds);
            }
            catch
            {
                // ignore
            }
        }

        private IntPtr GetWindowUnderCursor()
        {
            try
            {
                if (!GetCursorPos(out POINT pt)) return IntPtr.Zero;
                var h = WindowFromPoint(pt);
                if (h != IntPtr.Zero)
                {
                    h = GetAncestor(h, GA_ROOTOWNER);
                    if (h != IntPtr.Zero && h != GetShellWindow() && IsWindowVisible(h)) return h;
                }

                // Fallback: enumerate top-level windows and pick the first visible window whose rect contains the point.
                IntPtr found = IntPtr.Zero;
                EnumWindows((wnd, lparam) =>
                {
                    try
                    {
                        if (wnd == IntPtr.Zero) return true;
                        if (wnd == GetShellWindow()) return true;
                        if (!IsWindowVisible(wnd)) return true;

                        if (GetWindowRect(wnd, out var rc))
                        {
                            if (pt.X >= rc.Left && pt.X <= rc.Right && pt.Y >= rc.Top && pt.Y <= rc.Bottom)
                            {
                                found = wnd;
                                return false; // stop enumeration
                            }
                        }
                    }
                    catch { }
                    return true;
                }, IntPtr.Zero);

                if (found != IntPtr.Zero)
                {
                    // prefer the top-level owner
                    found = GetAncestor(found, GA_ROOTOWNER);
                }
                return found;
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        private string GetWindowTitle(IntPtr h)
        {
            try
            {
                if (h == IntPtr.Zero) return string.Empty;
                int len = GetWindowTextLength(h);
                if (len <= 0) return string.Empty;
                var sb = new System.Text.StringBuilder(len + 1);
                GetWindowText(h, sb, sb.Capacity);
                return sb.ToString();
            }
            catch
            {
                return string.Empty;
            }
        }

        private void CloseAllForegroundWindowProcesses(IntPtr targetWindow)
        {
            // Close only the provided target window; if none provided, try to determine it now.
            try
            {
                var currentPid = System.Diagnostics.Process.GetCurrentProcess().Id;
                var shellWindow = GetShellWindow();

                var h = targetWindow;
                if (h == IntPtr.Zero)
                {
                    // fallback to window under cursor now
                    h = GetWindowUnderCursor();
                }

                if (h == IntPtr.Zero)
                {
                    // fallback to foreground window
                    h = GetForegroundWindow();
                }

                if (h == IntPtr.Zero) return;
                if (h == shellWindow) return; // don't close shell
                if (!IsWindowVisible(h)) return; // skip invisible

                int length = GetWindowTextLength(h);
                if (length == 0) return; // skip windows without title

                GetWindowThreadProcessId(h, out var pid);
                if (pid == currentPid) return; // don't close this tool

                try
                {
                    var proc = System.Diagnostics.Process.GetProcessById((int)pid);
                    if (string.Equals(proc.ProcessName, "explorer", StringComparison.OrdinalIgnoreCase)) return; // avoid explorer
                }
                catch
                {
                    // ignore
                }

                // Post WM_CLOSE to request a graceful close without blocking the caller.
                try
                {
                    PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
                catch
                {
                    // ignore
                }
            }
            catch
            {
                // ignore any failures
            }
        }

        private const int WM_CLOSE = 0x0010;

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        // SendMessage removed to avoid potential blocking; we use PostMessage instead.

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT Point);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder lpString, int nMaxCount);

        // Use GA_ROOTOWNER to get the top-level owner window (works better for owned dialogs)
        private const uint GA_ROOTOWNER = 3;

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll")] 
        private static extern IntPtr GetShellWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private Icon CreatePauseIcon(int size)
        {
            // Draw a rounded dark square with soft shadow and two white rounded bars (pause symbol)
            var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                float shadowOffset = size * 0.04f;
                float cornerRadius = size * 0.18f;
                var rect = new RectangleF(size * 0.08f, size * 0.08f, size * 0.84f - shadowOffset, size * 0.84f - shadowOffset);

                // draw shadow (semi-transparent, slightly offset look)
                using (var shadowBrush = new SolidBrush(Color.FromArgb(140, 0, 0, 0)))
                {
                    var shadowRect = new RectangleF(rect.X + shadowOffset, rect.Y + shadowOffset, rect.Width, rect.Height);
                    using var path = RoundedRectPath(shadowRect, cornerRadius);
                    g.FillPath(shadowBrush, path);
                }

                // draw dark background
                using (var bgBrush = new SolidBrush(Color.FromArgb(230, 30, 30, 30)))
                {
                    using var path = RoundedRectPath(rect, cornerRadius);
                    g.FillPath(bgBrush, path);
                }

                // draw pause bars
                float barWidth = rect.Width * 0.22f;
                float gap = rect.Width * 0.12f;
                float barHeight = rect.Height * 0.78f;
                float barX = rect.X + (rect.Width - (barWidth * 2 + gap)) / 2f;
                float barY = rect.Y + (rect.Height - barHeight) / 2f;

                var barRect1 = new RectangleF(barX, barY, barWidth, barHeight);
                var barRect2 = new RectangleF(barX + barWidth + gap, barY, barWidth, barHeight);

                using (var barBrush = new SolidBrush(Color.White))
                {
                    using var path1 = RoundedRectPath(barRect1, barWidth / 2f);
                    using var path2 = RoundedRectPath(barRect2, barWidth / 2f);
                    g.FillPath(barBrush, path1);
                    g.FillPath(barBrush, path2);
                }
            }

            // convert to Icon
            IntPtr hIcon = bmp.GetHicon();
            try
            {
                var icon = Icon.FromHandle(hIcon);
                var clone = (Icon)icon.Clone();
                return clone;
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }

        private GraphicsPath RoundedRectPath(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.X + rect.Width - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.X + rect.Width - d, rect.Y + rect.Height - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Y + rect.Height - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);
    }
}
