using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;

namespace BatteryChargeLimit
{
    internal enum WmiProtocol
    {
        Unknown = 0,
        SmartMode = 1, // 0x03 0x15 / 0x03 0x16
        Classic = 2    // 0x03 0x10 / 0x03 0x11
    }

    internal struct ChargeLimit
    {
        public byte Lower;
        public byte Upper;
        public WmiProtocol Protocol;
    }

    internal struct BatteryPowerStatus
    {
        public bool Available;
        public bool OnAc;
        public bool IsCharging;
        public int Percent;
        public double RateWatts;
        public bool HasRate;
    }

    internal struct HardwareTelemetry
    {
        public bool HasFan1;
        public int Fan1Rpm;
        public bool HasFan2;
        public int Fan2Rpm;
        public bool HasCpuTemp;
        public int CpuTemp;
        public bool HasBatTemp;
        public int BatTemp;
    }

    internal struct HardwareControlState
    {
        public bool HasTurbo;
        public bool TurboOn;
        public bool HasFnLock;
        public bool FnIsStandardFKeys; // true = F1-F12 first (mode 2), false = Hotkeys first (mode 1)
        public bool HasKbdTimeout;
        public int KbdTimeoutSeconds;
    }

    internal static class WmiBatteryClient
    {
        private const string WmiNamespace = @"\\.\root\wmi";
        private const string InstancePath = @"OemWMIMethod.InstanceName='ACPI\PNP0C14\HWMI_0'";

        // MFID 0x02: Sensors & Fans (from HLYL-WXX9 WmiTable)
        private const byte SubsystemSensor = 0x02;
        private const byte CmdGetTemp = 0x02;      // Arg2: 0x00=CPU(CTMP), 0x0E=Battery(BTMP)
        private const byte CmdGetFanSpeed = 0x08;  // Arg2: 0x00=Fan1, 0x01=Fan2

        // MFID 0x03: Battery & Charging
        private const byte SubsystemPower = 0x03;
        private const byte CmdClassicSet = 0x10;
        private const byte CmdClassicGet = 0x11;
        private const byte CmdSmartSet = 0x15;
        private const byte CmdSmartGet = 0x16;
        private const byte SmartModeDefault = 0x01;
        private const byte SmartHoursDefault = 0x48;

        // MFID 0x04: Hotkeys & Turbo Performance Mode
        private const byte SubsystemFeature = 0x04;
        private const byte CmdGetFnLock = 0x06;    // out[1]: 1=Hotkeys first, 2=F1-F12 first
        private const byte CmdSetFnLock = 0x07;    // Arg2: 1 or 2
        private const byte CmdGetTurbo = 0x0E;     // out[1]: 0=Balanced, 1=Turbo
        private const byte CmdSetTurbo = 0x0F;     // Arg2: 0 or 1 (requires AC)

        // MFID 0x06: System & Keyboard Backlight
        private const byte SubsystemSystem = 0x06;
        private const byte CmdSetKbdTime = 0x11;   // Arg2=lo, Arg3=hi (seconds)
        private const byte CmdGetKbdTime = 0x12;   // out[1]=lo, out[2]=hi (seconds)

        public const int MinLower = 40;
        public const int MaxUpper = 100;

        private static WmiProtocol _detectedProtocol = WmiProtocol.Unknown;

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus;
            public byte BatteryFlag;
            public byte BatteryLifePercent;
            public byte SystemStatusFlag;
            public int BatteryLifeTime;
            public int BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

        public static bool IsElevated()
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        public static BatteryPowerStatus GetBatteryPowerStatus()
        {
            SYSTEM_POWER_STATUS raw;
            BatteryPowerStatus result = new BatteryPowerStatus();
            if (!GetSystemPowerStatus(out raw))
            {
                return result;
            }

            result.Available = (raw.BatteryFlag & 128) == 0;
            result.OnAc = raw.ACLineStatus == 1;
            result.IsCharging = (raw.BatteryFlag & 8) != 0;
            result.Percent = raw.BatteryLifePercent <= 100 ? raw.BatteryLifePercent : -1;

            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(WmiNamespace, "SELECT Charging, Discharging, ChargeRate, DischargeRate FROM BatteryStatus"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        bool charging = obj["Charging"] is bool && (bool)obj["Charging"];
                        bool discharging = obj["Discharging"] is bool && (bool)obj["Discharging"];
                        uint chargeRate = obj["ChargeRate"] != null ? Convert.ToUInt32(obj["ChargeRate"]) : 0u;
                        uint dischargeRate = obj["DischargeRate"] != null ? Convert.ToUInt32(obj["DischargeRate"]) : 0u;

                        result.IsCharging = charging;
                        result.HasRate = true;
                        if (charging && chargeRate > 0 && chargeRate < 500000)
                        {
                            result.RateWatts = chargeRate / 1000.0;
                        }
                        else if (discharging && dischargeRate > 0 && dischargeRate < 500000)
                        {
                            result.RateWatts = -(dischargeRate / 1000.0);
                        }
                        else
                        {
                            result.RateWatts = 0.0;
                        }
                        break;
                    }
                }
            }
            catch
            {
            }

            return result;
        }

        public static HardwareTelemetry GetTelemetry()
        {
            HardwareTelemetry t = new HardwareTelemetry();

            try
            {
                byte[] f1 = InvokeOemWmi(new byte[] { SubsystemSensor, CmdGetFanSpeed, 0x00 });
                if (f1 != null && f1.Length >= 3 && f1[0] == 0)
                {
                    t.HasFan1 = true;
                    t.Fan1Rpm = (f1[2] << 8) | f1[1];
                }
            }
            catch { }

            try
            {
                byte[] f2 = InvokeOemWmi(new byte[] { SubsystemSensor, CmdGetFanSpeed, 0x01 });
                if (f2 != null && f2.Length >= 3 && f2[0] == 0)
                {
                    t.HasFan2 = true;
                    t.Fan2Rpm = (f2[2] << 8) | f2[1];
                }
            }
            catch { }

            try
            {
                byte[] ct = InvokeOemWmi(new byte[] { SubsystemSensor, CmdGetTemp, 0x00 });
                if (ct != null && ct.Length >= 3 && ct[0] == 0)
                {
                    t.HasCpuTemp = true;
                    t.CpuTemp = ct[2];
                }
            }
            catch { }

            try
            {
                byte[] bt = InvokeOemWmi(new byte[] { SubsystemSensor, CmdGetTemp, 0x0E });
                if (bt != null && bt.Length >= 3 && bt[0] == 0)
                {
                    t.HasBatTemp = true;
                    t.BatTemp = bt[2];
                }
            }
            catch { }

            return t;
        }

        public static HardwareControlState GetHardwareControls()
        {
            HardwareControlState s = new HardwareControlState();

            try
            {
                byte[] tub = InvokeOemWmi(new byte[] { SubsystemFeature, CmdGetTurbo });
                if (tub != null && tub.Length >= 2 && tub[0] == 0)
                {
                    s.HasTurbo = true;
                    s.TurboOn = (tub[1] == 1);
                }
            }
            catch { }

            try
            {
                byte[] fn = InvokeOemWmi(new byte[] { SubsystemFeature, CmdGetFnLock });
                if (fn != null && fn.Length >= 2 && fn[0] == 0)
                {
                    s.HasFnLock = true;
                    s.FnIsStandardFKeys = (fn[1] == 2);
                }
            }
            catch { }

            try
            {
                byte[] kbt = InvokeOemWmi(new byte[] { SubsystemSystem, CmdGetKbdTime });
                if (kbt != null && kbt.Length >= 3 && kbt[0] == 0)
                {
                    s.HasKbdTimeout = true;
                    s.KbdTimeoutSeconds = (kbt[2] << 8) | kbt[1];
                }
            }
            catch { }

            return s;
        }

        public static void SetTurboMode(bool enable)
        {
            byte[] reply = InvokeOemWmi(new byte[] { SubsystemFeature, CmdSetTurbo, enable ? (byte)1 : (byte)0 });
            if (reply == null || reply.Length < 1 || reply[0] != 0)
            {
                throw new InvalidOperationException("切换性能模式失败（高能模式需要插电）。");
            }
        }

        public static void SetFnLock(bool standardFKeysFirst)
        {
            byte mode = standardFKeysFirst ? (byte)2 : (byte)1;
            byte[] reply = InvokeOemWmi(new byte[] { SubsystemFeature, CmdSetFnLock, mode });
            if (reply == null || reply.Length < 1 || reply[0] != 0)
            {
                throw new InvalidOperationException("切换 Fn 键模式失败。");
            }
        }

        public static void SetKeyboardBacklightTimeout(int seconds)
        {
            if (seconds < 0 || seconds > 6500)
            {
                throw new ArgumentOutOfRangeException("seconds", "背光熄灭时长范围无效。");
            }
            byte lo = (byte)(seconds & 0xFF);
            byte hi = (byte)((seconds >> 8) & 0xFF);
            byte[] reply = InvokeOemWmi(new byte[] { SubsystemSystem, CmdSetKbdTime, lo, hi });
            if (reply == null || reply.Length < 1 || reply[0] != 0)
            {
                throw new InvalidOperationException("设置键盘背光时长失败。");
            }
        }

        public static bool ValidateThresholds(int lower, int upper, out string error)
        {
            if (lower == 0 && upper == 100)
            {
                error = null;
                return true;
            }

            if (lower < MinLower || upper > MaxUpper || lower >= upper)
            {
                error = string.Format(
                    "阈值无效 ({0}%..{1}%)，要求 {2} <= 开始 < 停止 <= {3}。",
                    lower, upper, MinLower, MaxUpper);
                return false;
            }

            error = null;
            return true;
        }

        public static ChargeLimit GetLimit()
        {
            ChargeLimit limit;

            if (_detectedProtocol == WmiProtocol.Classic)
            {
                if (TryGetClassic(out limit)) return limit;
                if (TryGetSmart(out limit)) return limit;
            }
            else
            {
                if (TryGetSmart(out limit)) return limit;
                if (TryGetClassic(out limit)) return limit;
            }

            throw new InvalidOperationException("无法从 BIOS 读取当前充电阈值（0x16 与 0x11 均未返回有效数据）。");
        }

        public static ChargeLimit SetLimit(byte lower, byte upper)
        {
            string validationError;
            if (!ValidateThresholds(lower, upper, out validationError))
            {
                throw new ArgumentOutOfRangeException("upper", validationError);
            }

            bool okClassic = TrySetClassic(lower, upper);
            bool okSmart = TrySetSmart(lower, upper);
            if (!okClassic && !okSmart)
            {
                throw new InvalidOperationException("BIOS 拒绝了充电阈值设置指令（0x10 与 0x15 均失败）。");
            }
            _detectedProtocol = okSmart ? WmiProtocol.SmartMode : WmiProtocol.Classic;

            try
            {
                return GetLimit();
            }
            catch
            {
                ChargeLimit fallback = new ChargeLimit();
                fallback.Lower = lower;
                fallback.Upper = upper;
                fallback.Protocol = _detectedProtocol;
                return fallback;
            }
        }

        public static string FormatFriendlyError(Exception ex)
        {
            ManagementException mex = ex as ManagementException;
            if (mex != null)
            {
                if (mex.ErrorCode == ManagementStatus.AccessDenied)
                {
                    return "WMI 访问被拒绝 (0x80041003)，请以管理员身份运行。";
                }
                if (mex.ErrorCode == ManagementStatus.NotFound || mex.ErrorCode == ManagementStatus.InvalidClass)
                {
                    return "未找到华为/荣耀 ACPI-WMI 接口 (OemWMIMethod)。";
                }
                return string.Format("WMI 错误 ({0}): {1}", mex.ErrorCode, mex.Message);
            }

            return ex.Message;
        }

        private static bool TryGetSmart(out ChargeLimit limit)
        {
            limit = new ChargeLimit();
            byte[] reply = InvokeOemWmi(new byte[] { SubsystemPower, CmdSmartGet });
            if (reply != null && reply.Length >= 5 && reply[0] == 0 && reply[4] >= MinLower && reply[4] <= MaxUpper)
            {
                _detectedProtocol = WmiProtocol.SmartMode;
                limit.Lower = reply[3];
                limit.Upper = reply[4];
                limit.Protocol = WmiProtocol.SmartMode;
                return true;
            }
            return false;
        }

        private static bool TryGetClassic(out ChargeLimit limit)
        {
            limit = new ChargeLimit();
            byte[] reply = InvokeOemWmi(new byte[] { SubsystemPower, CmdClassicGet });
            if (reply != null && reply.Length >= 3 && reply[0] == 0 && reply[2] >= MinLower && reply[2] <= MaxUpper)
            {
                _detectedProtocol = WmiProtocol.Classic;
                limit.Lower = reply[1];
                limit.Upper = reply[2];
                limit.Protocol = WmiProtocol.Classic;
                return true;
            }
            return false;
        }

        private static bool TrySetSmart(byte lower, byte upper)
        {
            byte effLower = (lower == 0 && upper == 100) ? (byte)95 : lower;
            byte[] reply = InvokeOemWmi(new byte[]
            {
                SubsystemPower,
                CmdSmartSet,
                SmartModeDefault,
                SmartHoursDefault,
                effLower,
                upper
            });

            if (reply != null && reply.Length >= 1 && reply[0] == 0)
            {
                _detectedProtocol = WmiProtocol.SmartMode;
                return true;
            }
            return false;
        }

        private static bool TrySetClassic(byte lower, byte upper)
        {
            if (lower == 0 && upper == 100)
            {
                InvokeOemWmi(new byte[] { SubsystemPower, CmdClassicSet, 0, 0 });
                Thread.Sleep(500);
            }

            byte[] reply = InvokeOemWmi(new byte[] { SubsystemPower, CmdClassicSet, lower, upper });
            if (reply != null && reply.Length >= 1 && reply[0] == 0)
            {
                _detectedProtocol = WmiProtocol.Classic;
                return true;
            }
            return false;
        }

        private static byte[] InvokeOemWmi(byte[] payload)
        {
            ManagementScope scope = new ManagementScope(WmiNamespace);
            scope.Connect();

            using (ManagementObject obj = new ManagementObject(scope, new ManagementPath(InstancePath), null))
            using (ManagementBaseObject inParams = obj.GetMethodParameters("OemWMIfun"))
            {
                byte[] input = new byte[64];
                Array.Copy(payload, input, Math.Min(payload.Length, input.Length));
                inParams["u8Input"] = input;

                using (ManagementBaseObject outParams = obj.InvokeMethod("OemWMIfun", inParams, null))
                {
                    if (outParams == null)
                    {
                        return null;
                    }
                    return outParams["u8Output"] as byte[];
                }
            }
        }
    }
}
