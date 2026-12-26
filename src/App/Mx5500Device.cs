using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace Mx5500Lcd.App
{
    // The keyboard's three vendor HID collections (short 7-byte, long 20-byte and very long 46-byte reports),
    // which Windows exposes as three separate devices. No driver is needed.
    public class Mx5500Device : IDisposable
    {
        const string HardwareId = "vid&0002046d_pid&b30b";

        class Channel { public FileStream Stream; public byte[] Buffer; public Task<int> Pending; }

        readonly List<Channel> channels = new List<Channel>();

        // Reports that arrived while waiting for a reply to something else, such as "LCD page changed".
        public readonly Queue<byte[]> Unhandled = new Queue<byte[]>();

        // Returns null when the keyboard is not connected.
        public static Mx5500Device Open()
        {
            Mx5500Device device = new Mx5500Device();
            foreach (string path in HidPaths())
            {
                string p = path.ToLowerInvariant();
                if (p.IndexOf(HardwareId) < 0) continue;
                int length = p.IndexOf("&col05#") >= 0 ? 7 : p.IndexOf("&col06#") >= 0 ? 20 : p.IndexOf("&col07#") >= 0 ? 46 : 0;
                if (length == 0) continue;
                SafeFileHandle handle = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
                if (handle.IsInvalid) continue;
                device.channels.Add(new Channel { Stream = new FileStream(handle, FileAccess.ReadWrite, 1, true), Buffer = new byte[length] });
            }
            if (device.channels.Count == 3) return device;
            device.Dispose();
            return null;
        }

        // The first byte is the report id (0x10, 0x11 or 0x12), which selects the collection.
        public void Write(byte[] report)
        {
            foreach (Channel channel in channels)
                if (channel.Buffer.Length == report.Length)
                {
                    channel.Stream.Write(report, 0, report.Length);
                    channel.Stream.Flush();
                    return;
                }
            throw new ArgumentException("No collection takes a report of " + report.Length + " bytes");
        }

        // The next report from the keyboard, or null when none arrives in time.
        public byte[] Read(int timeoutMs)
        {
            Task[] pending = new Task[channels.Count];
            for (int i = 0; i < channels.Count; i++)
            {
                Channel c = channels[i];
                if (c.Pending == null) c.Pending = c.Stream.ReadAsync(c.Buffer, 0, c.Buffer.Length);
                pending[i] = c.Pending;
            }
            int index = Task.WaitAny(pending, timeoutMs);
            if (index < 0) return null;
            Channel done = channels[index];
            int count = done.Pending.Result;
            done.Pending = null;
            byte[] report = new byte[count];
            Array.Copy(done.Buffer, report, count);
            return report;
        }

        // Waits for the keyboard's answer to a register request. Other reports are kept in Unhandled.
        // Returns false on an error answer (sub id 0x8F) or when no answer arrives in time.
        public bool WaitForReply(byte subId, byte register, int timeoutMs)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (true)
            {
                int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                if (left <= 0) return false;
                byte[] report = Read(left);
                if (report == null) return false;
                if (report.Length >= 4 && report[2] == subId && report[3] == register) return true;
                if (report.Length >= 5 && report[2] == 0x8F && report[3] == subId && report[4] == register) return false;
                Unhandled.Enqueue(report);
            }
        }

        // Sends the reports from ScreenUpload.Build. True when the keyboard confirmed the new screen.
        public bool Upload(List<byte[]> reports)
        {
            Write(reports[0]);
            if (!WaitForReply(0x80, 0xA1, 1500)) return false;
            for (int i = 1; i < reports.Count; i++) Write(reports[i]);
            return WaitForReply(0x82, 0xA0, 3000);
        }

        public void Dispose()
        {
            foreach (Channel channel in channels) channel.Stream.Dispose();
            channels.Clear();
        }

        // ---- Windows device enumeration ----

        [StructLayout(LayoutKind.Sequential)]
        struct SP_DEVICE_INTERFACE_DATA { public uint cbSize; public Guid Class; public uint Flags; public IntPtr Reserved; }

        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiGetClassDevs(ref Guid guid, IntPtr enumerator, IntPtr parent, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid guid, uint index, ref SP_DEVICE_INTERFACE_DATA data);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref SP_DEVICE_INTERFACE_DATA data, IntPtr detail, uint size, out uint required, IntPtr info);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        static List<string> HidPaths()
        {
            List<string> paths = new List<string>();
            Guid guid; HidD_GetHidGuid(out guid);
            IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12);   // present devices, by interface
            for (uint i = 0; ; i++)
            {
                SP_DEVICE_INTERFACE_DATA data = new SP_DEVICE_INTERFACE_DATA();
                data.cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA));
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref data)) break;
                uint required;
                SetupDiGetDeviceInterfaceDetailW(set, ref data, IntPtr.Zero, 0, out required, IntPtr.Zero);
                IntPtr buffer = Marshal.AllocHGlobal((int)required);
                Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);   // cbSize of the detail structure
                if (SetupDiGetDeviceInterfaceDetailW(set, ref data, buffer, required, out required, IntPtr.Zero))
                    paths.Add(Marshal.PtrToStringUni(new IntPtr(buffer.ToInt64() + 4)));
                Marshal.FreeHGlobal(buffer);
            }
            SetupDiDestroyDeviceInfoList(set);
            return paths;
        }
    }
}
