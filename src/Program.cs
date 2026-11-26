using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace PortRadar
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0 &&
                (string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(args[0], "/test", StringComparison.OrdinalIgnoreCase)))
            {
                return RunSelfTest();
            }

            try { NativeNet.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        private static int RunSelfTest()
        {
            List<PortEntry> list = PortScanner.CaptureSnapshot();
            int listen = 0, estab = 0, udp = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].State == "LISTEN") listen++;
                else if (list[i].State == "ESTABLISHED") estab++;
                else if (list[i].State == "UDP") udp++;
            }
            Console.WriteLine("PortRadar Self-Test OK");
            Console.WriteLine("  Total Endpoints : {0} (LISTEN={1}, ESTABLISHED={2}, UDP={3})", list.Count, listen, estab, udp);
            int shown = 0;
            for (int i = 0; i < list.Count && shown < 5; i++)
            {
                if (list[i].State == "LISTEN")
                {
                    Console.WriteLine("  LISTEN :{0,-6} PID={1,-6} {2} {3}",
                        list[i].LocalPort, list[i].Pid, list[i].ProcessName, list[i].ServiceHint);
                    shown++;
                }
            }
            return 0;
        }
    }
}
