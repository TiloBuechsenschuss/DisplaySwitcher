<#
  Monitor3-Umschalten.ps1
  Schaltet den Eingang des AOC Q27G42XE (EDID-ID AOCB437) per DDC/CI um.

  Aufruf:
    .\Monitor3-Umschalten.ps1              # Standard: auf HDMI2 (Switch 2) umschalten
    .\Monitor3-Umschalten.ps1 -Ziel DP     # zurueck auf DisplayPort (nur wenn der Monitor das ueber DDC noch annimmt)
    .\Monitor3-Umschalten.ps1 -Info        # nur aktuellen Eingangswert anzeigen, nichts umschalten

  Voraussetzung: DDC/CI im Monitor-Menue (OSD) eingeschaltet.
#>
param(
    [ValidateSet('HDMI1', 'HDMI2', 'DP')]
    [string]$Ziel = 'HDMI2',
    [switch]$Info,
    [string]$MonitorId = 'AOCB437'
)

# MCCS-Standardwerte fuer VCP-Code 0x60 (Input Source). Falls der Monitor anders reagiert:
# mit -Info den aktuellen Wert auslesen und hier anpassen.
$Eingaenge = @{ DP = 0x0F; HDMI1 = 0x11; HDMI2 = 0x12 }

Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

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

    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint index, ref DISPLAY_DEVICE dd, uint flags);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count, [Out] PHYSICAL_MONITOR[] monitors);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint count, PHYSICAL_MONITOR[] monitors);
    [DllImport("dxva2.dll")] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr hMonitor, byte code, IntPtr type, out uint current, out uint maximum);
    [DllImport("dxva2.dll")] static extern bool SetVCPFeature(IntPtr hMonitor, byte code, uint value);

    // Liefert das HMONITOR, dessen Display-Device-ID die EDID-ID enthaelt (z. B. "AOCB437").
    public static IntPtr Find(string edidId, out string deviceName) {
        IntPtr found = IntPtr.Zero; string name = null;
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr d) {
            MONITORINFOEX mi = new MONITORINFOEX(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFOEX));
            if (!GetMonitorInfo(hMon, ref mi)) return true;
            for (uint i = 0; ; i++) {
                DISPLAY_DEVICE dd = new DISPLAY_DEVICE(); dd.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                if (!EnumDisplayDevices(mi.szDevice, i, ref dd, 1)) break;
                if (dd.DeviceID != null && dd.DeviceID.IndexOf(edidId, StringComparison.OrdinalIgnoreCase) >= 0) {
                    found = hMon; name = mi.szDevice; return false;
                }
            }
            return true;
        }, IntPtr.Zero);
        deviceName = name;
        return found;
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
}
"@

$deviceName = $null
$hMon = [MonDdc]::Find($MonitorId, [ref]$deviceName)
if ($hMon -eq [IntPtr]::Zero) {
    Write-Host "Monitor $MonitorId nicht gefunden. Er ist vermutlich schon auf einem anderen Eingang." -ForegroundColor Yellow
    Write-Host "Zurueck auf DP: Monitor-Taste druecken und Eingang 'DisplayPort' waehlen."
    exit 1
}

try {
    $aktuell = [MonDdc]::Read($hMon, 0x60) -band 0xFF
    $aktuellName = ($Eingaenge.GetEnumerator() | Where-Object Value -eq $aktuell | Select-Object -First 1).Key
    Write-Host ("Gefunden: {0} ({1}), aktueller Eingang: 0x{2:X2} {3}" -f $MonitorId, $deviceName, $aktuell, $aktuellName)

    if ($Info) { exit 0 }

    $wert = $Eingaenge[$Ziel]
    if ($aktuell -eq $wert) { Write-Host "Schon auf $Ziel."; exit 0 }

    [MonDdc]::Write($hMon, 0x60, $wert)
    Write-Host ("Umgeschaltet auf {0} (0x{1:X2})." -f $Ziel, $wert) -ForegroundColor Green
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 2
}
