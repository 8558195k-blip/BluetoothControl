using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using InTheHand.Net;
using InTheHand.Net.Bluetooth;
using InTheHand.Net.Sockets;

namespace BluetoothActiveX
{
    // COM interface exposed to the web page via the <object> tag.
    // Every method callable from JavaScript must be listed here with a DispId.
    //
    // Scanning is now asynchronous: StartScan() returns immediately (the page
    // is never blocked), and the caller polls GetScanStatus()/GetScanResults()
    // from JavaScript (e.g. with setInterval) until the scan is done.
    //
    // Device lists are now returned as JSON arrays instead of a "|"/";"
    // delimited string, so device names containing those characters no
    // longer corrupt the output.
    [ComVisible(true)]
    [Guid("D3B1F2A0-5E4C-4B8A-9F1D-7A2E6C9B0A11")]
    [InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IBluetoothControl
    {
        // Starts a scan on a background thread and returns immediately.
        [DispId(1)]
        void StartScan();

        // "idle" | "scanning" | "done" | "error"
        [DispId(2)]
        string GetScanStatus();

        // JSON array of the last completed scan, e.g. [{"name":"...","address":"..."}]
        // Empty array "[]" if no scan has completed yet, or an error message
        // was recorded (check GetScanStatus() first).
        [DispId(3)]
        string GetScanResults();

        // Attempts to pair with a device. pin can be an empty string for Just-Works pairing.
        [DispId(4)]
        bool PairDevice(string address, string pin);

        // Returns the list of already-paired devices as a JSON array, same shape as GetScanResults().
        [DispId(5)]
        string GetPairedDevices();

        // Removes a pairing.
        [DispId(6)]
        bool RemoveDevice(string address);

        // Returns true if a Bluetooth radio is present and powered on.
        [DispId(7)]
        bool IsBluetoothAvailable();
    }

    // The actual COM class. ProgId is what you reference from the <object> tag's classid,
    // Guid below is the CLSID that gets written to the registry on install.
    [ComVisible(true)]
    [Guid("E4C2A3B1-6F5D-4C9B-8A2E-8B3F7D0C1A22")]
    [ClassInterface(ClassInterfaceType.None)]
    [ProgId("BluetoothActiveX.BluetoothControl")]
    public class BluetoothControl : IBluetoothControl
    {
        // Guards the scan state below, since the scan runs on a background
        // thread while JavaScript may poll GetScanStatus()/GetScanResults()
        // from the UI thread at the same time.
        private readonly object _scanLock = new object();
        private string _scanStatus = "idle";
        private string _scanResultsJson = "[]";

        public bool IsBluetoothAvailable()
        {
            try
            {
                using (var client = new BluetoothClient())
                {
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public void StartScan()
        {
            lock (_scanLock)
            {
                if (_scanStatus == "scanning")
                {
                    return; // a scan is already in progress
                }
                _scanStatus = "scanning";
            }

            // Fire-and-forget on a background thread so the calling page
            // (and IE's UI thread) is never blocked.
            Task.Run(() =>
            {
                try
                {
                    using (var client = new BluetoothClient())
                    {
                        // maxDevices=15, authenticated=true, remembered=true, unknown=true
                        var devices = client.DiscoverDevices(15, true, true, true);
                        var json = DevicesToJson(devices);
                        lock (_scanLock)
                        {
                            _scanResultsJson = json;
                            _scanStatus = "done";
                        }
                    }
                }
                catch (Exception ex)
                {
                    lock (_scanLock)
                    {
                        _scanResultsJson = "[]";
                        _scanStatus = "error:" + JsonEscape(ex.Message);
                    }
                }
            });
        }

        public string GetScanStatus()
        {
            lock (_scanLock)
            {
                return _scanStatus;
            }
        }

        public string GetScanResults()
        {
            lock (_scanLock)
            {
                return _scanResultsJson;
            }
        }

        public bool PairDevice(string address, string pin)
        {
            try
            {
                var addr = BluetoothAddress.Parse(address);
                if (string.IsNullOrEmpty(pin))
                {
                    return BluetoothSecurity.PairRequest(addr, null);
                }
                return BluetoothSecurity.PairRequest(addr, pin);
            }
            catch
            {
                return false;
            }
        }

        public string GetPairedDevices()
        {
            try
            {
                using (var client = new BluetoothClient())
                {
                    // authenticated=true, remembered=true, unknown=false (no inquiry for new devices)
                    var devices = client.DiscoverDevices(255, true, true, false);
                    return DevicesToJson(devices);
                }
            }
            catch
            {
                return "[]";
            }
        }

        public bool RemoveDevice(string address)
        {
            try
            {
                var addr = BluetoothAddress.Parse(address);
                return BluetoothSecurity.RemoveDevice(addr);
            }
            catch
            {
                return false;
            }
        }

        // Builds a JSON array string from a device list without any
        // external JSON library, so device names containing quotes,
        // backslashes, "|" or ";" can never corrupt the output.
        private static string DevicesToJson(IEnumerable<BluetoothDeviceInfo> devices)
        {
            var sb = new StringBuilder();
            sb.Append('[');
            bool first = true;
            foreach (var d in devices)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append("{\"name\":\"");
                sb.Append(JsonEscape(d.DeviceName));
                sb.Append("\",\"address\":\"");
                sb.Append(JsonEscape(d.DeviceAddress.ToString()));
                sb.Append("\"}");
            }
            sb.Append(']');
            return sb.ToString();
        }

        private static string JsonEscape(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '\"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
