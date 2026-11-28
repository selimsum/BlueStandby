using System;
using System.IO;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;

namespace BlueStandby
{
    public class Program
    {
        [DllImport("User32.dll", SetLastError = true)]
        public static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid PowerSettingGuid, int Flags);

        [DllImport("User32.dll", SetLastError = true)]
        public static extern bool UnregisterPowerSettingNotification(IntPtr handle);

        [DllImport("User32.dll", SetLastError = true)]
        public static extern IntPtr RegisterSuspendResumeNotification(IntPtr hRecipient, int Flags);

        [DllImport("User32.dll", SetLastError = true)]
        public static extern bool UnregisterSuspendResumeNotification(IntPtr handle);

        [DllImport("User32.dll", SetLastError = true)]
        public static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("User32.dll")]
        public static extern bool TranslateMessage([In] ref MSG lpMsg);

        [DllImport("User32.dll")]
        public static extern IntPtr DispatchMessage([In] ref MSG lpMsg);

        [DllImport("User32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern ushort RegisterClass([In] ref WNDCLASS lpWndClass);

        [DllImport("User32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern IntPtr CreateWindowEx(
            uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
            int x, int y, int nWidth, int nHeight,
            IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [DllImport("User32.dll", SetLastError = true)]
        public static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("User32.dll")]
        public static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

        [DllImport("User32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("User32.dll")]
        public static extern void PostQuitMessage(int nExitCode);

        [DllImport("User32.dll")]
        public static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

        [DllImport("User32.dll")]
        public static extern int QueryDisplayConfig(
            uint flags,
            ref uint numPathArrayElements,
            [Out] DISPLAYCONFIG_PATH_INFO[] pathArray,
            ref uint numModeInfoArrayElements,
            [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
            IntPtr currentTopologyId);

        [DllImport("Kernel32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("Kernel32.dll")]
        public static extern bool AttachConsole(int dwProcessId);

        // Power Request APIs to prevent Windows Modern Standby from freezing the process mid-disable
        [DllImport("Kernel32.dll", SetLastError = true)]
        public static extern IntPtr PowerCreateRequest(ref REASON_CONTEXT Context);

        [DllImport("Kernel32.dll", SetLastError = true)]
        public static extern bool PowerSetRequest(IntPtr PowerRequest, int RequestType);

        [DllImport("Kernel32.dll", SetLastError = true)]
        public static extern bool PowerClearRequest(IntPtr PowerRequest, int RequestType);

        [DllImport("Kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("Kernel32.dll")]
        public static extern uint GetFileType(IntPtr hFile);

        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);
        private static bool IsValidHandle(IntPtr h)
        {
            return h != IntPtr.Zero && h != INVALID_HANDLE_VALUE;
        }

        public const uint POWER_REQUEST_CONTEXT_VERSION = 0;
        public const uint POWER_REQUEST_CONTEXT_SIMPLE_STRING = 0x00000001;
        public const int PowerRequestSystemRequired = 1;
        public const int PowerRequestExecutionRequired = 3;
        public const int SM_CMONITORS = 80;
        public const int DEVICE_NOTIFY_WINDOW_HANDLE = 0x00000000;
        private const int ATTACH_PARENT_PROCESS = -1;
        public const uint FILE_TYPE_DISK = 1;
        public const uint FILE_TYPE_PIPE = 3;
        public const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;
        public const int ERROR_SUCCESS = 0;
        public const int ERROR_INSUFFICIENT_BUFFER = 122;
        public const uint DISPLAYCONFIG_PATH_ACTIVE = 0x00000001;
        public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS = 6;
        public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED = 11;
        public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED = 13;
        public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_VIRTUAL = 17;
        public const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL = 0x80000000;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct REASON_CONTEXT
        {
            public uint Version;
            public uint Flags;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string SimpleReasonString;
        }

        public delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public struct WNDCLASS
        {
            public uint style;
            [MarshalAs(UnmanagedType.FunctionPtr)]
            public WndProcDelegate lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_RATIONAL
        {
            public uint Numerator;
            public uint Denominator;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_SOURCE_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_TARGET_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint outputTechnology;
            public uint rotation;
            public uint scaling;
            public DISPLAYCONFIG_RATIONAL refreshRate;
            public uint scanLineOrdering;
            [MarshalAs(UnmanagedType.Bool)]
            public bool targetAvailable;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DISPLAYCONFIG_PATH_INFO
        {
            public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
            public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
            public uint flags;
        }

        [StructLayout(LayoutKind.Explicit, Size = 64)]
        public struct DISPLAYCONFIG_MODE_INFO
        {
            [FieldOffset(0)]
            public uint infoType;
            [FieldOffset(4)]
            public uint id;
            [FieldOffset(8)]
            public LUID adapterId;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct POWERBROADCAST_SETTING
        {
            public Guid PowerSetting;
            public int DataLength;
            public byte Data;
        }

        // Official Windows GUIDs from winnt.h
        public static Guid GUID_LIDSWITCH_STATE_CHANGE = new Guid("BA3E0F4D-B817-4094-A2D1-D56379E6A0F3");
        public static Guid GUID_CONSOLE_DISPLAY_STATE = new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");

        public const uint WM_DESTROY            = 0x0002;
        public const int WM_POWERBROADCAST      = 0x0218;
        public const int PBT_POWERSETTINGCHANGE = 0x8013;
        public const int PBT_APMSUSPEND         = 0x0004;
        public const int PBT_APMRESUMESUSPEND   = 0x0007;
        public const int PBT_APMRESUMEAUTOMATIC = 0x0012;

        private static bool IsInternalOrVirtualOutput(uint outputTechnology)
        {
            return outputTechnology == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS
                || outputTechnology == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED
                || outputTechnology == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED
                || outputTechnology == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_VIRTUAL
                || outputTechnology == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL;
        }

        public static bool HasExternalMonitor()
        {
            try
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    uint pathCount, modeCount;
                    int err = GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out pathCount, out modeCount);
                    if (err != ERROR_SUCCESS)
                    {
                        break;
                    }

                    if (pathCount == 0)
                    {
                        return false;
                    }

                    DISPLAYCONFIG_PATH_INFO[] paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
                    DISPLAYCONFIG_MODE_INFO[] modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
                    err = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
                    if (err == ERROR_INSUFFICIENT_BUFFER)
                    {
                        continue;
                    }
                    if (err != ERROR_SUCCESS)
                    {
                        break;
                    }

                    for (int i = 0; i < pathCount && i < paths.Length; i++)
                    {
                        if ((paths[i].flags & DISPLAYCONFIG_PATH_ACTIVE) != 0 && paths[i].targetInfo.targetAvailable)
                        {
                            if (!IsInternalOrVirtualOutput(paths[i].targetInfo.outputTechnology))
                            {
                                return true;
                            }
                        }
                    }

                    return false;
                }
            }
            catch { }

            return GetSystemMetrics(SM_CMONITORS) > 1;
        }

        // Configuration options (set via command-line flags)
        public static bool OptSleepOnly = false;
        public static bool OptClamshell = false;
        public static bool OptNoRestore = false;
        public static int OptWakeDelayMs = 0;
        public static bool OptNoLog = false;
        public static string LogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bluestandby.log");

        private const long MaxLogBytes = 100 * 1024; // 100 KB
        private const long TargetTrimBytes = 50 * 1024; // Trim down to ~50 KB when limit is exceeded
        private static readonly object logLock = new object();

        private static void TrimLogFile()
        {
            try
            {
                using (FileStream fs = new FileStream(LogPath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
                {
                    long length = fs.Length;
                    if (length <= MaxLogBytes) return;

                    long bytesToSkip = length - TargetTrimBytes;
                    fs.Seek(bytesToSkip, SeekOrigin.Begin);

                    // Scan forward to next newline to avoid cutting off a log entry midway
                    int b;
                    while ((b = fs.ReadByte()) != -1)
                    {
                        if (b == '\n') break;
                    }

                    long startPos = fs.Position;
                    int remaining = (int)(length - startPos);
                    byte[] buffer = new byte[remaining];
                    int readTotal = 0;
                    while (readTotal < remaining)
                    {
                        int r = fs.Read(buffer, readTotal, remaining - readTotal);
                        if (r <= 0) break;
                        readTotal += r;
                    }

                    fs.Seek(0, SeekOrigin.Begin);
                    fs.Write(buffer, 0, readTotal);
                    fs.SetLength(readTotal);
                }
            }
            catch { }
        }

        public static void Log(string message)
        {
            if (OptNoLog) return;

            lock (logLock)
            {
                try
                {
                    string logDir = Path.GetDirectoryName(LogPath);
                    if (!string.IsNullOrEmpty(logDir) && !Directory.Exists(logDir))
                    {
                        Directory.CreateDirectory(logDir);
                    }

                    FileInfo fi = new FileInfo(LogPath);
                    if (fi.Exists && fi.Length > MaxLogBytes)
                    {
                        TrimLogFile();
                    }

                    string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss.fff}] {1}{2}", DateTime.Now, message, Environment.NewLine);
                    File.AppendAllText(LogPath, line);
                }
                catch { }
            }
        }

        // Cached WinRT Reflection & Radio State
        private static readonly object radioLock = new object();
        private static Type radioType;
        private static Type radioStateType;
        private static Type radioAccessStatusType;
        private static MethodInfo reqAccessMethod;
        private static MethodInfo getRadiosMethod;
        private static MethodInfo asTaskReqAccess;
        private static MethodInfo asTaskGetRadios;
        private static MethodInfo asTaskSetState;
        private static PropertyInfo kindProperty;
        private static PropertyInfo stateProperty;
        private static PropertyInfo nameProperty;
        private static MethodInfo setStateMethod;
        private static object radioStateOn;
        private static object radioStateOff;
        private static List<object> cachedBtRadios = new List<object>();
        private static bool isInitialized = false;
        private static IntPtr powerRequestHandle = IntPtr.Zero;

        private static string GetRootErrorMessage(Exception ex)
        {
            if (ex == null) return string.Empty;

            while (ex is TargetInvocationException && ex.InnerException != null)
            {
                ex = ex.InnerException;
            }

            AggregateException agg = ex as AggregateException;
            if (agg != null)
            {
                AggregateException flat = agg.Flatten();
                if (flat.InnerExceptions.Count > 0)
                {
                    return flat.InnerExceptions[0].Message;
                }
            }

            return ex.InnerException != null ? ex.InnerException.Message : ex.Message;
        }

        private static void InitWinRT()
        {
            if (isInitialized) return;

            Assembly runtimeAssembly = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            Type extType = runtimeAssembly.GetType("System.WindowsRuntimeSystemExtensions");
            MethodInfo asTaskGeneric = null;

            foreach (MethodInfo m in extType.GetMethods())
            {
                if (m.Name == "AsTask"
                    && m.IsGenericMethodDefinition
                    && m.GetGenericArguments().Length == 1
                    && m.GetParameters().Length == 1
                    && m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1")
                {
                    asTaskGeneric = m;
                    break;
                }
            }

            if (asTaskGeneric == null)
            {
                throw new InvalidOperationException("Failed to locate AsTask<T>(IAsyncOperation<T>) method on WindowsRuntimeSystemExtensions.");
            }

            radioType = Type.GetType("Windows.Devices.Radios.Radio, Windows, ContentType=WindowsRuntime");
            radioStateType = Type.GetType("Windows.Devices.Radios.RadioState, Windows, ContentType=WindowsRuntime");
            radioAccessStatusType = Type.GetType("Windows.Devices.Radios.RadioAccessStatus, Windows, ContentType=WindowsRuntime");

            if (radioType == null || radioStateType == null || radioAccessStatusType == null)
            {
                throw new InvalidOperationException("Failed to resolve WinRT Windows.Devices.Radios types.");
            }

            reqAccessMethod = radioType.GetMethod("RequestAccessAsync", Type.EmptyTypes);
            getRadiosMethod = radioType.GetMethod("GetRadiosAsync", Type.EmptyTypes);
            Type radiosListType = getRadiosMethod.ReturnType.GetGenericArguments()[0];

            asTaskReqAccess = asTaskGeneric.MakeGenericMethod(radioAccessStatusType);
            asTaskGetRadios = asTaskGeneric.MakeGenericMethod(radiosListType);
            asTaskSetState = asTaskGeneric.MakeGenericMethod(radioAccessStatusType);

            // Windows.Devices.Radios.RadioState: Unknown = 0, On = 1, Off = 2, Disabled = 3
            radioStateOn = Enum.ToObject(radioStateType, 1);
            radioStateOff = Enum.ToObject(radioStateType, 2);

            try
            {
                REASON_CONTEXT ctx = new REASON_CONTEXT
                {
                    Version = POWER_REQUEST_CONTEXT_VERSION,
                    Flags = POWER_REQUEST_CONTEXT_SIMPLE_STRING,
                    SimpleReasonString = "BlueStandby disabling Bluetooth before standby"
                };
                IntPtr handle = PowerCreateRequest(ref ctx);
                if (IsValidHandle(handle))
                {
                    powerRequestHandle = handle;
                }
                else
                {
                    powerRequestHandle = IntPtr.Zero;
                    Log("Warning: PowerCreateRequest failed with error code: " + Marshal.GetLastWin32Error());
                }
            }
            catch (Exception ex)
            {
                powerRequestHandle = IntPtr.Zero;
                Log("Warning: PowerCreateRequest exception: " + ex.Message);
            }

            isInitialized = true;
        }

        private static bool AwaitWinRT(object asyncOp, MethodInfo closedAsTask, int timeoutMs, out object result)
        {
            result = null;
            if (asyncOp == null) return false;

            object task = closedAsTask.Invoke(null, new object[] { asyncOp });
            Type taskType = task.GetType();
            MethodInfo waitMethod = taskType.GetMethod("Wait", new Type[] { typeof(int) });
            bool completed = (bool)waitMethod.Invoke(task, new object[] { timeoutMs });
            if (!completed)
            {
                Log(string.Format("WinRT operation timed out ({0} ms).", timeoutMs));
                return false;
            }

            result = taskType.GetProperty("Result").GetValue(task, null);
            return true;
        }

        private static List<object> GetBluetoothRadios(bool forceRefresh)
        {
            InitWinRT();

            if (!forceRefresh && cachedBtRadios.Count > 0)
            {
                return cachedBtRadios;
            }

            cachedBtRadios.Clear();

            object accessResult;
            object reqOp = reqAccessMethod.Invoke(null, null);
            if (!AwaitWinRT(reqOp, asTaskReqAccess, 2000, out accessResult))
            {
                return cachedBtRadios;
            }

            // RadioAccessStatus.Allowed == 1
            if (Convert.ToInt32(accessResult) != 1)
            {
                Log("Bluetooth radio access denied: " + accessResult);
                return cachedBtRadios;
            }

            object radiosObj;
            object getOp = getRadiosMethod.Invoke(null, null);
            if (!AwaitWinRT(getOp, asTaskGetRadios, 2000, out radiosObj) || radiosObj == null)
            {
                return cachedBtRadios;
            }

            IEnumerable radios = (IEnumerable)radiosObj;
            foreach (object radio in radios)
            {
                if (kindProperty == null)
                {
                    Type rt = radio.GetType();
                    kindProperty = rt.GetProperty("Kind");
                    stateProperty = rt.GetProperty("State");
                    nameProperty = rt.GetProperty("Name");
                    setStateMethod = rt.GetMethod("SetStateAsync", new Type[] { radioStateType });
                }

                object kind = kindProperty.GetValue(radio, null);
                if (kind != null && kind.ToString() == "Bluetooth")
                {
                    cachedBtRadios.Add(radio);
                }
            }

            return cachedBtRadios;
        }

        private static string GetRadioName(object btRadio)
        {
            try
            {
                if (nameProperty != null && btRadio != null)
                {
                    object val = nameProperty.GetValue(btRadio, null);
                    if (val != null) return val.ToString();
                }
            }
            catch { }
            return string.Empty;
        }

        private static int GetRadioStateRaw(object btRadio)
        {
            object state = stateProperty.GetValue(btRadio, null);
            return Convert.ToInt32(state);
        }

        private static bool SetRadioStateCore(object btRadio, bool enable)
        {
            object targetState = enable ? radioStateOn : radioStateOff;
            object setOp = setStateMethod.Invoke(btRadio, new object[] { targetState });
            object result;
            if (!AwaitWinRT(setOp, asTaskSetState, 2500, out result))
            {
                return false;
            }

            // RadioAccessStatus.Allowed == 1
            bool allowed = Convert.ToInt32(result) == 1;
            string radioName = GetRadioName(btRadio);
            if (!string.IsNullOrEmpty(radioName))
            {
                Log(string.Format("Bluetooth radio '{0}' state set to {1} (Result: {2})", radioName, enable ? "ON" : "OFF", result));
            }
            else
            {
                Log(string.Format("Bluetooth radio state set to {0} (Result: {1})", enable ? "ON" : "OFF", result));
            }
            return allowed;
        }

        private static bool EnableRadiosForRestore(List<string> targetNames, bool restoreAll, bool forceRefreshRadio)
        {
            try
            {
                List<object> radios = GetBluetoothRadios(forceRefreshRadio);
                if (radios.Count == 0)
                {
                    Log("Restore: Bluetooth radio not found.");
                    return false;
                }

                bool anyAttempted = false;
                bool allSucceeded = true;

                foreach (object radio in radios)
                {
                    string name = GetRadioName(radio);
                    if (!restoreAll && targetNames != null && targetNames.Count > 0)
                    {
                        if (!targetNames.Contains(name))
                        {
                            continue;
                        }
                    }

                    anyAttempted = true;
                    bool ok = false;
                    try
                    {
                        ok = SetRadioStateCore(radio, true);
                    }
                    catch (Exception ex)
                    {
                        Log("Restore error: " + GetRootErrorMessage(ex));
                        ok = false;
                    }

                    if (!ok)
                    {
                        allSucceeded = false;
                    }
                }

                // Fallback: if radio name changed across wake, enable all Bluetooth radios
                if (!anyAttempted && radios.Count > 0)
                {
                    allSucceeded = true;
                    foreach (object radio in radios)
                    {
                        anyAttempted = true;
                        try
                        {
                            if (!SetRadioStateCore(radio, true))
                            {
                                allSucceeded = false;
                            }
                        }
                        catch (Exception ex)
                        {
                            Log("Restore fallback error: " + GetRootErrorMessage(ex));
                            allSucceeded = false;
                        }
                    }
                }

                return anyAttempted && allSucceeded;
            }
            catch (Exception ex)
            {
                Log("EnableRadiosForRestore error: " + GetRootErrorMessage(ex));
                return false;
            }
        }

        private static void AcquirePowerHold()
        {
            if (IsValidHandle(powerRequestHandle))
            {
                try
                {
                    PowerSetRequest(powerRequestHandle, PowerRequestExecutionRequired);
                    PowerSetRequest(powerRequestHandle, PowerRequestSystemRequired);
                }
                catch { }
            }
        }

        private static void ReleasePowerHold()
        {
            if (IsValidHandle(powerRequestHandle))
            {
                try
                {
                    PowerClearRequest(powerRequestHandle, PowerRequestSystemRequired);
                    PowerClearRequest(powerRequestHandle, PowerRequestExecutionRequired);
                }
                catch { }
            }
        }

        // Rule: Only re-enable Bluetooth on wake if it was ON before sleep
        private static readonly object stateLock = new object();
        private static bool wasBluetoothOnBeforeSleep = false;
        private static bool isCurrentlySleeping = false;
        private static bool pendingWakeRestore = false;
        private static int wakeGeneration = 0;
        private static List<string> radiosToRestore = new List<string>();
        private static bool restoreAllRadiosFallback = false;
        // -1 = Unknown, 0 = Lid Closed, 1 = Lid Open
        private static int currentLidState = -1;
        private static bool initialLidNotificationReceived = false;
        // -1 = Unknown, 0 = Off, 1 = On, 2 = Dimmed
        private static int currentDisplayState = -1;
        private static bool initialDisplayNotificationReceived = false;

        private static bool IsWakeCanceled(int generation)
        {
            lock (stateLock)
            {
                return generation != wakeGeneration;
            }
        }

        private static bool SleepWithCancellation(int totalMs, int generation)
        {
            int remaining = totalMs;
            while (remaining > 0)
            {
                if (IsWakeCanceled(generation)) return false;
                int slice = remaining > 100 ? 100 : remaining;
                Thread.Sleep(slice);
                remaining -= slice;
            }
            return !IsWakeCanceled(generation);
        }

        private static void HandleSleepTrigger(string triggerName)
        {
            bool cancelingPendingWake = false;
            lock (stateLock)
            {
                if (isCurrentlySleeping && !pendingWakeRestore) return;

                if (pendingWakeRestore)
                {
                    cancelingPendingWake = true;
                    wakeGeneration++;
                    pendingWakeRestore = false;
                    isCurrentlySleeping = true;
                    Log(string.Format("[{0}] Sleep detected during pending wake restore; canceling pending restore and preserving ON state.", triggerName));
                }
            }

            AcquirePowerHold();
            try
            {
                lock (radioLock)
                {
                    List<object> btRadios = new List<object>();
                    try
                    {
                        btRadios = GetBluetoothRadios(false);
                    }
                    catch (Exception ex)
                    {
                        Log(string.Format("[{0}] Error querying radios: {1}", triggerName, GetRootErrorMessage(ex)));
                    }

                    bool needsRefresh = (btRadios.Count == 0);
                    if (!needsRefresh)
                    {
                        foreach (object r in btRadios)
                        {
                            try
                            {
                                int st = GetRadioStateRaw(r);
                                // RadioState.Unknown (0) or Disabled (3) may indicate a stale proxy
                                if (st == 0 || st == 3)
                                {
                                    needsRefresh = true;
                                    break;
                                }
                            }
                            catch
                            {
                                needsRefresh = true;
                                break;
                            }
                        }
                    }

                    if (needsRefresh)
                    {
                        try
                        {
                            btRadios = GetBluetoothRadios(true);
                        }
                        catch (Exception ex)
                        {
                            Log(string.Format("[{0}] Error refreshing radios: {1}", triggerName, GetRootErrorMessage(ex)));
                            btRadios = new List<object>();
                        }
                    }

                    bool anyValidState = false;
                    List<object> onRadios = new List<object>();

                    foreach (object r in btRadios)
                    {
                        try
                        {
                            int st = GetRadioStateRaw(r);
                            // RadioState: On = 1, Off = 2, Disabled = 3
                            if (st == 1 || st == 2 || st == 3)
                            {
                                anyValidState = true;
                            }
                            if (st == 1)
                            {
                                onRadios.Add(r);
                            }
                        }
                        catch { }
                    }

                    if (!anyValidState)
                    {
                        Log(string.Format("[{0}] Detected. Current Bluetooth state: UNKNOWN (unable to query radio).", triggerName));
                        return;
                    }

                    bool currentBt = (onRadios.Count > 0);
                    Log(string.Format("[{0}] Detected. Current Bluetooth state: {1}", triggerName, currentBt ? "ON" : "OFF"));

                    if (currentBt)
                    {
                        List<string> disabledNames = new List<string>();
                        bool anyUnnamed = false;
                        int disabledCount = 0;

                        foreach (object r in onRadios)
                        {
                            bool ok = false;
                            string rName = GetRadioName(r);
                            try
                            {
                                ok = SetRadioStateCore(r, false);
                            }
                            catch (Exception ex)
                            {
                                Log(string.Format("[{0}] Disable error: {1}", triggerName, GetRootErrorMessage(ex)));
                                ok = false;
                            }

                            if (ok)
                            {
                                disabledCount++;
                                if (string.IsNullOrEmpty(rName))
                                {
                                    anyUnnamed = true;
                                }
                                else if (!disabledNames.Contains(rName))
                                {
                                    disabledNames.Add(rName);
                                }
                            }
                        }

                        // If any cached radio failed, refresh once and turn off any remaining ON radios
                        if (disabledCount < onRadios.Count)
                        {
                            try
                            {
                                List<object> refreshed = GetBluetoothRadios(true);
                                foreach (object r in refreshed)
                                {
                                    try
                                    {
                                        if (GetRadioStateRaw(r) == 1)
                                        {
                                            string rName = GetRadioName(r);
                                            if (SetRadioStateCore(r, false))
                                            {
                                                disabledCount++;
                                                if (string.IsNullOrEmpty(rName))
                                                {
                                                    anyUnnamed = true;
                                                }
                                                else if (!disabledNames.Contains(rName))
                                                {
                                                    disabledNames.Add(rName);
                                                }
                                            }
                                        }
                                    }
                                    catch { }
                                }
                            }
                            catch { }
                        }

                        if (disabledCount > 0)
                        {
                            lock (stateLock)
                            {
                                if (!cancelingPendingWake)
                                {
                                    radiosToRestore.Clear();
                                    restoreAllRadiosFallback = false;
                                }
                                wasBluetoothOnBeforeSleep = true;
                                isCurrentlySleeping = true;
                                if (anyUnnamed)
                                {
                                    restoreAllRadiosFallback = true;
                                }
                                foreach (string n in disabledNames)
                                {
                                    if (!radiosToRestore.Contains(n))
                                    {
                                        radiosToRestore.Add(n);
                                    }
                                }
                            }
                            Log(string.Format("[{0}] Bluetooth turned OFF. (Will be restored on wake)", triggerName));
                        }
                        else
                        {
                            lock (stateLock)
                            {
                                if (!cancelingPendingWake)
                                {
                                    wasBluetoothOnBeforeSleep = false;
                                }
                            }
                            Log(string.Format("[{0}] Failed to turn off Bluetooth!", triggerName));
                        }
                    }
                    else
                    {
                        lock (stateLock)
                        {
                            if (!cancelingPendingWake)
                            {
                                wasBluetoothOnBeforeSleep = false;
                                radiosToRestore.Clear();
                                restoreAllRadiosFallback = false;
                            }
                            isCurrentlySleeping = true;
                        }
                        Log(string.Format("[{0}] Bluetooth was already OFF, state unchanged.", triggerName));
                    }
                }
            }
            finally
            {
                ReleasePowerHold();
            }
        }

        private static void ExecuteWakeRestore(string triggerName, int generation, List<string> targetNames, bool restoreAll)
        {
            try
            {
                if (OptWakeDelayMs > 0)
                {
                    Log(string.Format("[{0}] Waiting {1} ms before restoring Bluetooth...", triggerName, OptWakeDelayMs));
                    if (!SleepWithCancellation(OptWakeDelayMs, generation))
                    {
                        Log(string.Format("[{0}] Pending wake restoration canceled before execution.", triggerName));
                        return;
                    }
                }

                bool enabled = false;
                lock (radioLock)
                {
                    if (IsWakeCanceled(generation)) return;

                    enabled = EnableRadiosForRestore(targetNames, restoreAll, false);
                    if (!enabled)
                    {
                        // Bluetooth controller may take a moment to re-enumerate after wake
                        for (int attempt = 1; attempt <= 3 && !enabled; attempt++)
                        {
                            if (!SleepWithCancellation(400, generation))
                            {
                                Log(string.Format("[{0}] Pending wake restoration canceled during retry.", triggerName));
                                return;
                            }
                            Log(string.Format("[{0}] Retrying Bluetooth enable ({1}/3)...", triggerName, attempt));
                            enabled = EnableRadiosForRestore(targetNames, restoreAll, true);
                        }
                    }
                }

                lock (stateLock)
                {
                    if (generation != wakeGeneration) return;
                    pendingWakeRestore = false;
                    isCurrentlySleeping = false;
                    wasBluetoothOnBeforeSleep = false;
                    radiosToRestore.Clear();
                    restoreAllRadiosFallback = false;
                }

                if (enabled)
                {
                    Log(string.Format("[{0}] Bluetooth restored to ON.", triggerName));
                }
                else
                {
                    Log(string.Format("[{0}] WARNING: Failed to enable Bluetooth after retries!", triggerName));
                }
            }
            catch (Exception ex)
            {
                Log(string.Format("[{0}] Wake restore exception: {1}", triggerName, GetRootErrorMessage(ex)));
                lock (stateLock)
                {
                    if (generation == wakeGeneration)
                    {
                        pendingWakeRestore = false;
                    }
                }
            }
        }

        private static void HandleWakeTrigger(string triggerName)
        {
            List<string> targetNames = null;
            bool restoreAll = false;
            int myGen = 0;

            lock (stateLock)
            {
                if (!isCurrentlySleeping || pendingWakeRestore) return;

                Log(string.Format("[{0}] Detected. Bluetooth state before sleep: {1}", triggerName, wasBluetoothOnBeforeSleep ? "ON" : "OFF"));

                if (OptNoRestore)
                {
                    Log(string.Format("[{0}] Wake restoration disabled by --no-restore flag. Bluetooth remains OFF.", triggerName));
                    wasBluetoothOnBeforeSleep = false;
                    isCurrentlySleeping = false;
                    radiosToRestore.Clear();
                    restoreAllRadiosFallback = false;
                    return;
                }

                if (!wasBluetoothOnBeforeSleep)
                {
                    Log(string.Format("[{0}] Bluetooth was OFF before sleep; keeping it OFF.", triggerName));
                    isCurrentlySleeping = false;
                    return;
                }

                pendingWakeRestore = true;
                myGen = ++wakeGeneration;
                targetNames = new List<string>(radiosToRestore);
                restoreAll = restoreAllRadiosFallback || targetNames.Count == 0;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                ExecuteWakeRestore(triggerName, myGen, targetNames, restoreAll);
            });
        }

        private static WndProcDelegate staticWndProc;
        private static GCHandle procHandle;

        private static IntPtr CustomWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (msg == WM_DESTROY)
                {
                    PostQuitMessage(0);
                    return IntPtr.Zero;
                }

                if (msg == WM_POWERBROADCAST)
                {
                    long wp = wParam.ToInt64();
                    if (wp == PBT_POWERSETTINGCHANGE && lParam != IntPtr.Zero)
                    {
                        POWERBROADCAST_SETTING setting = (POWERBROADCAST_SETTING)Marshal.PtrToStructure(lParam, typeof(POWERBROADCAST_SETTING));
                        int settingValue = (setting.DataLength >= 4) ? Marshal.ReadInt32(lParam, 20) : setting.Data;

                        if (setting.PowerSetting == GUID_LIDSWITCH_STATE_CHANGE)
                        {
                            currentLidState = settingValue;

                            // Windows sends current state immediately upon registration; record it without triggering actions
                            if (!initialLidNotificationReceived)
                            {
                                initialLidNotificationReceived = true;
                                return DefWindowProc(hWnd, msg, wParam, lParam);
                            }

                            // If user explicitly configured sleep-only mode, ignore lid switch events
                            if (OptSleepOnly)
                            {
                                return DefWindowProc(hWnd, msg, wParam, lParam);
                            }

                            // 0 = Lid Closed, 1 = Lid Open
                            if (settingValue == 0)
                            {
                                // Clamshell mode check: if external monitor is connected, do not disable Bluetooth
                                if (OptClamshell && HasExternalMonitor())
                                {
                                    Log("[LID_CLOSED] External monitor detected in clamshell mode. Skipping lid-close Bluetooth disable (system sleep will still disable it).");
                                    return DefWindowProc(hWnd, msg, wParam, lParam);
                                }

                                HandleSleepTrigger("LID_CLOSED");
                            }
                            else if (settingValue == 1)
                            {
                                HandleWakeTrigger("LID_OPENED");
                            }
                        }
                        else if (setting.PowerSetting == GUID_CONSOLE_DISPLAY_STATE)
                        {
                            currentDisplayState = settingValue;

                            // Record initial state without triggering actions
                            if (!initialDisplayNotificationReceived)
                            {
                                initialDisplayNotificationReceived = true;
                                return DefWindowProc(hWnd, msg, wParam, lParam);
                            }

                            // In clamshell S0ix wake, display turns on while lid remains closed; never sleep on display off
                            if (!OptSleepOnly && OptClamshell && settingValue == 1)
                            {
                                bool sleepingNow;
                                lock (stateLock)
                                {
                                    sleepingNow = isCurrentlySleeping && !pendingWakeRestore;
                                }

                                if (sleepingNow && currentLidState == 0 && HasExternalMonitor())
                                {
                                    HandleWakeTrigger("CLAMSHELL_DISPLAY_ON");
                                }
                            }
                        }
                    }
                    else if (wp == PBT_APMSUSPEND)
                    {
                        HandleSleepTrigger("SYSTEM_SUSPEND");
                    }
                    else if (wp == PBT_APMRESUMEAUTOMATIC)
                    {
                        // If lid is still closed (e.g., background maintenance wake), keep Bluetooth off unless clamshell display is active
                        if (OptSleepOnly || currentLidState != 0 || (OptClamshell && currentDisplayState != 0 && HasExternalMonitor()))
                        {
                            HandleWakeTrigger("SYSTEM_RESUME");
                        }
                    }
                    else if (wp == PBT_APMRESUMESUSPEND)
                    {
                        // User-present resume: also restore in clamshell mode if external monitor is connected
                        if (OptSleepOnly || currentLidState != 0 || (OptClamshell && HasExternalMonitor()))
                        {
                            HandleWakeTrigger("SYSTEM_RESUME");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("WndProc error: " + ex.ToString());
            }

            return DefWindowProc(hWnd, msg, wParam, lParam);
        }

        private static Mutex appMutex;

        [DllImport("Kernel32.dll", SetLastError = true)]
        public static extern IntPtr GetStdHandle(int nStdHandle);

        [DllImport("Kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr CreateFile(
            string lpFileName, uint dwDesiredAccess, uint dwShareMode,
            IntPtr lpSecurityAttributes, uint dwCreationDisposition,
            uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        private const int STD_OUTPUT_HANDLE = -11;
        private const int STD_ERROR_HANDLE  = -12;

        private static void InitConsoleOutput()
        {
            try
            {
                IntPtr hStdOut = GetStdHandle(STD_OUTPUT_HANDLE);
                uint outType = IsValidHandle(hStdOut) ? GetFileType(hStdOut) : 0;
                bool outRedirected = (outType == FILE_TYPE_DISK || outType == FILE_TYPE_PIPE);

                IntPtr hStdErr = GetStdHandle(STD_ERROR_HANDLE);
                uint errType = IsValidHandle(hStdErr) ? GetFileType(hStdErr) : 0;
                bool errRedirected = (errType == FILE_TYPE_DISK || errType == FILE_TYPE_PIPE);

                StreamWriter conWriter = null;
                if ((!outRedirected || !errRedirected) && AttachConsole(ATTACH_PARENT_PROCESS))
                {
                    IntPtr hConOut = CreateFile("CONOUT$", 0x40000000, 2, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (IsValidHandle(hConOut))
                    {
                        var fs = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(hConOut, true), FileAccess.Write);
                        conWriter = new StreamWriter(fs, System.Text.Encoding.Default) { AutoFlush = true };
                    }
                }

                if (outRedirected)
                {
                    Stream outStream = Console.OpenStandardOutput();
                    if (outStream != null && outStream != Stream.Null)
                    {
                        Console.SetOut(new StreamWriter(outStream, System.Text.Encoding.Default) { AutoFlush = true });
                    }
                }
                else if (conWriter != null)
                {
                    Console.SetOut(conWriter);
                }
                else
                {
                    Stream outStream = Console.OpenStandardOutput();
                    if (outStream != null && outStream != Stream.Null)
                    {
                        Console.SetOut(new StreamWriter(outStream, System.Text.Encoding.Default) { AutoFlush = true });
                    }
                }

                if (errRedirected)
                {
                    Stream errStream = Console.OpenStandardError();
                    if (errStream != null && errStream != Stream.Null)
                    {
                        Console.SetError(new StreamWriter(errStream, System.Text.Encoding.Default) { AutoFlush = true });
                    }
                }
                else if (conWriter != null)
                {
                    Console.SetError(conWriter);
                }
                else
                {
                    Stream errStream = Console.OpenStandardError();
                    if (errStream != null && errStream != Stream.Null)
                    {
                        Console.SetError(new StreamWriter(errStream, System.Text.Encoding.Default) { AutoFlush = true });
                    }
                }
            }
            catch { }
        }

        private static void ShowHelp()
        {
            Console.WriteLine();
            Console.WriteLine("BlueStandby - Automatically toggle Bluetooth on sleep/wake and lid events");
            Console.WriteLine();
            Console.WriteLine("Usage: BlueStandby.exe [options]");
            Console.WriteLine();
            Console.WriteLine("Options:");
            Console.WriteLine("  --clamshell        Do not disable Bluetooth on lid close if external monitors are connected");
            Console.WriteLine("  --sleep-only       Only trigger on true system sleep/suspend, ignoring lid close/open");
            Console.WriteLine("  --no-restore       Do not restore Bluetooth on wake; only turn it off on sleep");
            Console.WriteLine("  --wake-delay <ms>  Milliseconds to wait before restoring Bluetooth on wake (default: 0)");
            Console.WriteLine("  --no-log           Disable file logging");
            Console.WriteLine("  --log-path <path>  Custom path for the log file");
            Console.WriteLine("  --status           Check if an instance of BlueStandby is currently running");
            Console.WriteLine("  --help, -h         Show this help message");
            Console.WriteLine();
        }

        private static void FailInvalidCli(string errorMessage)
        {
            InitConsoleOutput();
            Console.Error.WriteLine("Error: " + errorMessage);
            ShowHelp();
            Environment.ExitCode = 1;
        }

        public static void Main(string[] args)
        {
            const string MutexName = "Local\\BlueStandby_SingleMutex";
            bool checkStatus = false;

            // Parse command line arguments
            for (int i = 0; i < args.Length; i++)
            {
                string rawArg = args[i];
                string arg = rawArg.ToLowerInvariant();
                if (arg == "--help" || arg == "-h" || arg == "/?" || arg == "-?")
                {
                    InitConsoleOutput();
                    ShowHelp();
                    return;
                }
                else if (arg == "--clamshell")
                {
                    OptClamshell = true;
                }
                else if (arg == "--sleep-only")
                {
                    OptSleepOnly = true;
                }
                else if (arg == "--no-restore")
                {
                    OptNoRestore = true;
                }
                else if (arg == "--no-log")
                {
                    OptNoLog = true;
                }
                else if (arg == "--wake-delay")
                {
                    if (i + 1 >= args.Length)
                    {
                        FailInvalidCli("--wake-delay requires a non-negative integer value in milliseconds.");
                        return;
                    }
                    int delay;
                    string val = args[++i];
                    if (!int.TryParse(val, out delay) || delay < 0)
                    {
                        FailInvalidCli("Invalid --wake-delay value: " + val);
                        return;
                    }
                    OptWakeDelayMs = delay;
                }
                else if (arg == "--log-path")
                {
                    if (i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]))
                    {
                        FailInvalidCli("--log-path requires a non-empty file path.");
                        return;
                    }
                    LogPath = args[++i];
                }
                else if (arg == "--status")
                {
                    checkStatus = true;
                }
                else
                {
                    FailInvalidCli("Unknown option: " + rawArg);
                    return;
                }
            }

            if (checkStatus)
            {
                InitConsoleOutput();
                bool isRunning = false;
                try
                {
                    Mutex existing;
                    if (Mutex.TryOpenExisting(MutexName, out existing))
                    {
                        isRunning = true;
                        existing.Close();
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    isRunning = true;
                }
                catch { }

                if (isRunning)
                {
                    Console.WriteLine("BlueStandby: RUNNING.");
                }
                else
                {
                    Console.WriteLine("BlueStandby: NOT running.");
                }
                return;
            }

            bool ownsMutex = false;
            IntPtr hWnd = IntPtr.Zero;
            IntPtr hLid = IntPtr.Zero;
            IntPtr hDisplay = IntPtr.Zero;
            IntPtr hSuspendResume = IntPtr.Zero;

            try
            {
                appMutex = new Mutex(true, MutexName, out ownsMutex);
                if (!ownsMutex)
                {
                    Log("BlueStandby is already running. Exiting new instance.");
                    return;
                }

                try
                {
                    Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
                }
                catch { }

                // Pre-warm WinRT metadata & cache Bluetooth Radio handles so sleep transition has zero cold-start delay
                lock (radioLock)
                {
                    try
                    {
                        GetBluetoothRadios(true);
                    }
                    catch (Exception ex)
                    {
                        Log("Startup WinRT pre-cache notice: " + GetRootErrorMessage(ex));
                    }
                }

                staticWndProc = new WndProcDelegate(CustomWndProc);
                procHandle = GCHandle.Alloc(staticWndProc);

                IntPtr hInst = GetModuleHandle(null);
                WNDCLASS wc = new WNDCLASS();
                wc.lpfnWndProc = staticWndProc;
                wc.hInstance = hInst;
                wc.lpszClassName = "BlueStandby_Class";
                if (RegisterClass(ref wc) == 0)
                {
                    Log("Fatal: RegisterClass failed with error code: " + Marshal.GetLastWin32Error());
                    Environment.ExitCode = 1;
                    return;
                }

                hWnd = CreateWindowEx(0, "BlueStandby_Class", "BlueStandby_Window", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
                if (hWnd == IntPtr.Zero)
                {
                    Log("Fatal: CreateWindowEx failed with error code: " + Marshal.GetLastWin32Error());
                    Environment.ExitCode = 1;
                    return;
                }

                hLid = RegisterPowerSettingNotification(hWnd, ref GUID_LIDSWITCH_STATE_CHANGE, DEVICE_NOTIFY_WINDOW_HANDLE);
                if (hLid == IntPtr.Zero)
                {
                    Log("Warning: RegisterPowerSettingNotification (lid) failed with error code: " + Marshal.GetLastWin32Error());
                }

                if (OptClamshell)
                {
                    hDisplay = RegisterPowerSettingNotification(hWnd, ref GUID_CONSOLE_DISPLAY_STATE, DEVICE_NOTIFY_WINDOW_HANDLE);
                    if (hDisplay == IntPtr.Zero)
                    {
                        Log("Warning: RegisterPowerSettingNotification (display) failed with error code: " + Marshal.GetLastWin32Error());
                    }
                }

                hSuspendResume = RegisterSuspendResumeNotification(hWnd, DEVICE_NOTIFY_WINDOW_HANDLE);
                if (hSuspendResume == IntPtr.Zero)
                {
                    Log("Warning: RegisterSuspendResumeNotification failed with error code: " + Marshal.GetLastWin32Error());
                }

                Log(string.Format("BlueStandby service started. (HWND={0}, LidNotify={1}, DisplayNotify={2}, SuspendResumeNotify={3}, Clamshell={4}, SleepOnly={5}, NoRestore={6}, WakeDelay={7}ms)",
                    hWnd, hLid, hDisplay, hSuspendResume, OptClamshell, OptSleepOnly, OptNoRestore, OptWakeDelayMs));

                // Reclaim temporary startup allocation overhead while keeping WinRT proxies and JITted pages resident
                GC.Collect();

                MSG msg = new MSG();
                int ret;
                while ((ret = GetMessage(out msg, IntPtr.Zero, 0, 0)) > 0)
                {
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }

                if (ret < 0)
                {
                    Log("GetMessage failed with error code: " + Marshal.GetLastWin32Error());
                }

                Log("BlueStandby service stopped.");
            }
            catch (Exception ex)
            {
                Log("Main fatal: " + ex.ToString());
            }
            finally
            {
                if (hSuspendResume != IntPtr.Zero) UnregisterSuspendResumeNotification(hSuspendResume);
                if (hDisplay != IntPtr.Zero) UnregisterPowerSettingNotification(hDisplay);
                if (hLid != IntPtr.Zero) UnregisterPowerSettingNotification(hLid);
                if (hWnd != IntPtr.Zero) DestroyWindow(hWnd);
                if (IsValidHandle(powerRequestHandle)) CloseHandle(powerRequestHandle);
                if (procHandle.IsAllocated) procHandle.Free();
                if (appMutex != null)
                {
                    if (ownsMutex)
                    {
                        try { appMutex.ReleaseMutex(); } catch { }
                    }
                    appMutex.Close();
                }
            }
        }
    }
}
