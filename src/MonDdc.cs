// MonDdc.cs
// Gemeinsame DDC/CI-Hilfsklasse fuer die Skripte (scripts/) und die App (src/DisplaySwitcher).
// Laden aus scripts/:  Add-Type -Path (Join-Path $PSScriptRoot '..\src\MonDdc.cs')
// Muss mit dem C#-5-Compiler von Windows PowerShell 5.1 kompilieren (kein $"...", kein "out var").

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public class MonInfo {
    public int Nr;               // laufende Nummer, 1-basiert
    public IntPtr HMonitor;
    public string DeviceName;    // z. B. \\.\DISPLAY3
    public string DeviceId;      // z. B. \\?\DISPLAY#AOCB437#5&...#{...}
    public string EdidId;        // z. B. AOCB437
    public string DeviceString;  // z. B. Generic PnP Monitor
    public int Left, Top, Width, Height;
    public bool Primary;
}

public static class MonDdc {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MONITORINFOEX {
        public int cbSize; public RECT rcMonitor; public RECT rcWork; public int dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DISPLAY_DEVICE {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct PHYSICAL_MONITOR {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
    }

    public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

    const int MONITORINFOF_PRIMARY = 1;
    const int DISPLAY_DEVICE_ACTIVE = 1;
    const uint EDD_GET_DEVICE_INTERFACE_NAME = 1;

    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint index, ref DISPLAY_DEVICE dd, uint flags);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count, [Out] PHYSICAL_MONITOR[] monitors);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint count, PHYSICAL_MONITOR[] monitors);
    [DllImport("dxva2.dll")] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr hMonitor, byte code, IntPtr type, out uint current, out uint maximum);
    [DllImport("dxva2.dll")] static extern bool SetVCPFeature(IntPtr hMonitor, byte code, uint value);
    [DllImport("dxva2.dll")] static extern bool GetCapabilitiesStringLength(IntPtr hMonitor, out uint length);
    [DllImport("dxva2.dll", CharSet = CharSet.Ansi)] static extern bool CapabilitiesRequestAndCapabilitiesReply(IntPtr hMonitor, StringBuilder caps, uint length);

    // Alle aktiven Monitore in der Reihenfolge von EnumDisplayMonitors.
    public static List<MonInfo> List() {
        List<MonInfo> list = new List<MonInfo>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr d) {
            MONITORINFOEX mi = new MONITORINFOEX(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
            if (!GetMonitorInfo(hMon, ref mi)) return true;

            MonInfo m = new MonInfo();
            m.HMonitor = hMon;
            m.DeviceName = mi.szDevice;
            m.Left = mi.rcMonitor.Left; m.Top = mi.rcMonitor.Top;
            m.Width = mi.rcMonitor.Right - mi.rcMonitor.Left;
            m.Height = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
            m.Primary = (mi.dwFlags & MONITORINFOF_PRIMARY) != 0;

            // Erstes aktives Monitor-Device an diesem Ausgang nehmen (sonst das erste ueberhaupt).
            for (uint i = 0; ; i++) {
                DISPLAY_DEVICE dd = new DISPLAY_DEVICE(); dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                if (!EnumDisplayDevices(mi.szDevice, i, ref dd, EDD_GET_DEVICE_INTERFACE_NAME)) break;
                bool active = (dd.StateFlags & DISPLAY_DEVICE_ACTIVE) != 0;
                if (m.DeviceId == null || active) { m.DeviceId = dd.DeviceID; m.DeviceString = dd.DeviceString; }
                if (active) break;
            }
            m.EdidId = ParseEdidId(m.DeviceId);
            m.Nr = list.Count + 1;
            list.Add(m);
            return true;
        }, IntPtr.Zero);
        return list;
    }

    // "\\?\DISPLAY#AOCB437#..." oder "MONITOR\AOCB437\..." -> "AOCB437"
    public static string ParseEdidId(string deviceId) {
        if (string.IsNullOrEmpty(deviceId)) return null;
        string[] parts = deviceId.Split('#');
        if (parts.Length > 1) return parts[1];
        parts = deviceId.Split('\\');
        if (parts.Length > 1 && parts[0].Equals("MONITOR", StringComparison.OrdinalIgnoreCase)) return parts[1];
        return null;
    }

    // Liefert das HMONITOR, dessen Display-Device-ID die EDID-ID enthaelt (z. B. "AOCB437").
    public static IntPtr Find(string edidId, out string deviceName) {
        foreach (MonInfo m in List()) {
            if (m.DeviceId != null && m.DeviceId.IndexOf(edidId, StringComparison.OrdinalIgnoreCase) >= 0) {
                deviceName = m.DeviceName;
                return m.HMonitor;
            }
        }
        deviceName = null;
        return IntPtr.Zero;
    }

    static PHYSICAL_MONITOR[] Open(IntPtr hMon) {
        uint n;
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMon, out n) || n == 0) throw new Exception("Kein physischer Monitor fuer DDC/CI gefunden.");
        PHYSICAL_MONITOR[] arr = new PHYSICAL_MONITOR[n];
        if (!GetPhysicalMonitorsFromHMONITOR(hMon, n, arr)) throw new Exception("GetPhysicalMonitorsFromHMONITOR fehlgeschlagen.");
        return arr;
    }

    public static uint Read(IntPtr hMon, byte code) {
        PHYSICAL_MONITOR[] arr = Open(hMon);
        try {
            uint cur, max;
            if (!GetVCPFeatureAndVCPFeatureReply(arr[0].hPhysicalMonitor, code, IntPtr.Zero, out cur, out max))
                throw new Exception("VCP lesen fehlgeschlagen. Ist DDC/CI im Monitor-Menue an?");
            return cur;
        } finally { DestroyPhysicalMonitors((uint)arr.Length, arr); }
    }

    public static void Write(IntPtr hMon, byte code, uint value) {
        PHYSICAL_MONITOR[] arr = Open(hMon);
        try {
            if (!SetVCPFeature(arr[0].hPhysicalMonitor, code, value))
                throw new Exception("VCP schreiben fehlgeschlagen. Ist DDC/CI im Monitor-Menue an?");
        } finally { DestroyPhysicalMonitors((uint)arr.Length, arr); }
    }

    // MCCS-Capabilities-String, z. B. "(prot(monitor)type(lcd)...vcp(... 60(0F 11 12) ...))". Dauert ca. 1-2 s.
    public static string Capabilities(IntPtr hMon) {
        PHYSICAL_MONITOR[] arr = Open(hMon);
        try {
            uint len;
            if (!GetCapabilitiesStringLength(arr[0].hPhysicalMonitor, out len) || len == 0)
                throw new Exception("Capabilities-Laenge lesen fehlgeschlagen.");
            StringBuilder sb = new StringBuilder((int)len);
            if (!CapabilitiesRequestAndCapabilitiesReply(arr[0].hPhysicalMonitor, sb, len))
                throw new Exception("Capabilities lesen fehlgeschlagen.");
            return sb.ToString();
        } finally { DestroyPhysicalMonitors((uint)arr.Length, arr); }
    }
}
