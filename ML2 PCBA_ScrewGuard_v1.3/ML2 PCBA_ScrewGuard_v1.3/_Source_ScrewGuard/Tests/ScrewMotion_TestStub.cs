// TEST-ONLY stand-in for the vendor ScrewMotion.dll (whose obfuscated IL does not run on Mono).
// Same public signatures as used by ScrewGuard; never shipped.
using System.Collections.Generic;
namespace ScrewMotion
{
    public enum DataType { Int, Float, Ushort, Short, Uint, Byte }
    public enum ReadEnum { TaskNum = 0, TotalTurnNum = 1, Reserve1 = 2, FarceValue = 3, TightenTime = 4, TightenResult = 5, ScrewNumHighBit = 6, ScrewNumLowBit = 7, Interval = 9, WaveFormNum = 10, Process = 11, Alarm = 13, Input = 15, Ouput = 17, EmergencyStop = 18, RealTimeTorque = 25, FeedbackSpeed = 26, OrderSpeed = 27, TurnNumber = 28, RunningTime = 29, RealVoltage = 30, ScrewNum = 31 }
    public class BaseData
    {
        public ushort Address; public short[] ShortValue;
        public BaseData(ushort address, short[] arrValue, DataType dt = DataType.Short) { Address = address; ShortValue = (short[])arrValue.Clone(); }
    }
    public class ReadData
    {
        public static BaseData ControlMode = new BaseData(0, new short[40]);
        public static short GetParamater(ReadEnum rt) { return ControlMode.ShortValue[(int)rt]; }
    }
    public class ValueChangedEventArgs : System.EventArgs { }
    public delegate void ValueChangedEventHandler(object sender, ValueChangedEventArgs e);
    public static class ScanString
    {
        public static string CurrTestStatus { get; set; }
        public static event ValueChangedEventHandler ValueChanged;
        public static void Raise(string code) { CurrTestStatus = code; var h = ValueChanged; if (h != null) h(null, new ValueChangedEventArgs()); }
        public static int HandlerCount { get { return ValueChanged == null ? 0 : ValueChanged.GetInvocationList().Length; } }
    }
    public class CardNet { public static bool NetSucceed { get; set; } }
    public class SendToSlave
    {
        public static readonly Dictionary<ushort, short> Regs = new Dictionary<ushort, short>();
        public static readonly List<string> Writes = new List<string>();
        public static short GetAddressValue(ushort adress) { lock (Regs) { short v; return Regs.TryGetValue(adress, out v) ? v : (short)0; } }
        public static void SetBaseValue(BaseData bt) { lock (Regs) { Regs[bt.Address] = bt.ShortValue[0]; Writes.Add(bt.Address + "=" + bt.ShortValue[0]); } }
    }
}
