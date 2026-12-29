using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using InTheHand.Net;
using InTheHand.Net.Bluetooth;
using InTheHand.Net.Sockets;

namespace BluetoothActiveX
{
    [ComVisible(true)]
    [Guid("D3B1F2A0-5E4C-4B8A-9F1D-7A2E6C9B0A11")]
    [InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IBluetoothControl
    {
        [DispId(1)]
        string ScanDevices();

        [DispId(2)]
        bool PairDevice(string address, string pin);

        [DispId(3)]
        string GetPairedDevices();

        [DispId(4)]
        bool RemoveDevice(string address);

        [DispId(5)]
        bool IsBluetoothAvailable();
    }

    [ComVisible(true)]
    [Guid("E4C2A3B1-6F5D-4C9B-8A2E-8B3F7D0C1A22")]
    [ClassInterface(ClassInterfaceType.None)]
    [ProgId("BluetoothActiveX.BluetoothControl")]
    public class BluetoothControl : IBluetoothControl
    {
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

        public string ScanDevices()
        {
            try
            {
                using (var client = new BluetoothClient())
                {
                    // maxDevices, authenticated, remembered, unknown
                    var devices = client.DiscoverDevices(30, true, true, true);
                    var results = new List<string>();

                    foreach (var d in devices)
                    {
                        string name = string.IsNullOrWhiteSpace(d.DeviceName) ? "(Unknown)" : d.DeviceName;
                        results.Add(name + "|" + d.DeviceAddress);
                    }

                    return string.Join(";", results);
                }
            }
            catch (Exception ex)
            {
                return "ERROR:" + ex.Message;
            }
        }

        public bool PairDevice(string address, string pin)
        {
            if (string.IsNullOrWhiteSpace(address))
                return false;

            try
            {
                var addr = BluetoothAddress.Parse(address.Trim());

                if (string.IsNullOrEmpty(pin))
                    return BluetoothSecurity.PairRequest(addr, null);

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
                    // בגרסה 3.5.0 אין מאפיין PairedDevices
                    // משתמשים ב-DiscoverDevices עם authenticated=true + remembered=true
                    var devices = client.DiscoverDevices(255, true, true, false);
                    var results = new List<string>();

                    foreach (var d in devices)
                    {
                        string name = string.IsNullOrWhiteSpace(d.DeviceName) ? "(Unknown)" : d.DeviceName;
                        results.Add(name + "|" + d.DeviceAddress);
                    }

                    return string.Join(";", results);
                }
            }
            catch (Exception ex)
            {
                return "ERROR:" + ex.Message;
            }
        }

        public bool RemoveDevice(string address)
        {
            if (string.IsNullOrWhiteSpace(address))
                return false;

            try
            {
                var addr = BluetoothAddress.Parse(address.Trim());
                return BluetoothSecurity.RemoveDevice(addr);
            }
            catch
            {
                return false;
            }
        }
    }
}
