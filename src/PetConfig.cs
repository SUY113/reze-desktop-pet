using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace RezeDesktopPet
{
    public class PetSettings
    {
        public bool EnableWaterReminder { get; set; }
        public int WaterIntervalMinutes { get; set; }
        public int DailyWaterGoal { get; set; }

        public bool EnableBreakReminder { get; set; }
        public int BreakIntervalMinutes { get; set; }
        public int AfkRestThresholdMinutes { get; set; }

        public int PetSizePx { get; set; }
        public bool UseFullBodyMode { get; set; }
        public bool EnableAutoRoam { get; set; }
        public bool EnableGravityToTaskbar { get; set; }
        public bool EnableSound { get; set; }

        public double SavedLeft { get; set; }
        public double SavedTop { get; set; }

        // Daily persisted statistics
        public string LastStatsDate { get; set; }
        public int TodayWorkSeconds { get; set; }
        public int TodayWaterCups { get; set; }
        public int TodayBreaksCount { get; set; }

        public PetSettings()
        {
            EnableWaterReminder = true;
            WaterIntervalMinutes = 30;
            DailyWaterGoal = 8;

            EnableBreakReminder = true;
            BreakIntervalMinutes = 45;
            AfkRestThresholdMinutes = 3;

            PetSizePx = 220;
            UseFullBodyMode = true;
            EnableAutoRoam = true;
            EnableGravityToTaskbar = true;
            EnableSound = true;

            SavedLeft = -9999;
            SavedTop = -9999;

            LastStatsDate = DateTime.Now.ToString("yyyy-MM-dd");
            TodayWorkSeconds = 0;
            TodayWaterCups = 0;
            TodayBreaksCount = 0;
        }

        public PetSettings Clone()
        {
            return (PetSettings)this.MemberwiseClone();
        }

        public void EnsureTodayDate()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (LastStatsDate != today)
            {
                LastStatsDate = today;
                TodayWorkSeconds = 0;
                TodayWaterCups = 0;
                TodayBreaksCount = 0;
            }
        }

        public static string GetSettingsPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "pet_settings.json");
        }

        public static PetSettings Load()
        {
            try
            {
                string path = GetSettingsPath();
                if (File.Exists(path))
                {
                    FileInfo fi = new FileInfo(path);
                    // Prevent excessive memory allocation on malformed/oversized local files
                    if (fi.Length > 0 && fi.Length <= 32 * 1024)
                    {
                        string json = File.ReadAllText(path, Encoding.UTF8);
                        // Default constructor keeps TypeResolver == null (safe against polymorphic type injection)
                        JavaScriptSerializer ser = new JavaScriptSerializer { MaxJsonLength = 32768, RecursionLimit = 8 };
                        PetSettings loaded = ser.Deserialize<PetSettings>(json);
                        if (loaded != null)
                        {
                            if (loaded.WaterIntervalMinutes < 1 || loaded.WaterIntervalMinutes > 360) loaded.WaterIntervalMinutes = 30;
                            if (loaded.BreakIntervalMinutes < 1 || loaded.BreakIntervalMinutes > 360) loaded.BreakIntervalMinutes = 45;
                            if (loaded.AfkRestThresholdMinutes < 1 || loaded.AfkRestThresholdMinutes > 60) loaded.AfkRestThresholdMinutes = 3;
                            if (loaded.DailyWaterGoal < 1 || loaded.DailyWaterGoal > 50) loaded.DailyWaterGoal = 8;
                            if (loaded.PetSizePx < 120) loaded.PetSizePx = 120;
                            if (loaded.PetSizePx > 380) loaded.PetSizePx = 380;
                            if (loaded.TodayWorkSeconds < 0 || loaded.TodayWorkSeconds > 86400) loaded.TodayWorkSeconds = 0;
                            if (loaded.TodayWaterCups < 0 || loaded.TodayWaterCups > 100) loaded.TodayWaterCups = 0;
                            if (loaded.TodayBreaksCount < 0 || loaded.TodayBreaksCount > 500) loaded.TodayBreaksCount = 0;
                            loaded.EnsureTodayDate();
                            return loaded;
                        }
                    }
                }
            }
            catch { }

            PetSettings def = new PetSettings();
            def.Save();
            return def;
        }

        public void Save()
        {
            try
            {
                EnsureTodayDate();
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string raw = ser.Serialize(this);
                File.WriteAllText(GetSettingsPath(), FormatJson(raw), Encoding.UTF8);
            }
            catch { }
        }

        private static string FormatJson(string json)
        {
            StringBuilder sb = new StringBuilder();
            bool inQuotes = false;
            int indent = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || json[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                }
                else if (!inQuotes)
                {
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        indent++;
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == '}' || ch == ']')
                    {
                        sb.AppendLine();
                        indent--;
                        sb.Append(new string(' ', Math.Max(0, indent * 2)));
                        sb.Append(ch);
                    }
                    else if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        sb.Append(new string(' ', Math.Max(0, indent * 2)));
                    }
                    else if (ch == ':')
                    {
                        sb.Append(": ");
                    }
                    else
                    {
                        sb.Append(ch);
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }

    public static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_LAYERED = 0x00080000;

        public static double GetSystemIdleSeconds()
        {
            LASTINPUTINFO lii = new LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (!GetLastInputInfo(ref lii)) return 0.0;
            uint elapsedTicks = unchecked((uint)Environment.TickCount - lii.dwTime);
            return elapsedTicks / 1000.0;
        }

        public static void ApplyToolWindowStyle(IntPtr hwnd, bool clickThrough)
        {
            if (hwnd == IntPtr.Zero) return;
            int style = GetWindowLong(hwnd, GWL_EXSTYLE);
            style |= WS_EX_TOOLWINDOW | WS_EX_LAYERED;
            if (clickThrough)
                style |= WS_EX_TRANSPARENT;
            else
                style &= ~WS_EX_TRANSPARENT;
            SetWindowLong(hwnd, GWL_EXSTYLE, style);
        }
    }
}
