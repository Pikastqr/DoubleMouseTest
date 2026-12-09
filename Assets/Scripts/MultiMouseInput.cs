using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace DoubleMouse
{
    public struct MouseDeviceState
    {
        public int DeviceId;
        public string Name;
        public bool Connected;
        public float DeltaX;
        public float DeltaY;
        public bool LeftDown;
        public bool RightDown;
        public bool LeftClickedThisFrame;
        public bool RightClickedThisFrame;
        public bool AnyClickedThisFrame => LeftClickedThisFrame || RightClickedThisFrame;
        public float MovedMagnitude;
    }

    public static class MultiMouseInput
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        private const string PluginName = "DoubleMouseMac";

        [DllImport(PluginName)]
        private static extern int dm_check_permission();

        [DllImport(PluginName)]
        private static extern int dm_request_permission();

        [DllImport(PluginName)]
        private static extern int dm_init();

        [DllImport(PluginName)]
        private static extern void dm_shutdown();

        [DllImport(PluginName)]
        private static extern int dm_get_open_status();

        [DllImport(PluginName)]
        private static extern int dm_get_device_count();

        [DllImport(PluginName)]
        private static extern int dm_get_device_info(int index, out int outDeviceId, out int outConnected, byte[] outName, int nameBufSize);

        [DllImport(PluginName)]
        private static extern int dm_poll_device_ex(int deviceId, out double outDx, out double outDy, out int outButtonMask, out int outLeftClicks, out int outRightClicks);
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static int dm_check_permission() => 1;
        private static int dm_request_permission() => 1;
        private static int dm_init() => WindowsRawMouseInput.Initialize() ? 1 : 0;
        private static void dm_shutdown() => WindowsRawMouseInput.Shutdown();
        private static int dm_get_open_status() => WindowsRawMouseInput.GetOpenStatus();
        private static int dm_get_device_count() => WindowsRawMouseInput.GetDeviceCount();

        private static int dm_get_device_info(int index, out int outDeviceId, out int outConnected, out string outName)
        {
            if (WindowsRawMouseInput.GetDeviceInfo(index, out outDeviceId, out bool conn, out outName))
            {
                outConnected = conn ? 1 : 0;
                return 1;
            }
            outConnected = 0;
            return 0;
        }

        private static int dm_poll_device_ex(int deviceId, out double outDx, out double outDy, out int outButtonMask, out int outLeftClicks, out int outRightClicks)
        {
            return WindowsRawMouseInput.PollDevice(deviceId, out outDx, out outDy, out outButtonMask, out outLeftClicks, out outRightClicks) ? 1 : 0;
        }
#else
        private static int dm_check_permission() => 0;
        private static int dm_request_permission() => 0;
        private static int dm_init() => 0;
        private static void dm_shutdown() { }
        private static int dm_get_open_status() => -1;
        private static int dm_get_device_count() => 0;
        private static int dm_get_device_info(int index, out int outDeviceId, out int outConnected, byte[] outName, int nameBufSize)
        {
            outDeviceId = 0;
            outConnected = 0;
            return 0;
        }
        private static int dm_poll_device_ex(int deviceId, out double outDx, out double outDy, out int outButtonMask, out int outLeftClicks, out int outRightClicks)
        {
            outDx = 0;
            outDy = 0;
            outButtonMask = 0;
            outLeftClicks = 0;
            outRightClicks = 0;
            return 0;
        }
#endif

        private static readonly List<MouseDeviceState> s_devices = new List<MouseDeviceState>(16);
#if !(UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN)
        private static readonly byte[] s_nameBuffer = new byte[128];
#endif

        public static bool IsInitialized { get; private set; }
        public static bool HasPermission { get; private set; }
        public static int OpenStatus { get; private set; }
        public static int LeftDeviceId { get; private set; }
        public static int RightDeviceId { get; private set; }

        public static IReadOnlyList<MouseDeviceState> Devices => s_devices;

        public static int ConnectedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < s_devices.Count; i++)
                {
                    if (s_devices[i].Connected) count++;
                }
                return count;
            }
        }

        public static bool Initialize()
        {
            HasPermission = dm_check_permission() != 0;
            bool ok = dm_init() != 0;
            OpenStatus = dm_get_open_status();
            IsInitialized = ok;
            PollAll();
            EnsureDefaultAssignments();
            return ok;
        }

        public static void Shutdown()
        {
            dm_shutdown();
            IsInitialized = false;
            s_devices.Clear();
        }

        public static bool RequestPermission()
        {
            bool granted = dm_request_permission() != 0;
            HasPermission = dm_check_permission() != 0 || granted;
            if (HasPermission && !IsInitialized)
            {
                Initialize();
            }
            return HasPermission;
        }

        public static void PollAll()
        {
            HasPermission = dm_check_permission() != 0;
            s_devices.Clear();

            if (!IsInitialized)
            {
                return;
            }

            int count = dm_get_device_count();
            for (int i = 0; i < count; i++)
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                if (dm_get_device_info(i, out int devId, out int conn, out string devName) == 0)
                {
                    continue;
                }
#else
                if (dm_get_device_info(i, out int devId, out int conn, s_nameBuffer, s_nameBuffer.Length) == 0)
                {
                    continue;
                }

                string devName = DecodeUtf8NullTerminated(s_nameBuffer);
#endif
                bool connected = conn != 0;

                double dx = 0;
                double dy = 0;
                int buttonMask = 0;
                int leftClicks = 0;
                int rightClicks = 0;

                if (connected)
                {
                    dm_poll_device_ex(devId, out dx, out dy, out buttonMask, out leftClicks, out rightClicks);
                }

                float fdx = (float)dx;
                float fdy = (float)dy;
                var state = new MouseDeviceState
                {
                    DeviceId = devId,
                    Name = devName,
                    Connected = connected,
                    DeltaX = fdx,
                    DeltaY = fdy,
                    LeftDown = (buttonMask & 1) != 0,
                    RightDown = (buttonMask & 2) != 0,
                    LeftClickedThisFrame = leftClicks > 0,
                    RightClickedThisFrame = rightClicks > 0,
                    MovedMagnitude = Mathf.Sqrt(fdx * fdx + fdy * fdy)
                };
                s_devices.Add(state);
            }

            EnsureDefaultAssignments();
        }

        public static void AssignLeft(int deviceId)
        {
            if (deviceId <= 0) return;
            if (RightDeviceId == deviceId)
            {
                RightDeviceId = LeftDeviceId;
            }
            LeftDeviceId = deviceId;
        }

        public static void AssignRight(int deviceId)
        {
            if (deviceId <= 0) return;
            if (LeftDeviceId == deviceId)
            {
                LeftDeviceId = RightDeviceId;
            }
            RightDeviceId = deviceId;
        }

        public static void SwapLeftRight()
        {
            int temp = LeftDeviceId;
            LeftDeviceId = RightDeviceId;
            RightDeviceId = temp;
        }

        public static bool TryGetLeftState(out MouseDeviceState state)
        {
            return TryGetDeviceState(LeftDeviceId, out state);
        }

        public static bool TryGetRightState(out MouseDeviceState state)
        {
            return TryGetDeviceState(RightDeviceId, out state);
        }

        public static bool TryGetDeviceState(int deviceId, out MouseDeviceState state)
        {
            if (deviceId > 0)
            {
                for (int i = 0; i < s_devices.Count; i++)
                {
                    if (s_devices[i].DeviceId == deviceId && s_devices[i].Connected)
                    {
                        state = s_devices[i];
                        return true;
                    }
                }
            }
            state = default;
            return false;
        }

        public static string GetDeviceLabel(int deviceId)
        {
            for (int i = 0; i < s_devices.Count; i++)
            {
                if (s_devices[i].DeviceId == deviceId)
                {
                    string status = s_devices[i].Connected ? "" : " (切断)";
                    return $"{s_devices[i].Name} [#{deviceId}]{status}";
                }
            }
            return "未割り当て";
        }

        private static void EnsureDefaultAssignments()
        {
            bool leftValid = IsDeviceConnected(LeftDeviceId);
            bool rightValid = IsDeviceConnected(RightDeviceId);

            if (!leftValid)
            {
                LeftDeviceId = FindFirstConnectedIdExcluding(RightDeviceId);
            }

            if (!rightValid || RightDeviceId == LeftDeviceId)
            {
                int candidate = FindFirstConnectedIdExcluding(LeftDeviceId);
                if (candidate > 0)
                {
                    RightDeviceId = candidate;
                }
                else if (!rightValid)
                {
                    RightDeviceId = 0;
                }
            }
        }

        private static bool IsDeviceConnected(int deviceId)
        {
            if (deviceId <= 0) return false;
            for (int i = 0; i < s_devices.Count; i++)
            {
                if (s_devices[i].DeviceId == deviceId && s_devices[i].Connected)
                {
                    return true;
                }
            }
            return false;
        }

        private static int FindFirstConnectedIdExcluding(int excludedId)
        {
            for (int i = 0; i < s_devices.Count; i++)
            {
                if (s_devices[i].Connected && s_devices[i].DeviceId != excludedId)
                {
                    return s_devices[i].DeviceId;
                }
            }
            return 0;
        }

#if !(UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN)
        private static string DecodeUtf8NullTerminated(byte[] buffer)
        {
            int len = 0;
            while (len < buffer.Length && buffer[len] != 0)
            {
                len++;
            }
            return len == 0 ? "Mouse" : Encoding.UTF8.GetString(buffer, 0, len);
        }
#endif
    }
}
