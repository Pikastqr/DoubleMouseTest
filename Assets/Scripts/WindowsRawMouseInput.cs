#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace DoubleMouse
{
    internal static class WindowsRawMouseInput
    {
        private sealed class MouseSlot
        {
            public int DeviceId;
            public IntPtr Handle;
            public bool Connected;
            public string Name;
            public double DeltaX;
            public double DeltaY;
            public int ButtonMask;
            public int LeftClicks;
            public int RightClicks;
        }

        private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

        private const int MaxMice = 16;

        private const uint WM_DESTROY = 0x0002;
        private const uint WM_CLOSE = 0x0010;
        private const uint WM_INPUT_DEVICE_CHANGE = 0x00FE;
        private const uint WM_INPUT = 0x00FF;

        private const uint RIM_TYPEMOUSE = 0;
        private const uint RID_INPUT = 0x10000003;
        private const uint RIDI_DEVICENAME = 0x20000007;

        private const uint RIDEV_INPUTSINK = 0x00000100;
        private const uint RIDEV_DEVNOTIFY = 0x00002000;

        private const int GIDC_ARRIVAL = 1;
        private const int GIDC_REMOVAL = 2;

        private const ushort MOUSE_MOVE_ABSOLUTE = 0x0001;
        private const ushort RI_MOUSE_LEFT_BUTTON_DOWN = 0x0001;
        private const ushort RI_MOUSE_LEFT_BUTTON_UP = 0x0002;
        private const ushort RI_MOUSE_RIGHT_BUTTON_DOWN = 0x0004;
        private const ushort RI_MOUSE_RIGHT_BUTTON_UP = 0x0008;

        private static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);
        private static readonly IntPtr HKEY_LOCAL_MACHINE = new IntPtr(unchecked((int)0x80000002));
        private const int KEY_READ = 0x20019;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEXW
        {
            public uint cbSize;
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICELIST
        {
            public IntPtr hDevice;
            public uint dwType;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTHEADER
        {
            public uint dwType;
            public uint dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct RAWMOUSE
        {
            [FieldOffset(0)] public ushort usFlags;
            [FieldOffset(4)] public ushort usButtonFlags;
            [FieldOffset(6)] public ushort usButtonData;
            [FieldOffset(8)] public uint ulRawButtons;
            [FieldOffset(12)] public int lLastX;
            [FieldOffset(16)] public int lLastY;
            [FieldOffset(20)] public uint ulExtraInformation;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandleW(string lpModuleName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool UnregisterClassW(string lpClassName, IntPtr hInstance);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(
            uint dwExStyle,
            string lpClassName,
            string lpWindowName,
            uint dwStyle,
            int x,
            int y,
            int nWidth,
            int nHeight,
            IntPtr hWndParent,
            IntPtr hMenu,
            IntPtr hInstance,
            IntPtr lpParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern void PostQuitMessage(int nExitCode);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessageW(ref MSG lpMsg);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] pRawInputDevices, uint uiNumDevices, uint cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputDeviceList(IntPtr pRawInputDeviceList, ref uint puiNumDevices, uint cbSize);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetRawInputDeviceInfoW(IntPtr hDevice, uint uiCommand, IntPtr pData, ref uint pcbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(IntPtr hRawInput, uint uiCommand, IntPtr pData, ref uint pcbSize, uint cbSizeHeader);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegOpenKeyExW(IntPtr hKey, string lpSubKey, uint ulOptions, int samDesired, out IntPtr phkResult);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegQueryValueExW(IntPtr hKey, string lpValueName, IntPtr lpReserved, out uint lpType, byte[] lpData, ref uint lpcbData);

        [DllImport("advapi32.dll")]
        private static extern int RegCloseKey(IntPtr hKey);

        private static readonly object s_lock = new object();
        private static readonly List<MouseSlot> s_mice = new List<MouseSlot>(MaxMice);
        private static int s_nextDeviceId = 1;

        private static Thread s_thread;
        private static ManualResetEventSlim s_readyEvent;
        private static IntPtr s_hwnd;
        private static int s_openStatus = -1;
        private static bool s_initSuccess;
        private static WndProcDelegate s_wndProcDelegate;

        private static IntPtr s_rawBuffer = IntPtr.Zero;
        private static int s_rawBufferSize = 0;

        public static bool Initialize()
        {
            Shutdown();

            var ready = new ManualResetEventSlim(false);
            lock (s_lock)
            {
                s_readyEvent = ready;
                s_openStatus = -1;
                s_initSuccess = false;
                s_hwnd = IntPtr.Zero;
            }

            var thread = new Thread(MessageLoopMain)
            {
                Name = "DoubleMouseRawInput",
                IsBackground = true
            };

            lock (s_lock)
            {
                s_thread = thread;
            }

            thread.Start(ready);
            ready.Wait(3000);

            bool ok;
            lock (s_lock)
            {
                ok = s_initSuccess;
            }

            if (!ok)
            {
                Shutdown();
                return false;
            }
            return true;
        }

        public static void Shutdown()
        {
            Thread threadToJoin;
            IntPtr hwndToClose;

            lock (s_lock)
            {
                threadToJoin = s_thread;
                hwndToClose = s_hwnd;
                s_thread = null;
            }

            if (hwndToClose != IntPtr.Zero)
            {
                PostMessageW(hwndToClose, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }

            if (threadToJoin != null && threadToJoin.IsAlive)
            {
                threadToJoin.Join(1500);
            }

            lock (s_lock)
            {
                s_mice.Clear();
                s_nextDeviceId = 1;
                s_hwnd = IntPtr.Zero;
                s_initSuccess = false;
                s_readyEvent?.Dispose();
                s_readyEvent = null;
            }
        }

        public static int GetOpenStatus()
        {
            lock (s_lock)
            {
                return s_openStatus;
            }
        }

        public static int GetDeviceCount()
        {
            lock (s_lock)
            {
                return s_mice.Count;
            }
        }

        public static bool GetDeviceInfo(int index, out int deviceId, out bool connected, out string name)
        {
            lock (s_lock)
            {
                if (index < 0 || index >= s_mice.Count)
                {
                    deviceId = 0;
                    connected = false;
                    name = null;
                    return false;
                }
                MouseSlot slot = s_mice[index];
                deviceId = slot.DeviceId;
                connected = slot.Connected;
                name = slot.Name;
                return true;
            }
        }

        public static bool PollDevice(int deviceId, out double dx, out double dy, out int buttonMask, out int leftClicks, out int rightClicks)
        {
            lock (s_lock)
            {
                MouseSlot slot = FindSlotByIdLocked(deviceId);
                if (slot == null || !slot.Connected)
                {
                    dx = 0.0;
                    dy = 0.0;
                    buttonMask = 0;
                    leftClicks = 0;
                    rightClicks = 0;
                    return false;
                }

                dx = slot.DeltaX;
                dy = slot.DeltaY;
                buttonMask = slot.ButtonMask;
                leftClicks = slot.LeftClicks;
                rightClicks = slot.RightClicks;

                slot.DeltaX = 0.0;
                slot.DeltaY = 0.0;
                slot.LeftClicks = 0;
                slot.RightClicks = 0;
                return true;
            }
        }

        private static void MessageLoopMain(object state)
        {
            var ready = (ManualResetEventSlim)state;
            IntPtr hInstance = GetModuleHandleW(null);
            string className = "DoubleMouseRawInput_" + Guid.NewGuid().ToString("N");
            s_wndProcDelegate = WndProc;

            bool classRegistered = false;
            IntPtr hwnd = IntPtr.Zero;

            try
            {
                var wc = new WNDCLASSEXW
                {
                    cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                    lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProcDelegate),
                    hInstance = hInstance,
                    lpszClassName = className
                };

                ushort atom = RegisterClassExW(ref wc);
                if (atom == 0)
                {
                    lock (s_lock)
                    {
                        s_openStatus = Marshal.GetLastWin32Error();
                        s_initSuccess = false;
                    }
                    ready.Set();
                    return;
                }
                classRegistered = true;

                hwnd = CreateWindowExW(
                    0,
                    className,
                    "DoubleMouseRawInputWindow",
                    0,
                    0, 0, 0, 0,
                    HWND_MESSAGE,
                    IntPtr.Zero,
                    hInstance,
                    IntPtr.Zero
                );

                if (hwnd == IntPtr.Zero)
                {
                    lock (s_lock)
                    {
                        s_openStatus = Marshal.GetLastWin32Error();
                        s_initSuccess = false;
                    }
                    ready.Set();
                    return;
                }

                EnumerateInitialMice();

                var rid = new[]
                {
                    new RAWINPUTDEVICE
                    {
                        usUsagePage = 0x01,
                        usUsage = 0x02,
                        dwFlags = RIDEV_INPUTSINK | RIDEV_DEVNOTIFY,
                        hwndTarget = hwnd
                    }
                };

                if (!RegisterRawInputDevices(rid, (uint)rid.Length, (uint)Marshal.SizeOf<RAWINPUTDEVICE>()))
                {
                    int err = Marshal.GetLastWin32Error();
                    DestroyWindow(hwnd);
                    hwnd = IntPtr.Zero;
                    lock (s_lock)
                    {
                        s_openStatus = err;
                        s_initSuccess = false;
                    }
                    ready.Set();
                    return;
                }

                lock (s_lock)
                {
                    s_hwnd = hwnd;
                    s_openStatus = 0;
                    s_initSuccess = true;
                }
                ready.Set();

                while (GetMessageW(out MSG msg, IntPtr.Zero, 0, 0) > 0)
                {
                    TranslateMessage(ref msg);
                    DispatchMessageW(ref msg);
                }
            }
            finally
            {
                FreeRawBuffer();
                if (classRegistered)
                {
                    UnregisterClassW(className, hInstance);
                }
                lock (s_lock)
                {
                    s_hwnd = IntPtr.Zero;
                }
            }
        }

        private static IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case WM_INPUT:
                    HandleRawInput(lParam);
                    return IntPtr.Zero;

                case WM_INPUT_DEVICE_CHANGE:
                    HandleDeviceChange(wParam.ToInt64(), lParam);
                    return IntPtr.Zero;

                case WM_CLOSE:
                    DestroyWindow(hwnd);
                    return IntPtr.Zero;

                case WM_DESTROY:
                    PostQuitMessage(0);
                    return IntPtr.Zero;
            }
            return DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        private static void HandleRawInput(IntPtr lParam)
        {
            uint headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
            uint size = 0;

            if (GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, headerSize) != 0 || size == 0)
            {
                return;
            }

            EnsureRawBuffer((int)size);
            if (GetRawInputData(lParam, RID_INPUT, s_rawBuffer, ref size, headerSize) != size)
            {
                return;
            }

            RAWINPUTHEADER header = Marshal.PtrToStructure<RAWINPUTHEADER>(s_rawBuffer);
            if (header.dwType != RIM_TYPEMOUSE || header.hDevice == IntPtr.Zero)
            {
                return;
            }

            if (size < headerSize + (uint)Marshal.SizeOf<RAWMOUSE>())
            {
                return;
            }

            RAWMOUSE mouse = Marshal.PtrToStructure<RAWMOUSE>(IntPtr.Add(s_rawBuffer, (int)headerSize));

            lock (s_lock)
            {
                MouseSlot slot = EnsureSlotForHandleLocked(header.hDevice);
                if (slot == null || !slot.Connected)
                {
                    return;
                }

                if ((mouse.usFlags & MOUSE_MOVE_ABSOLUTE) == 0)
                {
                    slot.DeltaX += mouse.lLastX;
                    slot.DeltaY += mouse.lLastY;
                }

                ushort bf = mouse.usButtonFlags;
                if ((bf & RI_MOUSE_LEFT_BUTTON_DOWN) != 0)
                {
                    if ((slot.ButtonMask & 1) == 0)
                    {
                        slot.LeftClicks += 1;
                    }
                    slot.ButtonMask |= 1;
                }
                if ((bf & RI_MOUSE_LEFT_BUTTON_UP) != 0)
                {
                    slot.ButtonMask &= ~1;
                }
                if ((bf & RI_MOUSE_RIGHT_BUTTON_DOWN) != 0)
                {
                    if ((slot.ButtonMask & 2) == 0)
                    {
                        slot.RightClicks += 1;
                    }
                    slot.ButtonMask |= 2;
                }
                if ((bf & RI_MOUSE_RIGHT_BUTTON_UP) != 0)
                {
                    slot.ButtonMask &= ~2;
                }
            }
        }

        private static void HandleDeviceChange(long changeType, IntPtr hDevice)
        {
            if (hDevice == IntPtr.Zero) return;

            if (changeType == GIDC_ARRIVAL)
            {
                if (!IsTrackableMouseHandle(hDevice, out string devPath))
                {
                    return;
                }

                lock (s_lock)
                {
                    MouseSlot slot = FindSlotByHandleLocked(hDevice);
                    if (slot != null)
                    {
                        slot.Connected = true;
                        slot.DeltaX = 0.0;
                        slot.DeltaY = 0.0;
                        slot.ButtonMask = 0;
                        slot.LeftClicks = 0;
                        slot.RightClicks = 0;
                    }
                    else if (s_mice.Count < MaxMice)
                    {
                        int id = s_nextDeviceId++;
                        s_mice.Add(new MouseSlot
                        {
                            DeviceId = id,
                            Handle = hDevice,
                            Connected = true,
                            Name = ResolveFriendlyDeviceName(devPath, id)
                        });
                    }
                }
            }
            else if (changeType == GIDC_REMOVAL)
            {
                lock (s_lock)
                {
                    MouseSlot slot = FindSlotByHandleLocked(hDevice);
                    if (slot != null)
                    {
                        slot.Connected = false;
                        slot.ButtonMask = 0;
                    }
                }
            }
        }

        private static void EnumerateInitialMice()
        {
            uint deviceCount = 0;
            uint itemSize = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
            if (GetRawInputDeviceList(IntPtr.Zero, ref deviceCount, itemSize) != 0 || deviceCount == 0)
            {
                return;
            }

            IntPtr listPtr = Marshal.AllocHGlobal((int)(deviceCount * itemSize));
            try
            {
                uint count = GetRawInputDeviceList(listPtr, ref deviceCount, itemSize);
                if (count == uint.MaxValue)
                {
                    return;
                }

                for (int i = 0; i < (int)count; i++)
                {
                    RAWINPUTDEVICELIST item = Marshal.PtrToStructure<RAWINPUTDEVICELIST>(IntPtr.Add(listPtr, i * (int)itemSize));
                    if (item.dwType != RIM_TYPEMOUSE || item.hDevice == IntPtr.Zero)
                    {
                        continue;
                    }
                    if (!IsTrackableMouseHandle(item.hDevice, out string devPath))
                    {
                        continue;
                    }

                    lock (s_lock)
                    {
                        if (FindSlotByHandleLocked(item.hDevice) == null && s_mice.Count < MaxMice)
                        {
                            int id = s_nextDeviceId++;
                            s_mice.Add(new MouseSlot
                            {
                                DeviceId = id,
                                Handle = item.hDevice,
                                Connected = true,
                                Name = ResolveFriendlyDeviceName(devPath, id)
                            });
                        }
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(listPtr);
            }
        }

        private static MouseSlot EnsureSlotForHandleLocked(IntPtr handle)
        {
            MouseSlot slot = FindSlotByHandleLocked(handle);
            if (slot != null)
            {
                return slot;
            }
            if (s_mice.Count >= MaxMice)
            {
                return null;
            }
            string devPath = GetDevicePath(handle);
            if (IsIgnoredDevicePath(devPath))
            {
                return null;
            }

            int id = s_nextDeviceId++;
            slot = new MouseSlot
            {
                DeviceId = id,
                Handle = handle,
                Connected = true,
                Name = ResolveFriendlyDeviceName(devPath, id)
            };
            s_mice.Add(slot);
            return slot;
        }

        private static MouseSlot FindSlotByHandleLocked(IntPtr handle)
        {
            for (int i = 0; i < s_mice.Count; i++)
            {
                if (s_mice[i].Handle == handle)
                {
                    return s_mice[i];
                }
            }
            return null;
        }

        private static MouseSlot FindSlotByIdLocked(int deviceId)
        {
            for (int i = 0; i < s_mice.Count; i++)
            {
                if (s_mice[i].DeviceId == deviceId)
                {
                    return s_mice[i];
                }
            }
            return null;
        }

        private static bool IsTrackableMouseHandle(IntPtr handle, out string devPath)
        {
            devPath = GetDevicePath(handle);
            return !IsIgnoredDevicePath(devPath);
        }

        private static bool IsIgnoredDevicePath(string devPath)
        {
            if (string.IsNullOrEmpty(devPath)) return false;
            return devPath.IndexOf("RDP_MOU", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetDevicePath(IntPtr handle)
        {
            uint charCount = 0;
            GetRawInputDeviceInfoW(handle, RIDI_DEVICENAME, IntPtr.Zero, ref charCount);
            if (charCount == 0 || charCount > 4096)
            {
                return string.Empty;
            }

            int byteSize = (int)(charCount * 2);
            IntPtr buf = Marshal.AllocHGlobal(byteSize);
            try
            {
                uint res = GetRawInputDeviceInfoW(handle, RIDI_DEVICENAME, buf, ref charCount);
                if (res == uint.MaxValue)
                {
                    return string.Empty;
                }
                return Marshal.PtrToStringUni(buf) ?? string.Empty;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        private static string ResolveFriendlyDeviceName(string devPath, int deviceId)
        {
            if (!string.IsNullOrEmpty(devPath))
            {
                string[] parts = devPath.Split('#');
                if (parts.Length >= 3)
                {
                    string bus = parts[0].TrimStart('\\', '?');
                    string dev = parts[1];
                    string inst = parts[2];

                    if (!string.IsNullOrEmpty(bus) && !string.IsNullOrEmpty(dev) && !string.IsNullOrEmpty(inst))
                    {
                        string subKey = $"SYSTEM\\CurrentControlSet\\Enum\\{bus}\\{dev}\\{inst}";
                        string name = ReadRegistryString(subKey, "FriendlyName");
                        if (string.IsNullOrEmpty(name))
                        {
                            name = ReadRegistryString(subKey, "DeviceDesc");
                            if (!string.IsNullOrEmpty(name))
                            {
                                int semi = name.LastIndexOf(';');
                                if (semi >= 0 && semi + 1 < name.Length)
                                {
                                    name = name.Substring(semi + 1).Trim();
                                }
                            }
                        }

                        if (!string.IsNullOrEmpty(name))
                        {
                            string vidPid = ExtractVidPid(dev);
                            if (!string.IsNullOrEmpty(vidPid))
                            {
                                return $"{name} ({vidPid})";
                            }
                            return name;
                        }
                    }

                    string fallbackVidPid = ExtractVidPid(parts[1]);
                    if (!string.IsNullOrEmpty(fallbackVidPid))
                    {
                        return $"Mouse ({fallbackVidPid})";
                    }
                }
            }
            return $"Mouse #{deviceId}";
        }

        private static string ExtractVidPid(string devicePart)
        {
            if (string.IsNullOrEmpty(devicePart)) return string.Empty;
            int vidIdx = devicePart.IndexOf("VID_", StringComparison.OrdinalIgnoreCase);
            if (vidIdx < 0 || vidIdx + 8 > devicePart.Length) return string.Empty;
            int pidIdx = devicePart.IndexOf("PID_", StringComparison.OrdinalIgnoreCase);
            if (pidIdx >= 0 && pidIdx + 8 <= devicePart.Length)
            {
                return $"{devicePart.Substring(vidIdx, 8)}/{devicePart.Substring(pidIdx, 8)}";
            }
            return devicePart.Substring(vidIdx, 8);
        }

        private static string ReadRegistryString(string subKey, string valueName)
        {
            if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, subKey, 0, KEY_READ, out IntPtr hKey) != 0 || hKey == IntPtr.Zero)
            {
                return null;
            }
            try
            {
                uint dataSize = 0;
                if (RegQueryValueExW(hKey, valueName, IntPtr.Zero, out uint regType, null, ref dataSize) != 0 || dataSize == 0 || dataSize > 4096)
                {
                    return null;
                }
                // REG_SZ = 1, REG_EXPAND_SZ = 2
                if (regType != 1 && regType != 2)
                {
                    return null;
                }
                var data = new byte[dataSize];
                if (RegQueryValueExW(hKey, valueName, IntPtr.Zero, out _, data, ref dataSize) != 0)
                {
                    return null;
                }
                return Encoding.Unicode.GetString(data, 0, (int)dataSize).TrimEnd('\0');
            }
            finally
            {
                RegCloseKey(hKey);
            }
        }

        private static void EnsureRawBuffer(int size)
        {
            if (s_rawBufferSize >= size && s_rawBuffer != IntPtr.Zero)
            {
                return;
            }
            FreeRawBuffer();
            s_rawBuffer = Marshal.AllocHGlobal(size);
            s_rawBufferSize = size;
        }

        private static void FreeRawBuffer()
        {
            if (s_rawBuffer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(s_rawBuffer);
                s_rawBuffer = IntPtr.Zero;
                s_rawBufferSize = 0;
            }
        }
    }
}
#endif
