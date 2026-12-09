// Battery Check - shows the battery level of Logitech wireless mice (HID++ 2.0 over the USB receiver).
// Build it with BuildExe.bat (uses the C# compiler that ships with Windows - nothing to install).
//
// What it does: it talks to the Logitech USB receiver the same way Logitech's own software does and asks the
// mouse for its battery level. It never touches the internet and never writes anything except its own settings
// (HKEY_CURRENT_USER\Software\BatteryCheck) and, if you switch it on, the "Start with Windows" entry.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Battery Check")]
[assembly: AssemblyProduct("Battery Check")]
[assembly: AssemblyDescription("Shows the battery level of Logitech wireless mice")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace BatteryCheck
{
    // ================================================================== theme + log
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(15, 18, 24);
        public static readonly Color Card1 = Color.FromArgb(31, 36, 49);
        public static readonly Color Card2 = Color.FromArgb(22, 26, 36);
        public static readonly Color Border = Color.FromArgb(48, 56, 76);
        public static readonly Color Text = Color.FromArgb(232, 236, 244);
        public static readonly Color Muted = Color.FromArgb(138, 147, 168);
        public static readonly Color Accent = Color.FromArgb(24, 168, 200);
        public static readonly Color Slate = Color.FromArgb(70, 82, 112);
        public static readonly Color Input = Color.FromArgb(11, 13, 18);

        public static int CaptionBgr
        {
            get { return (Bg.B << 16) | (Bg.G << 8) | Bg.R; }
        }

        public static float Scale()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) { return g.DpiX / 96f; }
            }
            catch (Exception) { return 1f; }
        }
    }

    internal static class Log
    {
        private static readonly object gate = new object();
        private static readonly StringBuilder sb = new StringBuilder();

        public static void Add(string text)
        {
            lock (gate)
            {
                sb.Append(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture));
                sb.Append("  ");
                sb.Append(text);
                sb.Append("\r\n");
                if (sb.Length > 60000) { sb.Remove(0, sb.Length - 40000); }
            }
        }

        public static string Text()
        {
            lock (gate) { return sb.ToString(); }
        }
    }

    // ================================================================== native methods
    internal static class Win
    {
        public const uint GENERIC_READ = 0x80000000;
        public const uint GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 1;
        public const uint FILE_SHARE_WRITE = 2;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        public const uint WAIT_OBJECT_0 = 0;
        public const int ERROR_IO_PENDING = 997;
        public static readonly IntPtr InvalidHandle = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        public struct SpDeviceInterfaceData
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HidpCaps
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateFile(string fileName, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(IntPtr handle, IntPtr buffer, uint toRead, IntPtr bytesRead, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(IntPtr handle, IntPtr buffer, uint toWrite, IntPtr bytesWritten, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(IntPtr handle, IntPtr overlapped, out uint transferred, bool wait);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIoEx(IntPtr handle, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr CreateEvent(IntPtr attributes, bool manualReset, bool initialState, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ResetEvent(IntPtr handle);

        [DllImport("hid.dll")]
        public static extern void HidD_GetHidGuid(out Guid guid);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetPreparsedData(IntPtr handle, out IntPtr preparsed);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_FreePreparsedData(IntPtr preparsed);

        [DllImport("hid.dll")]
        public static extern int HidP_GetCaps(IntPtr preparsed, out HidpCaps caps);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, string enumerator, IntPtr parent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr deviceInfo, ref Guid classGuid, uint index, ref SpDeviceInterfaceData data);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SpDeviceInterfaceData data, IntPtr detail, uint size, out uint required, IntPtr deviceInfo);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr icon);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        public static void DarkTitleBar(IntPtr handle, int captionBgr)
        {
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(handle, 20, ref on, 4) != 0) { DwmSetWindowAttribute(handle, 19, ref on, 4); }
                int cap = captionBgr;
                DwmSetWindowAttribute(handle, 35, ref cap, 4);
            }
            catch (Exception) { }
        }

        public static void DarkScroll(Control c)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); }
            catch (Exception) { }
        }
    }

    // ================================================================== drawing helpers
    internal static class Gfx
    {
        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = radius * 2f;
            if (d < 1f || r.Width < d || r.Height < d)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180f, 90f);
            p.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
            p.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
            p.CloseFigure();
            return p;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            if (t < 0f) { t = 0f; }
            if (t > 1f) { t = 1f; }
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Lighten(Color c, float t) { return Mix(c, Color.White, t); }
        public static Color Darken(Color c, float t) { return Mix(c, Color.Black, t); }
        public static Color Alpha(Color c, int a) { return Color.FromArgb(a, c.R, c.G, c.B); }
    }

    // glassy button: translucent body, glossy upper half, soft light along the bottom edge
    internal sealed class GlassButton : Button
    {
        private bool hover;
        private bool down;
        private Color accent = Theme.Slate;

        public Color Accent
        {
            get { return accent; }
            set { accent = value; Invalidate(); }
        }

        public GlassButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI Semibold", 9.5f);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { down = true; Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaintBackground(PaintEventArgs pevent) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float s = g.DpiX / 96f;
            RectangleF r = new RectangleF(1f, 1f, Width - 3f, Height - 3f);
            if (r.Width < 6f || r.Height < 6f) { return; }
            float radius = Math.Min(10f * s, r.Height / 2f);

            Color baseC = accent;
            if (!Enabled) { baseC = Gfx.Mix(accent, Color.FromArgb(52, 55, 66), 0.80f); }
            else if (down) { baseC = Gfx.Darken(accent, 0.22f); }
            else if (hover) { baseC = Gfx.Lighten(accent, 0.16f); }

            using (GraphicsPath body = Gfx.Round(r, radius))
            {
                using (LinearGradientBrush fill = new LinearGradientBrush(r, Gfx.Lighten(baseC, 0.08f), Gfx.Darken(baseC, 0.38f), LinearGradientMode.Vertical))
                {
                    g.FillPath(fill, body);
                }

                GraphicsState st = g.Save();
                g.SetClip(body, CombineMode.Intersect);

                RectangleF gl = new RectangleF(r.X, r.Y, r.Width, r.Height * 0.52f);
                int a1 = Enabled ? (down ? 55 : 105) : 35;
                using (LinearGradientBrush gloss = new LinearGradientBrush(gl, Color.FromArgb(a1, 255, 255, 255), Color.FromArgb(8, 255, 255, 255), LinearGradientMode.Vertical))
                {
                    g.FillRectangle(gloss, gl);
                }

                RectangleF bl = new RectangleF(r.X, r.Bottom - r.Height * 0.30f, r.Width, r.Height * 0.30f);
                using (LinearGradientBrush glow = new LinearGradientBrush(bl, Color.FromArgb(0, 255, 255, 255), Color.FromArgb(Enabled ? 40 : 12, 255, 255, 255), LinearGradientMode.Vertical))
                {
                    g.FillRectangle(glow, bl);
                }
                g.Restore(st);

                using (Pen edge = new Pen(Gfx.Alpha(Gfx.Lighten(baseC, 0.55f), Enabled ? 170 : 60), 1f))
                {
                    g.DrawPath(edge, body);
                }
            }

            if (Focused && ShowFocusCues)
            {
                using (GraphicsPath fp = Gfx.Round(new RectangleF(r.X + 3f, r.Y + 3f, r.Width - 6f, r.Height - 6f), Math.Max(2f, radius - 3f)))
                using (Pen fpn = new Pen(Color.FromArgb(120, 255, 255, 255), 1f))
                {
                    fpn.DashStyle = DashStyle.Dot;
                    g.DrawPath(fpn, fp);
                }
            }

            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                RectangleF tr = new RectangleF(r.X + 6f, r.Y + (down ? 1f : 0f), r.Width - 12f, r.Height);
                RectangleF sh = tr;
                sh.Offset(0f, 1f);
                if (Enabled)
                {
                    using (SolidBrush shadow = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
                    {
                        g.DrawString(Text, Font, shadow, sh, sf);
                    }
                }
                using (SolidBrush tb = new SolidBrush(Enabled ? Color.White : Color.FromArgb(128, 134, 150)))
                {
                    g.DrawString(Text, Font, tb, tr, sf);
                }
            }
        }
    }

    // ================================================================== HID access (the receiver's vendor-defined interface)
    internal sealed class HidPort : IDisposable
    {
        public readonly string DevicePath;
        public readonly int InLen;
        public readonly int OutLen;
        public readonly ushort UsagePage;
        public readonly ushort Usage;

        private IntPtr handle = Win.InvalidHandle;
        private IntPtr evt = IntPtr.Zero;
        private IntPtr ov = IntPtr.Zero;
        private IntPtr inBuf = IntPtr.Zero;
        private IntPtr outBuf = IntPtr.Zero;
        private int ovSize;

        public HidPort(string path, ushort usagePage, ushort usage, int inLen, int outLen)
        {
            DevicePath = path;
            UsagePage = usagePage;
            Usage = usage;
            InLen = inLen;
            OutLen = outLen;
        }

        public bool OpenReadWrite(out string why)
        {
            why = "";
            handle = Win.CreateFile(DevicePath, Win.GENERIC_READ | Win.GENERIC_WRITE,
                Win.FILE_SHARE_READ | Win.FILE_SHARE_WRITE, IntPtr.Zero, Win.OPEN_EXISTING, Win.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (handle == Win.InvalidHandle || handle == IntPtr.Zero)
            {
                why = "error " + Marshal.GetLastWin32Error();
                handle = Win.InvalidHandle;
                return false;
            }
            ovSize = (IntPtr.Size == 8) ? 32 : 20;
            ov = Marshal.AllocHGlobal(ovSize);
            inBuf = Marshal.AllocHGlobal(Math.Max(InLen, 1));
            outBuf = Marshal.AllocHGlobal(Math.Max(OutLen, 1));
            evt = Win.CreateEvent(IntPtr.Zero, true, false, null);
            if (evt == IntPtr.Zero) { why = "no event object"; return false; }
            return true;
        }

        private void ResetOverlapped()
        {
            for (int i = 0; i < ovSize; i++) { Marshal.WriteByte(ov, i, 0); }
            Marshal.WriteIntPtr(ov, IntPtr.Size * 2 + 8, evt);   // OVERLAPPED.hEvent
            Win.ResetEvent(evt);
        }

        public bool Write(byte[] data)
        {
            if (handle == Win.InvalidHandle) { return false; }
            for (int i = 0; i < OutLen; i++)
            {
                Marshal.WriteByte(outBuf, i, (i < data.Length) ? data[i] : (byte)0);
            }
            ResetOverlapped();
            bool ok = Win.WriteFile(handle, outBuf, (uint)OutLen, IntPtr.Zero, ov);
            if (!ok)
            {
                int err = Marshal.GetLastWin32Error();
                if (err != Win.ERROR_IO_PENDING)
                {
                    Log.Add("WriteFile failed (error " + err + ")");
                    return false;
                }
                uint w = Win.WaitForSingleObject(evt, 1500);
                if (w != Win.WAIT_OBJECT_0)
                {
                    Win.CancelIoEx(handle, ov);
                    uint dummy;
                    Win.GetOverlappedResult(handle, ov, out dummy, true);
                    Log.Add("WriteFile timed out");
                    return false;
                }
            }
            uint wrote;
            return Win.GetOverlappedResult(handle, ov, out wrote, false);
        }

        // returns one input report, or null on timeout / error
        public byte[] Read(int timeoutMs)
        {
            if (handle == Win.InvalidHandle) { return null; }
            ResetOverlapped();
            bool ok = Win.ReadFile(handle, inBuf, (uint)InLen, IntPtr.Zero, ov);
            if (!ok)
            {
                int err = Marshal.GetLastWin32Error();
                if (err != Win.ERROR_IO_PENDING)
                {
                    Log.Add("ReadFile failed (error " + err + ")");
                    return null;
                }
                uint w = Win.WaitForSingleObject(evt, (uint)Math.Max(timeoutMs, 1));
                if (w != Win.WAIT_OBJECT_0)
                {
                    Win.CancelIoEx(handle, ov);
                    uint dummy;
                    Win.GetOverlappedResult(handle, ov, out dummy, true);   // wait until the cancel has finished
                    return null;
                }
            }
            uint got;
            if (!Win.GetOverlappedResult(handle, ov, out got, false)) { return null; }
            if (got == 0) { return null; }
            byte[] data = new byte[got];
            Marshal.Copy(inBuf, data, 0, (int)got);
            return data;
        }

        public void Dispose()
        {
            if (handle != Win.InvalidHandle && handle != IntPtr.Zero) { Win.CloseHandle(handle); }
            handle = Win.InvalidHandle;
            if (evt != IntPtr.Zero) { Win.CloseHandle(evt); evt = IntPtr.Zero; }
            if (ov != IntPtr.Zero) { Marshal.FreeHGlobal(ov); ov = IntPtr.Zero; }
            if (inBuf != IntPtr.Zero) { Marshal.FreeHGlobal(inBuf); inBuf = IntPtr.Zero; }
            if (outBuf != IntPtr.Zero) { Marshal.FreeHGlobal(outBuf); outBuf = IntPtr.Zero; }
        }
    }

    internal static class HidEnum
    {
        // Finds every Logitech HID interface that carries 20-byte HID++ "long" reports.
        public static List<HidPort> FindHidppPorts()
        {
            List<HidPort> result = new List<HidPort>();
            Guid hidGuid;
            Win.HidD_GetHidGuid(out hidGuid);
            IntPtr set = Win.SetupDiGetClassDevs(ref hidGuid, null, IntPtr.Zero, 0x12);   // present + device interfaces
            if (set == Win.InvalidHandle || set == IntPtr.Zero)
            {
                Log.Add("Could not list HID devices");
                return result;
            }
            int seen = 0;
            try
            {
                uint index = 0;
                while (true)
                {
                    Win.SpDeviceInterfaceData did = new Win.SpDeviceInterfaceData();
                    did.cbSize = Marshal.SizeOf(typeof(Win.SpDeviceInterfaceData));
                    if (!Win.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, index, ref did)) { break; }
                    index++;
                    string path = GetPath(set, ref did);
                    if (path == null) { continue; }
                    if (path.IndexOf("vid_046d", StringComparison.OrdinalIgnoreCase) < 0) { continue; }   // Logitech only
                    seen++;
                    HidPort port = TryPort(path);
                    if (port != null) { result.Add(port); }
                }
            }
            finally
            {
                Win.SetupDiDestroyDeviceInfoList(set);
            }
            Log.Add("Logitech HID interfaces: " + seen + ", usable HID++ ports: " + result.Count);
            return result;
        }

        private static string GetPath(IntPtr set, ref Win.SpDeviceInterfaceData did)
        {
            uint required = 0;
            Win.SetupDiGetDeviceInterfaceDetail(set, ref did, IntPtr.Zero, 0, out required, IntPtr.Zero);
            if (required < 8) { return null; }
            IntPtr detail = Marshal.AllocHGlobal((int)required);
            try
            {
                Marshal.WriteInt32(detail, (IntPtr.Size == 8) ? 8 : 6);   // size of the fixed part of the structure
                uint required2;
                if (!Win.SetupDiGetDeviceInterfaceDetail(set, ref did, detail, required, out required2, IntPtr.Zero)) { return null; }
                return Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + 4));
            }
            finally
            {
                Marshal.FreeHGlobal(detail);
            }
        }

        private static HidPort TryPort(string path)
        {
            // first look at what the interface is, without asking for read/write access
            IntPtr h = Win.CreateFile(path, 0, Win.FILE_SHARE_READ | Win.FILE_SHARE_WRITE, IntPtr.Zero, Win.OPEN_EXISTING, 0, IntPtr.Zero);
            if (h == Win.InvalidHandle || h == IntPtr.Zero) { return null; }
            Win.HidpCaps caps = new Win.HidpCaps();
            bool ok = false;
            try
            {
                IntPtr pp;
                if (Win.HidD_GetPreparsedData(h, out pp))
                {
                    int st = Win.HidP_GetCaps(pp, out caps);
                    Win.HidD_FreePreparsedData(pp);
                    ok = (st == 0x00110000);
                }
            }
            finally
            {
                Win.CloseHandle(h);
            }
            if (!ok) { return null; }
            Log.Add("  interface: usage page 0x" + caps.UsagePage.ToString("X4") + ", usage 0x" + caps.Usage.ToString("X4") +
                    ", in " + caps.InputReportByteLength + " bytes, out " + caps.OutputReportByteLength + " bytes");
            if (caps.UsagePage < 0xFF00 || caps.InputReportByteLength != 20 || caps.OutputReportByteLength != 20) { return null; }

            HidPort port = new HidPort(path, caps.UsagePage, caps.Usage, caps.InputReportByteLength, caps.OutputReportByteLength);
            string why;
            if (!port.OpenReadWrite(out why))
            {
                Log.Add("    could not open it: " + why);
                port.Dispose();
                return null;
            }
            Log.Add("    -> HID++ long-report port opened");
            return port;
        }
    }

    // ================================================================== HID++ 2.0
    internal sealed class BatteryReading
    {
        public int Percent = -1;
        public bool Charging;
        public int Millivolts = -1;
        public string Source = "";
        public string LevelText = "";
    }

    internal sealed class HidppLink
    {
        private readonly HidPort port;
        private int counter;

        public HidppLink(HidPort p) { port = p; }

        private byte NextSw()
        {
            counter = (counter % 15) + 1;   // software id 1..15, changes every request so old replies never match
            return (byte)counter;
        }

        // One request / reply. Returns the reply report, or null (no answer, or an error reply: see err).
        public byte[] Call(byte dev, int featIdx, int func, byte[] parms, int timeoutMs, out int err)
        {
            err = 0;
            byte sw = NextSw();
            byte[] req = new byte[20];
            req[0] = 0x11;
            req[1] = dev;
            req[2] = (byte)featIdx;
            req[3] = (byte)((func << 4) | sw);
            if (parms != null)
            {
                for (int i = 0; i < parms.Length && i < 16; i++) { req[4 + i] = parms[i]; }
            }
            if (!port.Write(req)) { return null; }

            DateTime end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (true)
            {
                int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                if (left <= 0) { return null; }
                byte[] r = port.Read(left);
                if (r == null) { return null; }
                if (r.Length < 7 || r[1] != dev) { continue; }
                if (r[2] == req[2] && r[3] == req[3]) { return r; }                          // our reply
                if (r[2] == 0xFF && r[3] == req[2] && r[4] == req[3]) { err = r[5]; return null; }   // error reply for our request
            }
        }

        // IRoot.GetFeature: -1 = no answer, 0 = feature not supported, otherwise the feature's index
        public int FeatureIndex(byte dev, ushort featureId, int timeoutMs)
        {
            int err;
            byte[] r = Call(dev, 0, 0, new byte[] { (byte)(featureId >> 8), (byte)(featureId & 0xFF) }, timeoutMs, out err);
            if (r == null) { return -1; }
            return r[4];
        }

        // IRoot.GetProtocolVersion works as a "ping"
        public bool Ping(byte dev, int timeoutMs, out int major, out int minor)
        {
            int err;
            major = 0;
            minor = 0;
            byte[] r = Call(dev, 0, 1, new byte[] { 0, 0, 0x5A }, timeoutMs, out err);
            if (r == null) { return false; }
            major = r[4];
            minor = r[5];
            return true;
        }

        public string ReadName(byte dev, int nameIdx)
        {
            int err;
            byte[] r = Call(dev, nameIdx, 0, null, 800, out err);
            if (r == null) { return null; }
            int count = r[4];
            if (count <= 0 || count > 64) { return null; }
            StringBuilder sb = new StringBuilder();
            int guard = 0;
            while (sb.Length < count && guard < 8)
            {
                guard++;
                r = Call(dev, nameIdx, 1, new byte[] { (byte)sb.Length }, 800, out err);
                if (r == null) { break; }
                int before = sb.Length;
                for (int i = 4; i < r.Length && sb.Length < count; i++)
                {
                    if (r[i] == 0) { break; }
                    sb.Append((char)r[i]);
                }
                if (sb.Length == before) { break; }
            }
            string s = sb.ToString().Trim();
            return (s.Length > 0) ? s : null;
        }

        public int ReadType(byte dev, int nameIdx)
        {
            int err;
            byte[] r = Call(dev, nameIdx, 2, null, 800, out err);
            if (r == null) { return -1; }
            return r[4];
        }

        private static string Hex(byte[] r, int from, int count)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = from; i < from + count && i < r.Length; i++)
            {
                if (sb.Length > 0) { sb.Append(' '); }
                sb.Append(r[i].ToString("X2"));
            }
            return sb.ToString();
        }

        private static readonly int[] VoltTab = new int[] { 4186, 4067, 3989, 3922, 3859, 3811, 3778, 3751, 3717, 3671, 3646, 3579, 3500 };
        private static readonly int[] PctTab = new int[] { 100, 90, 80, 70, 60, 50, 40, 30, 20, 10, 5, 2, 0 };

        // rough single-cell Li-ion curve, only used by devices that report a voltage instead of a percentage
        public static int VoltageToPercent(int mv)
        {
            int last = VoltTab.Length - 1;
            if (mv >= VoltTab[0]) { return 100; }
            if (mv <= VoltTab[last]) { return 0; }
            for (int i = 0; i < last; i++)
            {
                if (mv <= VoltTab[i] && mv > VoltTab[i + 1])
                {
                    double t = (double)(mv - VoltTab[i + 1]) / (double)(VoltTab[i] - VoltTab[i + 1]);
                    return (int)Math.Round(PctTab[i + 1] + t * (PctTab[i] - PctTab[i + 1]));
                }
            }
            return 0;
        }

        public BatteryReading ReadBattery(byte dev, int featureId, int featIdx)
        {
            int err;
            BatteryReading b = new BatteryReading();

            if (featureId == 0x1004)            // Unified Battery, function 1 = GetStatus
            {
                byte[] r = Call(dev, featIdx, 1, null, 900, out err);
                if (r == null) { Log.Add("0x1004 GetStatus: no answer (error " + err + ")"); return null; }
                Log.Add("0x1004 reply bytes: " + Hex(r, 4, 6));
                int pct = r[4];
                int flags = r[5];
                int st = r[6];
                b.Source = "Unified Battery (0x1004)";
                b.Charging = (st == 1 || st == 2);
                if (pct == 0)
                {
                    if ((flags & 8) != 0) { pct = 100; }
                    else if ((flags & 4) != 0) { pct = 70; }
                    else if ((flags & 2) != 0) { pct = 25; }
                    else if ((flags & 1) != 0) { pct = 5; }
                }
                b.Percent = Math.Min(100, pct);
                if (st == 1 || st == 2) { b.LevelText = "Charging"; }
                else if (st == 3) { b.LevelText = "Fully charged"; }
                else if (st == 4) { b.LevelText = "Charging problem"; }
                else if ((flags & 1) != 0) { b.LevelText = "Critical - replace or recharge now"; }
                else if ((flags & 2) != 0) { b.LevelText = "Low"; }
                return b;
            }

            if (featureId == 0x1000)            // Battery Status, function 0 = GetBatteryLevelStatus
            {
                byte[] r = Call(dev, featIdx, 0, null, 900, out err);
                if (r == null) { Log.Add("0x1000 GetBatteryLevelStatus: no answer (error " + err + ")"); return null; }
                Log.Add("0x1000 reply bytes: " + Hex(r, 4, 6));
                int level = r[4];
                int st = r[6];
                b.Source = "Battery Status (0x1000)";
                b.Charging = (st == 1 || st == 2 || st == 4);
                if (st == 3 && level == 0) { level = 100; }
                b.Percent = Math.Min(100, level);
                if (b.Charging) { b.LevelText = "Charging"; }
                else if (st == 3) { b.LevelText = "Fully charged"; }
                else if (st >= 5) { b.LevelText = "Battery problem reported"; }
                else if (level > 0 && level <= 5) { b.LevelText = "Critical - replace the battery"; }
                else if (level > 5 && level <= 15) { b.LevelText = "Low"; }
                return b;
            }

            if (featureId == 0x1001)            // Battery Voltage, function 0 = GetBatteryVoltage
            {
                byte[] r = Call(dev, featIdx, 0, null, 900, out err);
                if (r == null) { Log.Add("0x1001 GetBatteryVoltage: no answer (error " + err + ")"); return null; }
                Log.Add("0x1001 reply bytes: " + Hex(r, 4, 6));
                int mv = (r[4] << 8) | r[5];
                int flags = r[6];
                b.Source = "Battery Voltage (0x1001)";
                b.Millivolts = mv;
                b.Charging = ((flags & 0x80) != 0);
                b.Percent = VoltageToPercent(mv);
                b.LevelText = "Estimated from " + (mv / 1000.0).ToString("0.00", CultureInfo.InvariantCulture) + " V";
                return b;
            }

            return null;
        }
    }

    // ================================================================== scanning
    internal sealed class DeviceInfo
    {
        public string Key = "";
        public string Name = "Logitech device";
        public int Kind = 3;               // 0 keyboard, 3 mouse, 8 headset ...
        public int Percent = -1;
        public bool Charging;
        public bool Online;
        public int Millivolts = -1;
        public string Source = "";
        public string LevelText = "";
        public DateTime Updated = DateTime.MinValue;

        public DeviceInfo Clone() { return (DeviceInfo)MemberwiseClone(); }
    }

    internal sealed class ScanResult
    {
        public List<DeviceInfo> Devices = new List<DeviceInfo>();
        public int Ports;
    }

    internal sealed class DevCache
    {
        public string Name;
        public int Kind = -1;
        public int NameIndex = -1;
        public int BattFeature;
        public int BattIndex = -1;
    }

    internal static class Scanner
    {
        private static readonly object gate = new object();
        private static readonly Dictionary<string, DevCache> cache = new Dictionary<string, DevCache>();
        private static readonly Dictionary<string, DeviceInfo> lastGood = new Dictionary<string, DeviceInfo>();
        private static readonly Dictionary<string, List<byte>> known = new Dictionary<string, List<byte>>();

        private static string Key(HidPort port, byte idx)
        {
            return port.DevicePath + "#" + idx.ToString(CultureInfo.InvariantCulture);
        }

        public static ScanResult Scan()
        {
            lock (gate)
            {
                ScanResult res = new ScanResult();
                Log.Add("---- scan ----");
                List<HidPort> ports = HidEnum.FindHidppPorts();
                res.Ports = ports.Count;
                try
                {
                    foreach (HidPort port in ports)
                    {
                        HidppLink link = new HidppLink(port);
                        List<byte> order = new List<byte>();
                        bool wasKnown = known.ContainsKey(port.DevicePath);
                        if (wasKnown)
                        {
                            order.AddRange(known[port.DevicePath]);
                        }
                        else
                        {
                            for (int i = 1; i <= 6; i++) { order.Add((byte)i); }   // receiver slots 1..6
                        }
                        List<byte> alive = new List<byte>();
                        Probe(link, port, order, wasKnown ? 1500 : 500, alive, res);
                        if (alive.Count == 0 && !wasKnown)
                        {
                            List<byte> direct = new List<byte>();
                            direct.Add(0xFF);                                       // device connected by cable
                            Probe(link, port, direct, 500, alive, res);
                        }
                        List<byte> keep = new List<byte>(alive);
                        foreach (byte b in order)
                        {
                            if (!keep.Contains(b) && lastGood.ContainsKey(Key(port, b))) { keep.Add(b); }
                        }
                        if (keep.Count > 0) { known[port.DevicePath] = keep; }
                        else { known.Remove(port.DevicePath); }
                    }
                }
                finally
                {
                    foreach (HidPort p in ports) { p.Dispose(); }
                }
                return res;
            }
        }

        private static void Probe(HidppLink link, HidPort port, List<byte> indexes, int timeoutMs, List<byte> alive, ScanResult res)
        {
            foreach (byte idx in indexes)
            {
                string key = Key(port, idx);
                DeviceInfo d = null;
                try { d = ReadDevice(link, key, idx, timeoutMs); }
                catch (Exception ex) { Log.Add("Reading device " + idx + " failed: " + ex.Message); }
                if (d != null)
                {
                    alive.Add(idx);
                    lastGood[key] = d.Clone();
                    res.Devices.Add(d);
                }
                else if (lastGood.ContainsKey(key))
                {
                    DeviceInfo old = lastGood[key].Clone();
                    old.Online = false;
                    res.Devices.Add(old);
                }
            }
        }

        private static DeviceInfo ReadDevice(HidppLink link, string key, byte idx, int timeoutMs)
        {
            int major;
            int minor;
            if (!link.Ping(idx, timeoutMs, out major, out minor)) { return null; }
            Log.Add("Device " + idx + " answered (HID++ " + major + "." + minor + ")");

            DevCache c;
            if (!cache.TryGetValue(key, out c))
            {
                c = new DevCache();
                cache[key] = c;
            }
            DeviceInfo d = new DeviceInfo();
            d.Key = key;
            d.Online = true;
            d.Updated = DateTime.Now;

            if (c.NameIndex < 0) { c.NameIndex = link.FeatureIndex(idx, 0x0005, 800); }
            if (c.NameIndex > 0)
            {
                if (c.Name == null) { c.Name = link.ReadName(idx, c.NameIndex); }
                if (c.Kind < 0) { c.Kind = link.ReadType(idx, c.NameIndex); }
            }
            d.Name = (c.Name != null) ? c.Name : ("Logitech device " + idx);
            if (c.Kind >= 0) { d.Kind = c.Kind; }

            BatteryReading b = null;
            if (c.BattIndex > 0) { b = link.ReadBattery(idx, c.BattFeature, c.BattIndex); }
            if (b == null)
            {
                int[] candidates = new int[] { 0x1004, 0x1000, 0x1001 };
                foreach (int fid in candidates)
                {
                    int fi = link.FeatureIndex(idx, (ushort)fid, 900);
                    if (fi < 0) { break; }
                    if (fi == 0) { continue; }
                    b = link.ReadBattery(idx, fid, fi);
                    if (b != null)
                    {
                        c.BattFeature = fid;
                        c.BattIndex = fi;
                        break;
                    }
                }
            }
            if (b == null)
            {
                d.LevelText = "Battery level not reported by this device";
                return d;
            }
            d.Percent = b.Percent;
            d.Charging = b.Charging;
            d.Millivolts = b.Millivolts;
            d.Source = b.Source;
            d.LevelText = b.LevelText;
            Log.Add(d.Name + ": " + d.Percent + "% via " + d.Source);
            return d;
        }
    }

    // ================================================================== settings (registry)
    internal static class Settings
    {
        public static int IntervalSec = 60;
        public static bool LowAlert = true;
        public static int LowPercent = 15;

        private const string KeyPath = "Software\\BatteryCheck";
        private const string RunPath = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

        public static void Load()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath, false))
                {
                    if (k == null) { return; }
                    object v = k.GetValue("IntervalSec");
                    if (v is int) { IntervalSec = (int)v; }
                    v = k.GetValue("LowAlert");
                    if (v is int) { LowAlert = ((int)v) != 0; }
                }
            }
            catch (Exception) { }
            if (IntervalSec < 15) { IntervalSec = 15; }
        }

        public static void Save()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    if (k == null) { return; }
                    k.SetValue("IntervalSec", IntervalSec, RegistryValueKind.DWord);
                    k.SetValue("LowAlert", LowAlert ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch (Exception) { }
        }

        public static bool GetAutostart()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunPath, false))
                {
                    return (k != null && k.GetValue("BatteryCheck") != null);
                }
            }
            catch (Exception) { return false; }
        }

        public static void SetAutostart(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunPath, true))
                {
                    if (k == null) { return; }
                    if (on) { k.SetValue("BatteryCheck", "\"" + Application.ExecutablePath + "\" --tray"); }
                    else { k.DeleteValue("BatteryCheck", false); }
                }
            }
            catch (Exception ex) { Log.Add("Could not change the start-with-Windows setting: " + ex.Message); }
        }
    }

    // ================================================================== dark menus
    internal sealed class DarkColors : ProfessionalColorTable
    {
        private static readonly Color Back = Color.FromArgb(24, 28, 38);
        private static readonly Color Line = Color.FromArgb(52, 60, 82);
        private static readonly Color Hot = Color.FromArgb(40, 52, 72);

        public override Color ToolStripDropDownBackground { get { return Back; } }
        public override Color ImageMarginGradientBegin { get { return Back; } }
        public override Color ImageMarginGradientMiddle { get { return Back; } }
        public override Color ImageMarginGradientEnd { get { return Back; } }
        public override Color MenuBorder { get { return Line; } }
        public override Color MenuItemBorder { get { return Hot; } }
        public override Color MenuItemSelected { get { return Hot; } }
        public override Color MenuItemSelectedGradientBegin { get { return Hot; } }
        public override Color MenuItemSelectedGradientEnd { get { return Hot; } }
        public override Color MenuItemPressedGradientBegin { get { return Hot; } }
        public override Color MenuItemPressedGradientMiddle { get { return Hot; } }
        public override Color MenuItemPressedGradientEnd { get { return Hot; } }
        public override Color CheckBackground { get { return Theme.Accent; } }
        public override Color CheckSelectedBackground { get { return Theme.Accent; } }
        public override Color CheckPressedBackground { get { return Theme.Accent; } }
        public override Color SeparatorDark { get { return Line; } }
        public override Color SeparatorLight { get { return Back; } }
    }

    // ================================================================== the main picture
    internal sealed class BatteryView : Control
    {
        public const int HeaderH = 56;
        public const int RowH = 78;
        public const int CardPad = 6;

        public List<DeviceInfo> Devices = new List<DeviceInfo>();
        public string EmptyText = "";
        public string Footer = "";
        public bool Busy;

        public BatteryView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
        }

        public int Rows
        {
            get { return Math.Max(1, Devices.Count); }
        }

        // height of the whole window (client area) for a number of rows
        public static int PreferredHeight(int rows, float s)
        {
            return (int)Math.Ceiling((HeaderH + rows * RowH + 2 * CardPad + 88) * s);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            float s = g.DpiX / 96f;
            int rows = Rows;

            using (Font title = new Font("Segoe UI Semibold", 15f))
            using (SolidBrush tb = new SolidBrush(Theme.Text))
            {
                g.DrawString("Battery Check", title, tb, 20f * s, 12f * s);
            }
            using (Font sub = new Font("Segoe UI", 8.5f))
            using (SolidBrush mb = new SolidBrush(Theme.Muted))
            {
                g.DrawString("Logitech wireless devices", sub, mb, 22f * s, 37f * s);
            }

            RectangleF card = new RectangleF(14f * s, HeaderH * s, Width - 28f * s, (rows * RowH + 2 * CardPad) * s);
            using (GraphicsPath cp = Gfx.Round(card, 14f * s))
            {
                using (LinearGradientBrush cb = new LinearGradientBrush(card, Theme.Card1, Theme.Card2, LinearGradientMode.Vertical))
                {
                    g.FillPath(cb, cp);
                }
                GraphicsState st = g.Save();
                g.SetClip(cp, CombineMode.Intersect);
                RectangleF gl = new RectangleF(card.X, card.Y, card.Width, Math.Min(card.Height * 0.5f, 60f * s));
                using (LinearGradientBrush gb = new LinearGradientBrush(gl, Color.FromArgb(30, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical))
                {
                    g.FillRectangle(gb, gl);
                }
                g.Restore(st);
                using (Pen bp = new Pen(Theme.Border, 1f))
                {
                    g.DrawPath(bp, cp);
                }
            }

            if (Devices.Count == 0)
            {
                string msg = Busy ? "Looking for Logitech devices..." : EmptyText;
                using (Font mf = new Font("Segoe UI", 10f))
                using (SolidBrush mbr = new SolidBrush(Theme.Muted))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    RectangleF mr = new RectangleF(card.X + 18f * s, card.Y, card.Width - 36f * s, card.Height);
                    g.DrawString(msg, mf, mbr, mr, sf);
                }
            }
            else
            {
                for (int i = 0; i < Devices.Count; i++)
                {
                    float top = card.Y + (CardPad + i * RowH) * s;
                    if (i > 0)
                    {
                        using (Pen lp = new Pen(Color.FromArgb(38, 46, 64), 1f))
                        {
                            g.DrawLine(lp, card.X + 16f * s, top, card.Right - 16f * s, top);
                        }
                    }
                    DrawRow(g, Devices[i], new RectangleF(card.X, top, card.Width, RowH * s), s);
                }
            }

            string foot = Busy ? "Refreshing..." : Footer;
            using (Font ff = new Font("Segoe UI", 8.5f))
            using (SolidBrush fb = new SolidBrush(Theme.Muted))
            {
                g.DrawString(foot, ff, fb, 20f * s, card.Bottom + 10f * s);
            }
        }

        private static void DrawRow(Graphics g, DeviceInfo d, RectangleF r, float s)
        {
            bool dim = !d.Online;
            Color ink = dim ? Color.FromArgb(118, 126, 146) : Theme.Text;

            RectangleF ic = new RectangleF(r.X + 24f * s, r.Y + 17f * s, 20f * s, 30f * s);
            DrawKindIcon(g, d.Kind, ic, dim ? Theme.Muted : Color.FromArgb(172, 184, 206), s);

            float tx = r.X + 62f * s;
            float right = r.Right - 20f * s;

            using (Font nf = new Font("Segoe UI Semibold", 11f))
            using (SolidBrush nb = new SolidBrush(ink))
            using (StringFormat nsf = new StringFormat())
            {
                nsf.Trimming = StringTrimming.EllipsisCharacter;
                nsf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(d.Name, nf, nb, new RectangleF(tx, r.Y + 10f * s, right - tx - 100f * s, 22f * s), nsf);
            }

            string pt = (d.Percent >= 0) ? (d.Percent.ToString(CultureInfo.InvariantCulture) + "%") : "--%";
            using (Font pf = new Font("Segoe UI Light", 20f))
            using (SolidBrush pb = new SolidBrush(ink))
            using (StringFormat psf = new StringFormat())
            {
                psf.Alignment = StringAlignment.Far;
                g.DrawString(pt, pf, pb, new RectangleF(right - 110f * s, r.Y + 4f * s, 110f * s, 34f * s), psf);
                if (d.Charging && d.Online)
                {
                    SizeF sz = g.MeasureString(pt, pf);
                    DrawBolt(g, right - sz.Width - 14f * s, r.Y + 13f * s, 20f * s, Color.FromArgb(251, 191, 36));
                }
            }

            string sub = d.Online ? d.LevelText : "No signal - move the mouse, then press Refresh";
            if (!string.IsNullOrEmpty(sub))
            {
                using (Font sf2 = new Font("Segoe UI", 8.5f))
                using (SolidBrush sb2 = new SolidBrush(dim ? Color.FromArgb(150, 130, 120) : Theme.Muted))
                using (StringFormat ssf = new StringFormat())
                {
                    ssf.Trimming = StringTrimming.EllipsisCharacter;
                    ssf.FormatFlags = StringFormatFlags.NoWrap;
                    g.DrawString(sub, sf2, sb2, new RectangleF(tx, r.Y + 31f * s, right - tx, 16f * s), ssf);
                }
            }

            DrawBar(g, new RectangleF(tx, r.Y + 54f * s, right - tx, 8f * s), d.Percent, dim);
        }

        private static void DrawBar(Graphics g, RectangleF r, int percent, bool dim)
        {
            float rad = r.Height / 2f;
            using (GraphicsPath track = Gfx.Round(r, rad))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(37, 43, 58)))
            {
                g.FillPath(tb, track);
            }
            if (percent <= 0) { return; }

            Color c1;
            Color c2;
            if (percent > 40) { c1 = Color.FromArgb(70, 226, 246); c2 = Color.FromArgb(10, 150, 184); }
            else if (percent > 20) { c1 = Color.FromArgb(252, 205, 70); c2 = Color.FromArgb(217, 119, 6); }
            else { c1 = Color.FromArgb(250, 128, 128); c2 = Color.FromArgb(220, 38, 38); }
            if (dim)
            {
                c1 = Gfx.Mix(c1, Color.FromArgb(90, 96, 112), 0.7f);
                c2 = Gfx.Mix(c2, Color.FromArgb(60, 64, 78), 0.7f);
            }

            float fw = Math.Max(r.Height, r.Width * Math.Min(percent, 100) / 100f);
            RectangleF fr = new RectangleF(r.X, r.Y, fw, r.Height);
            using (GraphicsPath fp = Gfx.Round(fr, rad))
            {
                using (LinearGradientBrush fb = new LinearGradientBrush(fr, c1, c2, LinearGradientMode.Vertical))
                {
                    g.FillPath(fb, fp);
                }
                GraphicsState st = g.Save();
                g.SetClip(fp, CombineMode.Intersect);
                RectangleF gl = new RectangleF(fr.X, fr.Y, fr.Width, fr.Height * 0.5f);
                using (LinearGradientBrush gb = new LinearGradientBrush(gl, Color.FromArgb(110, 255, 255, 255), Color.FromArgb(8, 255, 255, 255), LinearGradientMode.Vertical))
                {
                    g.FillRectangle(gb, gl);
                }
                g.Restore(st);
            }
        }

        private static void DrawBolt(Graphics g, float x, float y, float h, Color c)
        {
            float w = h * 0.55f;
            PointF[] pts = new PointF[]
            {
                new PointF(x + w * 0.62f, y),
                new PointF(x, y + h * 0.58f),
                new PointF(x + w * 0.46f, y + h * 0.58f),
                new PointF(x + w * 0.34f, y + h),
                new PointF(x + w, y + h * 0.38f),
                new PointF(x + w * 0.54f, y + h * 0.38f)
            };
            using (SolidBrush b = new SolidBrush(c)) { g.FillPolygon(b, pts); }
        }

        private static void DrawKindIcon(Graphics g, int kind, RectangleF r, Color c, float s)
        {
            using (Pen p = new Pen(c, 1.8f * s))
            {
                p.LineJoin = LineJoin.Round;
                if (kind == 0)           // keyboard
                {
                    RectangleF k = new RectangleF(r.X - 6f * s, r.Y + 8f * s, r.Width + 12f * s, r.Height - 14f * s);
                    using (GraphicsPath kp = Gfx.Round(k, 3f * s)) { g.DrawPath(p, kp); }
                    g.DrawLine(p, k.X + 5f * s, k.Y + k.Height * 0.38f, k.Right - 5f * s, k.Y + k.Height * 0.38f);
                    g.DrawLine(p, k.X + 8f * s, k.Y + k.Height * 0.68f, k.Right - 8f * s, k.Y + k.Height * 0.68f);
                }
                else if (kind == 3 || kind < 0)      // mouse
                {
                    using (GraphicsPath body = Gfx.Round(r, r.Width / 2f)) { g.DrawPath(p, body); }
                    float cx = r.X + r.Width / 2f;
                    g.DrawLine(p, cx, r.Y + 2f * s, cx, r.Y + r.Height * 0.38f);
                    g.DrawLine(p, r.X + 1f * s, r.Y + r.Height * 0.40f, r.Right - 1f * s, r.Y + r.Height * 0.40f);
                }
                else                     // anything else: a battery outline
                {
                    RectangleF b = new RectangleF(r.X - 4f * s, r.Y + 6f * s, r.Width + 8f * s, r.Height - 12f * s);
                    using (GraphicsPath bp = Gfx.Round(b, 3f * s)) { g.DrawPath(p, bp); }
                    g.DrawLine(p, b.Right + 2f * s, b.Y + b.Height * 0.3f, b.Right + 2f * s, b.Y + b.Height * 0.7f);
                }
            }
        }
    }

    // ================================================================== log window
    internal sealed class LogForm : Form
    {
        public LogForm(string text)
        {
            float s = Theme.Scale();
            Text = "Battery Check - log";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9f);
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size((int)(720 * s), (int)(460 * s));
            ShowInTaskbar = false;

            TextBox tb = new TextBox();
            tb.Multiline = true;
            tb.ReadOnly = true;
            tb.WordWrap = false;
            tb.ScrollBars = ScrollBars.Both;
            tb.Font = new Font("Consolas", 9f);
            tb.BackColor = Theme.Input;
            tb.ForeColor = Theme.Text;
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.Dock = DockStyle.Fill;
            tb.Text = text;
            tb.SelectionStart = tb.Text.Length;
            tb.ScrollToCaret();

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = (int)(56 * s);
            bottom.BackColor = Theme.Bg;

            GlassButton copy = new GlassButton();
            copy.Text = "Copy log";
            copy.Accent = Theme.Accent;
            copy.SetBounds((int)(14 * s), (int)(10 * s), (int)(130 * s), (int)(36 * s));
            copy.Click += delegate(object s1, EventArgs e1)
            {
                try { Clipboard.SetText(tb.Text); } catch (Exception) { }
            };

            GlassButton close = new GlassButton();
            close.Text = "Close";
            close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            close.SetBounds(ClientSize.Width - (int)(14 * s) - (int)(110 * s), (int)(10 * s), (int)(110 * s), (int)(36 * s));
            close.Click += delegate(object s2, EventArgs e2) { Close(); };

            bottom.Controls.Add(copy);
            bottom.Controls.Add(close);
            Controls.Add(tb);
            Controls.Add(bottom);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Win.DarkTitleBar(Handle, Theme.CaptionBgr);
        }
    }

    // ================================================================== main window + tray
    internal sealed class MainForm : Form
    {
        private readonly BatteryView view = new BatteryView();
        private readonly GlassButton btnRefresh = new GlassButton();
        private readonly GlassButton btnMenu = new GlassButton();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly Dictionary<string, bool> lowNotified = new Dictionary<string, bool>();
        private readonly float scale;

        private List<DeviceInfo> devices = new List<DeviceInfo>();
        private ContextMenuStrip trayMenu;
        private ContextMenuStrip settingsMenu;
        private Icon trayIcon;
        private bool startHidden;
        private bool exiting;
        private bool scanning;
        private bool balloonShown;
        private bool resumePending;
        private DateTime lastScan = DateTime.MinValue;

        public MainForm(bool hidden, EventWaitHandle showEvent)
        {
            startHidden = hidden;
            scale = Theme.Scale();
            Settings.Load();

            Text = "Battery Check";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }

            view.Dock = DockStyle.Fill;
            btnRefresh.Text = "Refresh";
            btnRefresh.Accent = Theme.Accent;
            btnRefresh.Click += delegate(object s1, EventArgs e1) { StartScan(); };
            btnMenu.Text = "Settings";
            btnMenu.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnMenu.Click += delegate(object s2, EventArgs e2) { ShowSettingsMenu(); };
            view.Controls.Add(btnRefresh);
            view.Controls.Add(btnMenu);
            Controls.Add(view);
            view.EmptyText = "Looking for your Logitech receiver...";
            ApplyLayout();

            tray.Visible = true;
            tray.Text = "Battery Check";
            tray.MouseClick += delegate(object s3, MouseEventArgs e3)
            {
                if (e3.Button == MouseButtons.Left) { ShowWindow(); }
            };
            BuildTrayMenu();
            SetTrayIcon(-1);

            timer.Interval = Settings.IntervalSec * 1000;
            timer.Tick += delegate(object s4, EventArgs e4) { StartScan(); };
            timer.Start();

            SystemEvents.PowerModeChanged += new PowerModeChangedEventHandler(OnPowerMode);

            // a second launch asks this window to come to the front
            ThreadPool.RegisterWaitForSingleObject(showEvent, delegate(object state, bool timedOut)
            {
                try { BeginInvoke(new MethodInvoker(ShowWindow)); } catch (Exception) { }
            }, null, -1, false);

            IntPtr forceHandle = Handle;    // the background scan needs a window handle to report back to
            StartScan();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden)
            {
                startHidden = false;
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Win.DarkTitleBar(Handle, Theme.CaptionBgr);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized) { Hide(); }   // minimise = go to the tray
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SystemEvents.PowerModeChanged -= new PowerModeChangedEventHandler(OnPowerMode);
            timer.Stop();
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosed(e);
        }

        private void HideToTray()
        {
            Hide();
            if (!balloonShown)
            {
                balloonShown = true;
                tray.ShowBalloonTip(3000, "Battery Check", "Still running here in the tray. Right-click the icon to exit.", ToolTipIcon.Info);
            }
        }

        private void ShowWindow()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            if ((DateTime.Now - lastScan).TotalSeconds > 15) { StartScan(); }
        }

        private void ExitApp()
        {
            exiting = true;
            tray.Visible = false;
            Application.Exit();
        }

        private void OnPowerMode(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode != PowerModes.Resume) { return; }
            try
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    if (resumePending) { return; }
                    resumePending = true;
                    System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
                    t.Interval = 4000;     // give the receiver a moment after waking up
                    t.Tick += delegate(object s5, EventArgs e5)
                    {
                        t.Stop();
                        t.Dispose();
                        resumePending = false;
                        StartScan();
                    };
                    t.Start();
                }));
            }
            catch (Exception) { }
        }

        // ---------------------------------------------------------- layout
        private void ApplyLayout()
        {
            int rows = view.Rows;
            int w = (int)(400 * scale);
            int h = BatteryView.PreferredHeight(rows, scale);
            if (ClientSize.Width != w || ClientSize.Height != h) { ClientSize = new Size(w, h); }
            int y = (int)((BatteryView.HeaderH + rows * BatteryView.RowH + 2 * BatteryView.CardPad + 36) * scale);
            btnRefresh.SetBounds((int)(14 * scale), y, (int)(150 * scale), (int)(36 * scale));
            btnMenu.SetBounds(w - (int)(14 * scale) - (int)(120 * scale), y, (int)(120 * scale), (int)(36 * scale));
            view.Invalidate();
        }

        // ---------------------------------------------------------- scanning
        private void StartScan()
        {
            if (scanning) { return; }
            scanning = true;
            view.Busy = true;
            btnRefresh.Enabled = false;
            view.Invalidate();
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                ScanResult res = null;
                string error = null;
                try { res = Scanner.Scan(); }
                catch (Exception ex)
                {
                    error = ex.Message;
                    Log.Add("Scan failed: " + ex.ToString());
                }
                try { BeginInvoke(new MethodInvoker(delegate { ApplyScan(res, error); })); }
                catch (Exception) { }
            });
        }

        private void ApplyScan(ScanResult res, string error)
        {
            scanning = false;
            view.Busy = false;
            btnRefresh.Enabled = true;
            lastScan = DateTime.Now;

            if (res == null)
            {
                devices = new List<DeviceInfo>();
                view.EmptyText = "Something went wrong while looking for devices.\r\nOpen Settings > Show log for details.";
            }
            else
            {
                devices = res.Devices;
                if (res.Ports == 0)
                {
                    view.EmptyText = "No Logitech receiver found.\r\nPlug in the mouse's USB receiver, then press Refresh.";
                }
                else if (devices.Count == 0)
                {
                    view.EmptyText = "Receiver found, but the mouse did not answer.\r\nMove the mouse (it may be asleep), then press Refresh.";
                }
            }

            view.Devices = devices;
            string every = (Settings.IntervalSec >= 60) ? ((Settings.IntervalSec / 60).ToString(CultureInfo.InvariantCulture) + " min") : (Settings.IntervalSec.ToString(CultureInfo.InvariantCulture) + " s");
            view.Footer = "Updated " + lastScan.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "   |   checks every " + every;
            ApplyLayout();
            UpdateTray();
            CheckLow();
        }

        private DeviceInfo Primary()
        {
            DeviceInfo best = null;
            foreach (DeviceInfo d in devices)
            {
                if (d.Percent < 0) { continue; }
                if (best == null || (d.Online && !best.Online) || (d.Online == best.Online && d.Percent < best.Percent)) { best = d; }
            }
            return best;
        }

        private void UpdateTray()
        {
            DeviceInfo p = Primary();
            SetTrayIcon((p != null) ? p.Percent : -1);
            string t;
            if (devices.Count == 0) { t = "Battery Check - no device"; }
            else
            {
                StringBuilder sb = new StringBuilder();
                foreach (DeviceInfo d in devices)
                {
                    if (sb.Length > 0) { sb.Append(" | "); }
                    sb.Append(d.Name);
                    sb.Append(": ");
                    sb.Append((d.Percent >= 0) ? (d.Percent.ToString(CultureInfo.InvariantCulture) + "%") : "?");
                    if (!d.Online) { sb.Append(" (no signal)"); }
                }
                t = sb.ToString();
            }
            if (t.Length > 63) { t = t.Substring(0, 60) + "..."; }
            tray.Text = t;
        }

        private void CheckLow()
        {
            if (!Settings.LowAlert) { return; }
            foreach (DeviceInfo d in devices)
            {
                if (!d.Online || d.Percent < 0) { continue; }
                if (!d.Charging && d.Percent <= Settings.LowPercent)
                {
                    if (!lowNotified.ContainsKey(d.Key))
                    {
                        lowNotified[d.Key] = true;
                        tray.ShowBalloonTip(8000, "Battery low", d.Name + " is at " + d.Percent.ToString(CultureInfo.InvariantCulture) + "%", ToolTipIcon.Warning);
                    }
                }
                else if (d.Percent > Settings.LowPercent + 5 || d.Charging)
                {
                    lowNotified.Remove(d.Key);
                }
            }
        }

        // ---------------------------------------------------------- tray icon with the number on it
        private void SetTrayIcon(int pct)
        {
            Icon fresh = MakeTrayIcon(pct);
            Icon old = trayIcon;
            trayIcon = fresh;
            tray.Icon = fresh;
            if (old != null) { old.Dispose(); }
        }

        private static Icon MakeTrayIcon(int pct)
        {
            int sz = SystemInformation.SmallIconSize.Width;
            if (sz < 16) { sz = 16; }
            using (Bitmap bmp = new Bitmap(sz, sz))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);
                    Color c1;
                    Color c2;
                    if (pct < 0) { c1 = Color.FromArgb(110, 118, 138); c2 = Color.FromArgb(60, 66, 84); }
                    else if (pct > 40) { c1 = Color.FromArgb(30, 190, 220); c2 = Color.FromArgb(8, 110, 150); }
                    else if (pct > 20) { c1 = Color.FromArgb(240, 170, 40); c2 = Color.FromArgb(190, 100, 8); }
                    else { c1 = Color.FromArgb(240, 90, 90); c2 = Color.FromArgb(190, 30, 30); }
                    RectangleF rr = new RectangleF(0f, 0f, sz - 1f, sz - 1f);
                    using (GraphicsPath p = Gfx.Round(rr, sz * 0.22f))
                    using (LinearGradientBrush b = new LinearGradientBrush(rr, c1, c2, LinearGradientMode.Vertical))
                    {
                        g.FillPath(b, p);
                    }
                    string t = (pct < 0) ? "?" : ((pct >= 100) ? "100" : pct.ToString(CultureInfo.InvariantCulture));
                    float fs = (t.Length >= 3) ? sz * 0.40f : ((t.Length == 2) ? sz * 0.56f : sz * 0.66f);
                    using (Font f = new Font("Segoe UI", fs, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString(t, f, Brushes.White, new RectangleF(0f, 0f, sz, sz + 1f), sf);
                    }
                }
                IntPtr h = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(h).Clone(); }
                finally { Win.DestroyIcon(h); }
            }
        }

        // ---------------------------------------------------------- menus
        private ContextMenuStrip NewMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
            m.BackColor = Color.FromArgb(24, 28, 38);
            m.ForeColor = Theme.Text;
            m.Font = new Font("Segoe UI", 9.5f);
            m.ShowImageMargin = false;
            m.ShowCheckMargin = true;
            return m;
        }

        private void BuildTrayMenu()
        {
            trayMenu = NewMenu();
            ToolStripMenuItem open = new ToolStripMenuItem("Open Battery Check");
            open.Click += delegate(object s6, EventArgs e6) { ShowWindow(); };
            ToolStripMenuItem refresh = new ToolStripMenuItem("Refresh now");
            refresh.Click += delegate(object s7, EventArgs e7) { StartScan(); };
            ToolStripMenuItem exit = new ToolStripMenuItem("Exit");
            exit.Click += delegate(object s8, EventArgs e8) { ExitApp(); };
            trayMenu.Items.Add(open);
            trayMenu.Items.Add(refresh);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(exit);
            tray.ContextMenuStrip = trayMenu;
        }

        private void SetInterval(int seconds)
        {
            Settings.IntervalSec = seconds;
            Settings.Save();
            timer.Interval = seconds * 1000;
        }

        private void ShowSettingsMenu()
        {
            if (settingsMenu != null) { settingsMenu.Dispose(); }
            ContextMenuStrip m = NewMenu();
            settingsMenu = m;

            ToolStripMenuItem every = new ToolStripMenuItem("Check every");
            every.DropDown.Renderer = m.Renderer;
            every.DropDown.BackColor = m.BackColor;
            every.DropDown.ForeColor = m.ForeColor;
            int[] secs = new int[] { 30, 60, 300, 600 };
            string[] labels = new string[] { "30 seconds", "1 minute", "5 minutes", "10 minutes" };
            for (int i = 0; i < secs.Length; i++)
            {
                int sec = secs[i];
                ToolStripMenuItem it = new ToolStripMenuItem(labels[i]);
                it.Checked = (Settings.IntervalSec == sec);
                it.Click += delegate(object s9, EventArgs e9) { SetInterval(sec); };
                every.DropDownItems.Add(it);
            }
            m.Items.Add(every);

            ToolStripMenuItem low = new ToolStripMenuItem("Warn me when the battery is low (15%)");
            low.Checked = Settings.LowAlert;
            low.Click += delegate(object s10, EventArgs e10)
            {
                Settings.LowAlert = !Settings.LowAlert;
                Settings.Save();
            };
            m.Items.Add(low);

            ToolStripMenuItem auto = new ToolStripMenuItem("Start with Windows");
            auto.Checked = Settings.GetAutostart();
            auto.Click += delegate(object s11, EventArgs e11) { Settings.SetAutostart(!Settings.GetAutostart()); };
            m.Items.Add(auto);

            m.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem log = new ToolStripMenuItem("Show log...");
            log.Click += delegate(object s12, EventArgs e12)
            {
                using (LogForm lf = new LogForm(Log.Text())) { lf.ShowDialog(this); }
            };
            m.Items.Add(log);

            ToolStripMenuItem hide = new ToolStripMenuItem("Hide to tray");
            hide.Click += delegate(object s13, EventArgs e13) { HideToTray(); };
            m.Items.Add(hide);

            ToolStripMenuItem exit = new ToolStripMenuItem("Exit Battery Check");
            exit.Click += delegate(object s14, EventArgs e14) { ExitApp(); };
            m.Items.Add(exit);

            m.Show(btnMenu, new Point(0, btnMenu.Height));
        }
    }

    // ================================================================== entry point
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            try { Win.SetProcessDPIAware(); }
            catch (Exception) { }

            bool created;
            Mutex mutex = new Mutex(true, "Local\\BatteryCheck.SingleInstance", out created);
            EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\BatteryCheck.Show");
            if (!created)
            {
                showEvent.Set();       // already running: bring that window to the front instead
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                Log.Add("Unhandled error: " + e.Exception.ToString());
            };

            bool hidden = false;
            foreach (string a in args)
            {
                if (string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase)) { hidden = true; }
            }

            MainForm form = new MainForm(hidden, showEvent);
            Application.Run(form);
            GC.KeepAlive(mutex);
        }
    }
}
