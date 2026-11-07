using System;
using System.IO;
using System.Reflection;
using System.Collections;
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

        [DllImport("Kernel32.dll", SetLastError = true)]
        public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        public static void TrimWorkingSet()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
            }
            catch { }
        }

        public const uint POWER_REQUEST_CONTEXT_VERSION = 0;
        public const uint POWER_REQUEST_CONTEXT_SIMPLE_STRING = 0x00000001;
        public const int PowerRequestSystemRequired = 1;
        public const int PowerRequestExecutionRequired = 3;
        public const int SM_CMONITORS = 80;
        private const int ATTACH_PARENT_PROCESS = -1;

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

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        public struct POWERBROADCAST_SETTING
        {
            public Guid PowerSetting;
            public int DataLength;
            public byte Data;
        }

        // Official Windows GUID from winnt.h
        public static Guid GUID_LIDSWITCH_STATE_CHANGE = new Guid("BA3E0F4D-B817-4094-A2D1-D56379E6A0F3");

        public const int WM_POWERBROADCAST      = 0x0218;
        public const int PBT_POWERSETTINGCHANGE = 0x8013;
        public const int PBT_APMSUSPEND         = 0x0004;
        public const int PBT_APMRESUMESUSPEND   = 0x0007;
        public const int PBT_APMRESUMEAUTOMATIC = 0x0012;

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

        private static void TrimLogFile(FileInfo fi)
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
                    FileInfo fi = new FileInfo(LogPath);
                    if (fi.Exists && fi.Length > MaxLogBytes)
                    {
                        TrimLogFile(fi);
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
        private static MethodInfo setStateMethod;
        private static object radioStateOn;
        private static object radioStateOff;
        private static object cachedBtRadio;
        private static bool isInitialized = false;
        private static IntPtr powerRequestHandle = IntPtr.Zero;

        private static void InitWinRT()
        {
            if (isInitialized) return;

            Assembly runtimeAssembly = Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            Type extType = runtimeAssembly.GetType("System.WindowsRuntimeSystemExtensions");
            MethodInfo asTaskGeneric = null;

            foreach (MethodInfo m in extType.GetMethods())
            {
                if (m.Name == "AsTask" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1)
                {
                    asTaskGeneric = m;
                    break;
                }
            }

            radioType = Type.GetType("Windows.Devices.Radios.Radio, Windows, ContentType=WindowsRuntime");
            radioStateType = Type.GetType("Windows.Devices.Radios.RadioState, Windows, ContentType=WindowsRuntime");
            radioAccessStatusType = Type.GetType("Windows.Devices.Radios.RadioAccessStatus, Windows, ContentType=WindowsRuntime");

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
                powerRequestHandle = PowerCreateRequest(ref ctx);
            }
            catch { }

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

        private static object GetBluetoothRadio(bool forceRefresh)
        {
            InitWinRT();

            if (!forceRefresh && cachedBtRadio != null)
            {
                return cachedBtRadio;
            }

            cachedBtRadio = null;

            object accessResult;
            object reqOp = reqAccessMethod.Invoke(null, null);
            if (!AwaitWinRT(reqOp, asTaskReqAccess, 2000, out accessResult))
            {
                return null;
            }

            // RadioAccessStatus.Allowed == 1
            if (Convert.ToInt32(accessResult) != 1)
            {
                Log("Bluetooth radio access denied: " + accessResult);
                return null;
            }

            object radiosObj;
            object getOp = getRadiosMethod.Invoke(null, null);
            if (!AwaitWinRT(getOp, asTaskGetRadios, 2000, out radiosObj) || radiosObj == null)
            {
                return null;
            }

            IEnumerable radios = (IEnumerable)radiosObj;
            foreach (object radio in radios)
            {
                if (kindProperty == null)
                {
                    Type rt = radio.GetType();
                    kindProperty = rt.GetProperty("Kind");
                    stateProperty = rt.GetProperty("State");
                    setStateMethod = rt.GetMethod("SetStateAsync", new Type[] { radioStateType });
                }

                object kind = kindProperty.GetValue(radio, null);
                if (kind != null && kind.ToString() == "Bluetooth")
                {
                    cachedBtRadio = radio;
                    return radio;
                }
            }

            return null;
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
            Log(string.Format("Bluetooth radio state set to {0} (Result: {1})", enable ? "ON" : "OFF", result));
            return allowed;
        }

        public static bool SetBluetoothState(bool enable, bool forceRefreshRadio)
        {
            lock (radioLock)
            {
                try
                {
                    object btRadio = GetBluetoothRadio(forceRefreshRadio);
                    if (btRadio == null)
                    {
                        Log("SetBluetoothState: Bluetooth radio not found.");
                        return false;
                    }

                    if (SetRadioStateCore(btRadio, enable))
                    {
                        return true;
                    }

                    // If cached radio reference became stale, refresh and retry once
                    if (!forceRefreshRadio)
                    {
                        btRadio = GetBluetoothRadio(true);
                        if (btRadio != null)
                        {
                            return SetRadioStateCore(btRadio, enable);
                        }
                    }
                }
                catch (Exception ex)
                {
                    string msg = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                    Log("SetBluetoothState error: " + msg);

                    if (!forceRefreshRadio)
                    {
                        try
                        {
                            object btRadio = GetBluetoothRadio(true);
                            if (btRadio != null)
                            {
                                return SetRadioStateCore(btRadio, enable);
                            }
                        }
                        catch (Exception retryEx)
                        {
                            string retryMsg = retryEx.InnerException != null ? retryEx.InnerException.Message : retryEx.Message;
                            Log("SetBluetoothState retry error: " + retryMsg);
                        }
                    }
                }
                return false;
            }
        }

        private static void AcquirePowerHold()
        {
            if (powerRequestHandle != IntPtr.Zero)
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
            if (powerRequestHandle != IntPtr.Zero)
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
        private static bool wasBluetoothOnBeforeSleep = false;
        private static bool isCurrentlySleeping = false;
        // -1 = Unknown, 0 = Lid Closed, 1 = Lid Open
        private static int currentLidState = -1;
        private static bool initialLidNotificationReceived = false;

        private static void HandleSleepTrigger(string triggerName)
        {
            if (isCurrentlySleeping) return;

            AcquirePowerHold();
            try
            {
                lock (radioLock)
                {
                    object btRadio = GetBluetoothRadio(false);
                    int stateVal = -1;

                    if (btRadio != null)
                    {
                        try
                        {
                            stateVal = GetRadioStateRaw(btRadio);
                        }
                        catch
                        {
                            btRadio = GetBluetoothRadio(true);
                            if (btRadio != null)
                            {
                                try { stateVal = GetRadioStateRaw(btRadio); } catch { }
                            }
                        }
                    }

                    // RadioState.On == 1
                    bool currentBt = (stateVal == 1);
                    Log(string.Format("[{0}] Detected. Current Bluetooth state: {1}", triggerName, currentBt ? "ON" : "OFF"));

                    if (currentBt)
                    {
                        // Fast path: disable directly on the already-fetched radio instance
                        bool success = false;
                        try
                        {
                            success = SetRadioStateCore(btRadio, false);
                        }
                        catch
                        {
                            success = SetBluetoothState(false, true);
                        }

                        if (success)
                        {
                            wasBluetoothOnBeforeSleep = true;
                            Log(string.Format("[{0}] Bluetooth turned OFF. (Will be restored on wake)", triggerName));
                        }
                        else
                        {
                            wasBluetoothOnBeforeSleep = false;
                            Log(string.Format("[{0}] Failed to turn off Bluetooth!", triggerName));
                        }
                    }
                    else
                    {
                        wasBluetoothOnBeforeSleep = false;
                        Log(string.Format("[{0}] Bluetooth was already OFF, state unchanged.", triggerName));
                    }

                    isCurrentlySleeping = true;
                }
            }
            finally
            {
                ReleasePowerHold();
            }
        }

        private static void HandleWakeTrigger(string triggerName)
        {
            if (!isCurrentlySleeping) return;

            Log(string.Format("[{0}] Detected. Bluetooth state before sleep: {1}", triggerName, wasBluetoothOnBeforeSleep ? "ON" : "OFF"));

            if (OptNoRestore)
            {
                Log(string.Format("[{0}] Wake restoration disabled by --no-restore flag. Bluetooth remains OFF.", triggerName));
                wasBluetoothOnBeforeSleep = false;
                isCurrentlySleeping = false;
                return;
            }

            if (wasBluetoothOnBeforeSleep)
            {
                if (OptWakeDelayMs > 0)
                {
                    Log(string.Format("[{0}] Waiting {1} ms before restoring Bluetooth...", triggerName, OptWakeDelayMs));
                    Thread.Sleep(OptWakeDelayMs);
                }

                bool enabled = SetBluetoothState(true, false);
                if (!enabled)
                {
                    // Bluetooth controller may take a moment to re-enumerate after wake
                    for (int attempt = 1; attempt <= 3 && !enabled; attempt++)
                    {
                        Thread.Sleep(400);
                        Log(string.Format("[{0}] Retrying Bluetooth enable ({1}/3)...", triggerName, attempt));
                        enabled = SetBluetoothState(true, true);
                    }
                }

                if (enabled)
                {
                    Log(string.Format("[{0}] Bluetooth restored to ON.", triggerName));
                }
                else
                {
                    Log(string.Format("[{0}] WARNING: Failed to enable Bluetooth after retries!", triggerName));
                }

                wasBluetoothOnBeforeSleep = false;
            }
            else
            {
                Log(string.Format("[{0}] Bluetooth was OFF before sleep; keeping it OFF.", triggerName));
            }

            isCurrentlySleeping = false;
            TrimWorkingSet();
        }

        private static WndProcDelegate staticWndProc;
        private static GCHandle procHandle;

        private static IntPtr CustomWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (msg == WM_POWERBROADCAST)
                {
                    long wp = wParam.ToInt64();
                    if (wp == PBT_POWERSETTINGCHANGE && lParam != IntPtr.Zero)
                    {
                        POWERBROADCAST_SETTING setting = (POWERBROADCAST_SETTING)Marshal.PtrToStructure(lParam, typeof(POWERBROADCAST_SETTING));
                        if (setting.PowerSetting == GUID_LIDSWITCH_STATE_CHANGE)
                        {
                            byte lidState = setting.Data;
                            currentLidState = lidState;

                            // Windows sends current state immediately upon registration; record it without triggering actions if open
                            if (!initialLidNotificationReceived)
                            {
                                initialLidNotificationReceived = true;
                                if (lidState == 1)
                                {
                                    return DefWindowProc(hWnd, msg, wParam, lParam);
                                }
                            }

                            // If user explicitly configured sleep-only mode, ignore lid switch events
                            if (OptSleepOnly)
                            {
                                return DefWindowProc(hWnd, msg, wParam, lParam);
                            }

                            // 0 = Lid Closed, 1 = Lid Open
                            if (lidState == 0)
                            {
                                // Clamshell mode check: if external monitor is connected, do not disable Bluetooth
                                if (OptClamshell && GetSystemMetrics(SM_CMONITORS) > 1)
                                {
                                    Log("[LID_CLOSED] External monitor detected in clamshell mode. Skipping Bluetooth disable.");
                                    return DefWindowProc(hWnd, msg, wParam, lParam);
                                }

                                HandleSleepTrigger("LID_CLOSED");
                            }
                            else if (lidState == 1)
                            {
                                HandleWakeTrigger("LID_OPENED");
                            }
                        }
                    }
                    else if (wp == PBT_APMSUSPEND)
                    {
                        HandleSleepTrigger("SYSTEM_SUSPEND");
                    }
                    else if (wp == PBT_APMRESUMEAUTOMATIC || wp == PBT_APMRESUMESUSPEND)
                    {
                        // If lid is still closed (e.g., background maintenance wake), keep Bluetooth off until lid is actually opened
                        if (OptSleepOnly || currentLidState != 0)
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
                if (AttachConsole(ATTACH_PARENT_PROCESS))
                {
                    IntPtr hOut = CreateFile("CONOUT$", 0x40000000, 2, IntPtr.Zero, 3, 0, IntPtr.Zero);
                    if (hOut != IntPtr.Zero && hOut != (IntPtr)(-1))
                    {
                        var fs = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(hOut, true), FileAccess.Write);
                        var sw = new StreamWriter(fs, System.Text.Encoding.Default) { AutoFlush = true };
                        Console.SetOut(sw);
                        Console.SetError(sw);
                        return;
                    }
                }

                Stream outStream = Console.OpenStandardOutput();
                if (outStream != null && outStream != Stream.Null)
                {
                    var sw = new StreamWriter(outStream, System.Text.Encoding.Default) { AutoFlush = true };
                    Console.SetOut(sw);
                }
            }
            catch { }
        }

        private static void ShowHelp()
        {
            InitConsoleOutput();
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

        public static void Main(string[] args)
        {
            // Parse command line arguments
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLowerInvariant();
                if (arg == "--help" || arg == "-h" || arg == "/?" || arg == "-?")
                {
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
                else if (arg == "--wake-delay" && i + 1 < args.Length)
                {
                    int delay;
                    if (int.TryParse(args[++i], out delay) && delay >= 0)
                    {
                        OptWakeDelayMs = delay;
                    }
                }
                else if (arg == "--log-path" && i + 1 < args.Length)
                {
                    LogPath = args[++i];
                }
                else if (arg == "--status")
                {
                    InitConsoleOutput();
                    bool createdNew;
                    using (new Mutex(true, "Global\\BlueStandby_SingleMutex", out createdNew))
                    {
                        if (createdNew)
                        {
                            Console.WriteLine("BlueStandby: NOT running.");
                        }
                        else
                        {
                            Console.WriteLine("BlueStandby: RUNNING.");
                        }
                    }
                    return;
                }
            }

            bool ownsMutex = false;
            IntPtr hWnd = IntPtr.Zero;
            IntPtr hLid = IntPtr.Zero;

            try
            {
                appMutex = new Mutex(true, "Global\\BlueStandby_SingleMutex", out ownsMutex);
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

                // Pre-warm WinRT metadata & cache Bluetooth Radio handle so sleep transition has zero cold-start delay
                lock (radioLock)
                {
                    try
                    {
                        GetBluetoothRadio(true);
                    }
                    catch (Exception ex)
                    {
                        Log("Startup WinRT pre-cache notice: " + ex.Message);
                    }
                }

                staticWndProc = new WndProcDelegate(CustomWndProc);
                procHandle = GCHandle.Alloc(staticWndProc);

                IntPtr hInst = GetModuleHandle(null);
                WNDCLASS wc = new WNDCLASS();
                wc.lpfnWndProc = staticWndProc;
                wc.hInstance = hInst;
                wc.lpszClassName = "BlueStandby_Class";
                RegisterClass(ref wc);

                hWnd = CreateWindowEx(0, "BlueStandby_Class", "BlueStandby_Window", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
                hLid = RegisterPowerSettingNotification(hWnd, ref GUID_LIDSWITCH_STATE_CHANGE, 0);

                Log(string.Format("BlueStandby service started. (HWND={0}, LidNotify={1}, Clamshell={2}, SleepOnly={3}, NoRestore={4}, WakeDelay={5}ms)",
                    hWnd, hLid, OptClamshell, OptSleepOnly, OptNoRestore, OptWakeDelayMs));

                // Flush startup JIT and reflection pages so idle footprint sits under 1-3 MB
                TrimWorkingSet();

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
                if (hLid != IntPtr.Zero) UnregisterPowerSettingNotification(hLid);
                if (hWnd != IntPtr.Zero) DestroyWindow(hWnd);
                if (powerRequestHandle != IntPtr.Zero) CloseHandle(powerRequestHandle);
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
