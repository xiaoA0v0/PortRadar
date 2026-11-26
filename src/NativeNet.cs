using System;
using System.Collections.Generic;
using System.Net;
using System.Runtime.InteropServices;

namespace PortRadar
{
    /// <summary>原生 Win32 iphlpapi.dll TCP/UDP 连接表读取与 Windows 10/11 深色标题栏 API。</summary>
    internal static class NativeNet
    {
        private const int AF_INET = 2;
        private const int TCP_TABLE_OWNER_PID_ALL = 5;
        private const int UDP_TABLE_OWNER_PID = 1;

        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_TCPROW_OWNER_PID
        {
            public uint state;
            public uint localAddr;
            public uint localPort;
            public uint remoteAddr;
            public uint remotePort;
            public uint owningPid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MIB_UDPROW_OWNER_PID
        {
            public uint localAddr;
            public uint localPort;
            public uint owningPid;
        }

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(
            IntPtr pTcpTable,
            ref int dwOutBufLen,
            [MarshalAs(UnmanagedType.Bool)] bool sort,
            int ipVersion,
            int tblClass,
            uint reserved);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedUdpTable(
            IntPtr pUdpTable,
            ref int dwOutBufLen,
            [MarshalAs(UnmanagedType.Bool)] bool sort,
            int ipVersion,
            int tblClass,
            uint reserved);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        public static void TryEnableDarkTitleBar(IntPtr hwnd)
        {
            try
            {
                int useDark = 1;
                // Win11 / Win10 20H1+ (20) & older Win10 1903 (19)
                if (DwmSetWindowAttribute(hwnd, 20, ref useDark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(hwnd, 19, ref useDark, sizeof(int));
                }
            }
            catch
            {
                // 旧版 Windows 静默忽略
            }
        }

        public static int DecodePort(uint rawPort)
        {
            return (int)(((rawPort & 0xFF) << 8) | ((rawPort >> 8) & 0xFF));
        }

        public static string DecodeIPv4(uint addr)
        {
            return new IPAddress(addr).ToString();
        }

        public static string TcpStateToText(uint state)
        {
            switch (state)
            {
                case 1: return "CLOSED";
                case 2: return "LISTEN";
                case 3: return "SYN_SENT";
                case 4: return "SYN_RCVD";
                case 5: return "ESTABLISHED";
                case 6: return "FIN_WAIT1";
                case 7: return "FIN_WAIT2";
                case 8: return "CLOSE_WAIT";
                case 9: return "CLOSING";
                case 10: return "LAST_ACK";
                case 11: return "TIME_WAIT";
                case 12: return "DELETE_TCB";
                default: return "UNKNOWN";
            }
        }

        public static List<RawEndpoint> GetTcpEndpoints()
        {
            var result = new List<RawEndpoint>();
            int buffSize = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref buffSize, true, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
            if (buffSize <= 0) return result;

            IntPtr buffer = Marshal.AllocHGlobal(buffSize);
            try
            {
                uint ret = GetExtendedTcpTable(buffer, ref buffSize, true, AF_INET, TCP_TABLE_OWNER_PID_ALL, 0);
                if (ret != 0) return result;

                int count = Marshal.ReadInt32(buffer);
                IntPtr rowPtr = new IntPtr(buffer.ToInt64() + 4);
                int rowSize = Marshal.SizeOf(typeof(MIB_TCPROW_OWNER_PID));

                for (int i = 0; i < count; i++)
                {
                    var row = (MIB_TCPROW_OWNER_PID)Marshal.PtrToStructure(rowPtr, typeof(MIB_TCPROW_OWNER_PID));
                    int lPort = DecodePort(row.localPort);
                    int rPort = row.state == 2 ? 0 : DecodePort(row.remotePort);
                    result.Add(new RawEndpoint
                    {
                        Protocol = "TCP",
                        LocalAddress = DecodeIPv4(row.localAddr),
                        LocalPort = lPort,
                        RemoteAddress = row.state == 2 ? "*" : DecodeIPv4(row.remoteAddr),
                        RemotePort = rPort,
                        State = TcpStateToText(row.state),
                        Pid = (int)row.owningPid
                    });
                    rowPtr = new IntPtr(rowPtr.ToInt64() + rowSize);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return result;
        }

        public static List<RawEndpoint> GetUdpEndpoints()
        {
            var result = new List<RawEndpoint>();
            int buffSize = 0;
            GetExtendedUdpTable(IntPtr.Zero, ref buffSize, true, AF_INET, UDP_TABLE_OWNER_PID, 0);
            if (buffSize <= 0) return result;

            IntPtr buffer = Marshal.AllocHGlobal(buffSize);
            try
            {
                uint ret = GetExtendedUdpTable(buffer, ref buffSize, true, AF_INET, UDP_TABLE_OWNER_PID, 0);
                if (ret != 0) return result;

                int count = Marshal.ReadInt32(buffer);
                IntPtr rowPtr = new IntPtr(buffer.ToInt64() + 4);
                int rowSize = Marshal.SizeOf(typeof(MIB_UDPROW_OWNER_PID));

                for (int i = 0; i < count; i++)
                {
                    var row = (MIB_UDPROW_OWNER_PID)Marshal.PtrToStructure(rowPtr, typeof(MIB_UDPROW_OWNER_PID));
                    result.Add(new RawEndpoint
                    {
                        Protocol = "UDP",
                        LocalAddress = DecodeIPv4(row.localAddr),
                        LocalPort = DecodePort(row.localPort),
                        RemoteAddress = "*",
                        RemotePort = 0,
                        State = "UDP",
                        Pid = (int)row.owningPid
                    });
                    rowPtr = new IntPtr(rowPtr.ToInt64() + rowSize);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
            return result;
        }
    }

    internal sealed class RawEndpoint
    {
        public string Protocol;
        public string LocalAddress;
        public int LocalPort;
        public string RemoteAddress;
        public int RemotePort;
        public string State;
        public int Pid;
    }
}
