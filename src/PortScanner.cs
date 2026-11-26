using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace PortRadar
{
    internal sealed class PortEntry
    {
        public string Protocol;
        public string LocalAddress;
        public int LocalPort;
        public string RemoteEndpoint;
        public string State;
        public int Pid;
        public string ProcessName;
        public string ProcessPath;
        public double MemoryMB;
        public string ServiceHint;
    }

    internal sealed class ProcessMeta
    {
        public string Name;
        public string Path;
        public double MemoryMB;
    }

    /// <summary>瞬时端口与进程关联扫描器 + 常见服务端口标注 + TCP 连通性探测。</summary>
    internal static class PortScanner
    {
        private static readonly Dictionary<int, string> KnownPorts = new Dictionary<int, string>
        {
            { 21, "FTP" }, { 22, "SSH" }, { 23, "Telnet" }, { 25, "SMTP" },
            { 53, "DNS" }, { 67, "DHCP" }, { 68, "DHCP" }, { 80, "HTTP" },
            { 123, "NTP" }, { 135, "RPC" }, { 137, "NetBIOS" }, { 138, "NetBIOS" },
            { 139, "NetBIOS" }, { 443, "HTTPS" }, { 445, "SMB" }, { 1080, "SOCKS5" },
            { 1433, "SQL Server" }, { 1688, "KMS" }, { 1883, "MQTT" }, { 2375, "Docker" },
            { 3000, "Dev Web" }, { 3306, "MySQL" }, { 3389, "RDP 远程桌面" },
            { 5000, "Web / DSM" }, { 5173, "Vite Dev" }, { 5353, "mDNS" },
            { 5432, "PostgreSQL" }, { 5900, "VNC" }, { 6379, "Redis" },
            { 7000, "FRP" }, { 7890, "Proxy 混合代理" }, { 7897, "Proxy 混合代理" },
            { 8000, "HTTP Dev" }, { 8080, "HTTP-Alt" }, { 8443, "HTTPS-Alt" },
            { 8888, "Web Console" }, { 9000, "Portainer" }, { 10808, "Proxy" },
            { 10809, "Proxy" }, { 25565, "Minecraft" }, { 27017, "MongoDB" },
            { 51820, "WireGuard" }
        };

        public static List<PortEntry> CaptureSnapshot()
        {
            Dictionary<int, ProcessMeta> procMap = BuildProcessMap();
            var rawAll = new List<RawEndpoint>();
            rawAll.AddRange(NativeNet.GetTcpEndpoints());
            rawAll.AddRange(NativeNet.GetUdpEndpoints());

            var entries = new List<PortEntry>(rawAll.Count);
            for (int i = 0; i < rawAll.Count; i++)
            {
                RawEndpoint r = rawAll[i];
                ProcessMeta meta;
                if (!procMap.TryGetValue(r.Pid, out meta))
                {
                    meta = new ProcessMeta
                    {
                        Name = r.Pid == 0 ? "System Idle" : (r.Pid == 4 ? "System" : "PID " + r.Pid),
                        Path = "",
                        MemoryMB = 0
                    };
                }

                string hint;
                if (!KnownPorts.TryGetValue(r.LocalPort, out hint))
                {
                    hint = "";
                }

                string remote = r.RemotePort > 0
                    ? string.Format("{0}:{1}", r.RemoteAddress, r.RemotePort)
                    : r.RemoteAddress;

                entries.Add(new PortEntry
                {
                    Protocol = r.Protocol,
                    LocalAddress = r.LocalAddress,
                    LocalPort = r.LocalPort,
                    RemoteEndpoint = remote,
                    State = r.State,
                    Pid = r.Pid,
                    ProcessName = meta.Name,
                    ProcessPath = meta.Path,
                    MemoryMB = meta.MemoryMB,
                    ServiceHint = hint
                });
            }

            entries.Sort(delegate(PortEntry a, PortEntry b)
            {
                int stateOrderA = a.State == "LISTEN" ? 0 : (a.State == "ESTABLISHED" ? 1 : 2);
                int stateOrderB = b.State == "LISTEN" ? 0 : (b.State == "ESTABLISHED" ? 1 : 2);
                int cmp = stateOrderA.CompareTo(stateOrderB);
                if (cmp != 0) return cmp;
                cmp = a.LocalPort.CompareTo(b.LocalPort);
                if (cmp != 0) return cmp;
                return string.Compare(a.Protocol, b.Protocol, StringComparison.Ordinal);
            });

            return entries;
        }

        private static Dictionary<int, ProcessMeta> BuildProcessMap()
        {
            var map = new Dictionary<int, ProcessMeta>();
            Process[] procs = Process.GetProcesses();
            for (int i = 0; i < procs.Length; i++)
            {
                Process p = procs[i];
                try
                {
                    string path = "";
                    try { path = p.MainModule.FileName; } catch { }
                    double memMb = 0;
                    try { memMb = p.WorkingSet64 / (1024.0 * 1024.0); } catch { }
                    map[p.Id] = new ProcessMeta
                    {
                        Name = p.ProcessName,
                        Path = path,
                        MemoryMB = memMb
                    };
                }
                catch
                {
                    // 跳过已退出进程
                }
                finally
                {
                    p.Dispose();
                }
            }
            return map;
        }

        public static void ExportCsv(string filePath, List<PortEntry> entries)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Protocol,LocalAddress,LocalPort,RemoteEndpoint,State,PID,ProcessName,MemoryMB,ServiceHint,ExecutablePath");
            for (int i = 0; i < entries.Count; i++)
            {
                PortEntry e = entries[i];
                sb.AppendFormat("{0},{1},{2},{3},{4},{5},\"{6}\",{7:0.1},\"{8}\",\"{9}\"\r\n",
                    e.Protocol,
                    e.LocalAddress,
                    e.LocalPort,
                    e.RemoteEndpoint,
                    e.State,
                    e.Pid,
                    (e.ProcessName ?? "").Replace("\"", "\"\""),
                    e.MemoryMB,
                    (e.ServiceHint ?? "").Replace("\"", "\"\""),
                    (e.ProcessPath ?? "").Replace("\"", "\"\""));
            }
            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(true));
        }

        public static string ProbeTcpPort(string host, int port, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                using (var client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect(host, port, null, null);
                    bool ok = ar.AsyncWaitHandle.WaitOne(timeoutMs, false);
                    if (!ok)
                    {
                        return string.Format("连接超时 (>{0} ms) — {1}:{2} 不可达或被防火墙拦截", timeoutMs, host, port);
                    }
                    client.EndConnect(ar);
                    sw.Stop();
                    return string.Format("端口开放! {0}:{1} TCP 握手耗时 {2} ms", host, port, sw.ElapsedMilliseconds);
                }
            }
            catch (Exception ex)
            {
                sw.Stop();
                return string.Format("连接被拒绝/失败 ({0} ms): {1}", sw.ElapsedMilliseconds, ex.Message);
            }
        }
    }
}
