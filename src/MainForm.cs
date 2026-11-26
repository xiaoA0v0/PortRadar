using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace PortRadar
{
    /// <summary>启用双缓冲的 ListView，自动刷新时彻底消除闪烁。</summary>
    internal sealed class BufferedListView : ListView
    {
        public BufferedListView()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }
    }

    /// <summary>PortRadar 暗黑极客风主窗体。</summary>
    internal sealed class MainForm : Form
    {
        // Tokyo Night 暗黑主题色板
        private static readonly Color BgRoot = ColorTranslator.FromHtml("#0B101B");
        private static readonly Color BgPanel = ColorTranslator.FromHtml("#121A2B");
        private static readonly Color BgInput = ColorTranslator.FromHtml("#1A243B");
        private static readonly Color BorderCol = ColorTranslator.FromHtml("#263452");
        private static readonly Color TextMain = ColorTranslator.FromHtml("#E2E8F0");
        private static readonly Color TextMuted = ColorTranslator.FromHtml("#8B9BB8");
        private static readonly Color AccentBlue = ColorTranslator.FromHtml("#38BDF8");
        private static readonly Color AccentGreen = ColorTranslator.FromHtml("#34D399");
        private static readonly Color AccentAmber = ColorTranslator.FromHtml("#FBBF24");
        private static readonly Color AccentRed = ColorTranslator.FromHtml("#F87171");
        private static readonly Color AccentPurple = ColorTranslator.FromHtml("#A78BFA");

        private readonly BufferedListView _list;
        private readonly TextBox _txtSearch;
        private readonly Button _btnAll;
        private readonly Button _btnListen;
        private readonly Button _btnEstab;
        private readonly Button _btnUdp;
        private readonly CheckBox _chkAuto;
        private readonly Label _lblStatus;
        private readonly Label _lblSummary;
        private readonly TextBox _txtProbeHost;
        private readonly TextBox _txtProbePort;
        private readonly Label _lblProbeResult;
        private readonly System.Windows.Forms.Timer _refreshTimer;

        private List<PortEntry> _allEntries = new List<PortEntry>();
        private List<PortEntry> _filteredEntries = new List<PortEntry>();
        private string _activeFilter = "LISTEN"; // 默认打开直接看最有用的 LISTEN 监听端口
        private int _sortColumn = 2;             // 默认按端口排序
        private bool _sortAsc = true;

        public MainForm()
        {
            Text = "PortRadar v1.0 — Windows 端口占用透视与进程管理神器";
            Size = new Size(1060, 660);
            MinimumSize = new Size(860, 520);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgRoot;
            ForeColor = TextMain;
            Font = new Font("Microsoft YaHei UI", 9.0f);

            // ==================== 1. 顶部工具栏 ====================
            var topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 102,
                BackColor = BgPanel,
                Padding = new Padding(14, 10, 14, 8)
            };

            var lblTitle = new Label
            {
                Text = "PortRadar · 端口与连接实时透视器",
                Font = new Font("Microsoft YaHei UI", 12.0f, FontStyle.Bold),
                ForeColor = AccentBlue,
                Location = new Point(14, 10),
                AutoSize = true
            };
            topPanel.Controls.Add(lblTitle);

            _lblSummary = new Label
            {
                Text = "正在扫描本机 TCP / UDP 端口...",
                Font = new Font("Consolas", 9.0f),
                ForeColor = TextMuted,
                Location = new Point(320, 15),
                AutoSize = true
            };
            topPanel.Controls.Add(_lblSummary);

            // 右上角动作按钮
            var btnRefresh = CreateFlatButton("刷新 (F5)", new Point(740, 10), 86, AccentBlue);
            btnRefresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnRefresh.Click += delegate { RefreshData(); };
            topPanel.Controls.Add(btnRefresh);

            var btnExport = CreateFlatButton("导出 CSV", new Point(834, 10), 88, AccentGreen);
            btnExport.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnExport.Click += OnExportCsv;
            topPanel.Controls.Add(btnExport);

            var btnKillTop = CreateFlatButton("结束进程", new Point(930, 10), 92, AccentRed);
            btnKillTop.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnKillTop.Click += delegate { KillSelectedProcess(); };
            topPanel.Controls.Add(btnKillTop);

            // 第二行：过滤标签 + 搜索框 + 自动刷新
            _btnListen = CreateFilterButton("监听中 LISTEN", "LISTEN", new Point(14, 52), 116);
            _btnEstab = CreateFilterButton("已连接 ESTAB", "ESTABLISHED", new Point(136, 52), 112);
            _btnUdp = CreateFilterButton("UDP 端口", "UDP", new Point(254, 52), 86);
            _btnAll = CreateFilterButton("全部连接", "ALL", new Point(346, 52), 84);
            topPanel.Controls.Add(_btnListen);
            topPanel.Controls.Add(_btnEstab);
            topPanel.Controls.Add(_btnUdp);
            topPanel.Controls.Add(_btnAll);

            var lblSearch = new Label
            {
                Text = "筛选:",
                ForeColor = TextMuted,
                Location = new Point(448, 57),
                AutoSize = true
            };
            topPanel.Controls.Add(lblSearch);

            _txtSearch = new TextBox
            {
                Location = new Point(488, 54),
                Width = 280,
                BackColor = BgInput,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9.5f)
            };
            _txtSearch.TextChanged += delegate { ApplyFilterAndRender(); };
            topPanel.Controls.Add(_txtSearch);

            _chkAuto = new CheckBox
            {
                Text = "每 3 秒自动刷新",
                ForeColor = TextMuted,
                Checked = true,
                AutoSize = true,
                Location = new Point(786, 56)
            };
            _chkAuto.CheckedChanged += delegate { _refreshTimer.Enabled = _chkAuto.Checked; };
            topPanel.Controls.Add(_chkAuto);

            // ==================== 2. 底部 TCP 端口探测工具条 + 状态栏 ====================
            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 68,
                BackColor = BgPanel,
                Padding = new Padding(14, 8, 14, 6)
            };

            var lblProbe = new Label
            {
                Text = "TCP 端口连通探测:",
                ForeColor = AccentBlue,
                Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold),
                Location = new Point(14, 12),
                AutoSize = true
            };
            bottomPanel.Controls.Add(lblProbe);

            _txtProbeHost = new TextBox
            {
                Text = "127.0.0.1",
                Location = new Point(146, 9),
                Width = 155,
                BackColor = BgInput,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9.2f)
            };
            bottomPanel.Controls.Add(_txtProbeHost);

            var lblColon = new Label { Text = ":", ForeColor = TextMuted, Location = new Point(304, 12), AutoSize = true };
            bottomPanel.Controls.Add(lblColon);

            _txtProbePort = new TextBox
            {
                Text = "80",
                Location = new Point(316, 9),
                Width = 64,
                BackColor = BgInput,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9.2f)
            };
            bottomPanel.Controls.Add(_txtProbePort);

            var btnProbe = CreateFlatButton("立即探测", new Point(388, 8), 84, AccentBlue);
            btnProbe.Height = 25;
            btnProbe.Click += OnProbePort;
            bottomPanel.Controls.Add(btnProbe);

            _lblProbeResult = new Label
            {
                Text = "输入目标 IP/域名与端口，快速检测远程或本机端口是否开放",
                ForeColor = TextMuted,
                Location = new Point(484, 12),
                AutoSize = true,
                Font = new Font("Consolas", 8.8f)
            };
            bottomPanel.Controls.Add(_lblProbeResult);

            _lblStatus = new Label
            {
                Text = "提示：点击列标题可排序 · 右键任意行可结束进程、打开程序所在目录或复制详情",
                ForeColor = TextMuted,
                Location = new Point(14, 42),
                AutoSize = true,
                Font = new Font("Microsoft YaHei UI", 8.2f)
            };
            bottomPanel.Controls.Add(_lblStatus);

            // ==================== 3. 中央端口与进程列表 ====================
            _list = new BufferedListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = false,
                BorderStyle = BorderStyle.None,
                BackColor = BgRoot,
                ForeColor = TextMain,
                Font = new Font("Consolas", 9.2f),
                HideSelection = false,
                MultiSelect = false
            };

            _list.Columns.Add("协议", 58);
            _list.Columns.Add("本地地址", 118);
            _list.Columns.Add("端口", 72);
            _list.Columns.Add("状态", 104);
            _list.Columns.Add("PID", 66);
            _list.Columns.Add("进程名称", 150);
            _list.Columns.Add("内存", 76);
            _list.Columns.Add("常见服务", 112);
            _list.Columns.Add("远端地址", 140);
            _list.Columns.Add("可执行文件路径", 320);

            _list.ColumnClick += OnColumnClick;
            _list.DoubleClick += delegate { OpenSelectedProcessFolder(); };
            _list.SelectedIndexChanged += OnRowSelected;
            _list.ContextMenuStrip = BuildContextMenu();

            Controls.Add(_list);
            Controls.Add(topPanel);
            Controls.Add(bottomPanel);

            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.F5) { RefreshData(); ke.Handled = true; }
                else if (ke.Control && ke.KeyCode == Keys.F) { _txtSearch.Focus(); _txtSearch.SelectAll(); ke.Handled = true; }
            };

            _refreshTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            _refreshTimer.Tick += delegate { RefreshData(); };
            _refreshTimer.Start();

            UpdateFilterButtonsStyle();
            RefreshData();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            NativeNet.TryEnableDarkTitleBar(Handle);
        }

        private Button CreateFlatButton(string text, Point loc, int width, Color accent)
        {
            var btn = new Button
            {
                Text = text,
                Location = loc,
                Size = new Size(width, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(26, 37, 59),
                ForeColor = accent,
                Cursor = Cursors.Hand,
                Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold)
            };
            btn.FlatAppearance.BorderColor = BorderCol;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(38, 54, 86);
            return btn;
        }

        private Button CreateFilterButton(string text, string filterKey, Point loc, int width)
        {
            var btn = CreateFlatButton(text, loc, width, TextMuted);
            btn.Tag = filterKey;
            btn.Click += delegate
            {
                _activeFilter = filterKey;
                UpdateFilterButtonsStyle();
                ApplyFilterAndRender();
            };
            return btn;
        }

        private void UpdateFilterButtonsStyle()
        {
            Button[] btns = new Button[] { _btnListen, _btnEstab, _btnUdp, _btnAll };
            for (int i = 0; i < btns.Length; i++)
            {
                bool active = string.Equals((string)btns[i].Tag, _activeFilter, StringComparison.Ordinal);
                btns[i].BackColor = active ? Color.FromArgb(14, 72, 112) : Color.FromArgb(24, 34, 54);
                btns[i].ForeColor = active ? Color.White : TextMuted;
                btns[i].FlatAppearance.BorderColor = active ? AccentBlue : BorderCol;
            }
        }

        private ContextMenuStrip BuildContextMenu()
        {
            var menu = new ContextMenuStrip();
            menu.BackColor = BgPanel;
            menu.ForeColor = TextMain;

            var miKill = new ToolStripMenuItem("结束该进程 (Kill Process)");
            miKill.ForeColor = AccentRed;
            miKill.Click += delegate { KillSelectedProcess(); };
            menu.Items.Add(miKill);

            var miOpen = new ToolStripMenuItem("在资源管理器中定位程序");
            miOpen.Click += delegate { OpenSelectedProcessFolder(); };
            menu.Items.Add(miOpen);

            menu.Items.Add(new ToolStripSeparator());

            var miCopyPort = new ToolStripMenuItem("复制端口号");
            miCopyPort.Click += delegate
            {
                PortEntry e = GetSelectedEntry();
                if (e != null) CopyToClipboard(e.LocalPort.ToString(), "已复制端口 " + e.LocalPort);
            };
            menu.Items.Add(miCopyPort);

            var miCopyCmd = new ToolStripMenuItem("复制 taskkill 命令行");
            miCopyCmd.Click += delegate
            {
                PortEntry e = GetSelectedEntry();
                if (e != null) CopyToClipboard("taskkill /F /PID " + e.Pid, "已复制 taskkill 命令");
            };
            menu.Items.Add(miCopyCmd);

            var miProbeThis = new ToolStripMenuItem("填入下方端口探测框并测试");
            miProbeThis.Click += delegate
            {
                PortEntry e = GetSelectedEntry();
                if (e != null)
                {
                    _txtProbeHost.Text = (e.LocalAddress == "0.0.0.0") ? "127.0.0.1" : e.LocalAddress;
                    _txtProbePort.Text = e.LocalPort.ToString();
                    OnProbePort(this, EventArgs.Empty);
                }
            };
            menu.Items.Add(miProbeThis);

            return menu;
        }

        private void CopyToClipboard(string text, string feedback)
        {
            try
            {
                Clipboard.SetText(text);
                _lblStatus.Text = feedback;
                _lblStatus.ForeColor = AccentGreen;
            }
            catch { }
        }

        private PortEntry GetSelectedEntry()
        {
            if (_list.SelectedItems.Count == 0) return null;
            return _list.SelectedItems[0].Tag as PortEntry;
        }

        private void OnRowSelected(object sender, EventArgs e)
        {
            PortEntry entry = GetSelectedEntry();
            if (entry == null) return;
            _lblStatus.ForeColor = TextMuted;
            _lblStatus.Text = string.Format("选中: [{0}] {1}:{2} | PID {3} ({4}) | {5}",
                entry.Protocol, entry.LocalAddress, entry.LocalPort, entry.Pid, entry.ProcessName,
                string.IsNullOrEmpty(entry.ProcessPath) ? "系统受保护进程或无路径权限" : entry.ProcessPath);
        }

        private void RefreshData()
        {
            try
            {
                _allEntries = PortScanner.CaptureSnapshot();
                int listenCnt = 0, estabCnt = 0, udpCnt = 0;
                for (int i = 0; i < _allEntries.Count; i++)
                {
                    string st = _allEntries[i].State;
                    if (st == "LISTEN") listenCnt++;
                    else if (st == "ESTABLISHED") estabCnt++;
                    else if (st == "UDP") udpCnt++;
                }
                _lblSummary.Text = string.Format("LISTEN: {0}  |  ESTAB: {1}  |  UDP: {2}  |  总计: {3}  ({4:HH:mm:ss})",
                    listenCnt, estabCnt, udpCnt, _allEntries.Count, DateTime.Now);
                ApplyFilterAndRender();
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "刷新失败: " + ex.Message;
                _lblStatus.ForeColor = AccentRed;
            }
        }

        private void ApplyFilterAndRender()
        {
            string q = (_txtSearch.Text ?? "").Trim().ToLowerInvariant();
            PortEntry prevSelected = GetSelectedEntry();
            string prevKey = prevSelected != null
                ? (prevSelected.Protocol + ":" + prevSelected.LocalPort + ":" + prevSelected.Pid + ":" + prevSelected.RemoteEndpoint)
                : null;

            _filteredEntries = new List<PortEntry>();
            for (int i = 0; i < _allEntries.Count; i++)
            {
                PortEntry e = _allEntries[i];
                if (_activeFilter != "ALL" && !string.Equals(e.State, _activeFilter, StringComparison.Ordinal))
                    continue;

                if (q.Length > 0)
                {
                    bool hit = e.LocalPort.ToString().IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               e.Pid.ToString().IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               (e.ProcessName ?? "").ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) >= 0 ||
                               (e.LocalAddress ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               (e.RemoteEndpoint ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               (e.ServiceHint ?? "").ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) >= 0 ||
                               (e.ProcessPath ?? "").ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) >= 0;
                    if (!hit) continue;
                }
                _filteredEntries.Add(e);
            }

            SortFilteredEntries();

            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                for (int i = 0; i < _filteredEntries.Count; i++)
                {
                    PortEntry e = _filteredEntries[i];
                    var item = new ListViewItem(e.Protocol) { Tag = e, UseItemStyleForSubItems = false };
                    item.ForeColor = e.Protocol == "TCP" ? AccentBlue : AccentPurple;
                    item.BackColor = (i % 2 == 0) ? BgRoot : Color.FromArgb(14, 21, 35);

                    AddSub(item, e.LocalAddress, TextMain);
                    AddSub(item, e.LocalPort.ToString(), AccentAmber);

                    Color stateColor = e.State == "LISTEN" ? AccentGreen
                        : (e.State == "ESTABLISHED" ? AccentBlue : (e.State == "UDP" ? AccentPurple : TextMuted));
                    AddSub(item, e.State, stateColor);
                    AddSub(item, e.Pid.ToString(), TextMuted);
                    AddSub(item, e.ProcessName, TextMain);
                    AddSub(item, e.MemoryMB > 0.1 ? string.Format("{0:0.1} MB", e.MemoryMB) : "-", TextMuted);
                    AddSub(item, e.ServiceHint, AccentGreen);
                    AddSub(item, e.RemoteEndpoint, TextMuted);
                    AddSub(item, e.ProcessPath, TextMuted);

                    _list.Items.Add(item);

                    if (prevKey != null)
                    {
                        string curKey = e.Protocol + ":" + e.LocalPort + ":" + e.Pid + ":" + e.RemoteEndpoint;
                        if (curKey == prevKey) item.Selected = true;
                    }
                }
            }
            finally
            {
                _list.EndUpdate();
            }
        }

        private static void AddSub(ListViewItem parent, string text, Color fore)
        {
            parent.SubItems.Add(new ListViewItem.ListViewSubItem(parent, text ?? "", fore, parent.BackColor, parent.Font));
        }

        private void OnColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (_sortColumn == e.Column) _sortAsc = !_sortAsc;
            else { _sortColumn = e.Column; _sortAsc = true; }
            ApplyFilterAndRender();
        }

        private void SortFilteredEntries()
        {
            int col = _sortColumn;
            int dir = _sortAsc ? 1 : -1;
            _filteredEntries.Sort(delegate(PortEntry a, PortEntry b)
            {
                int cmp;
                switch (col)
                {
                    case 0: cmp = string.Compare(a.Protocol, b.Protocol, StringComparison.Ordinal); break;
                    case 1: cmp = string.Compare(a.LocalAddress, b.LocalAddress, StringComparison.Ordinal); break;
                    case 2: cmp = a.LocalPort.CompareTo(b.LocalPort); break;
                    case 3: cmp = string.Compare(a.State, b.State, StringComparison.Ordinal); break;
                    case 4: cmp = a.Pid.CompareTo(b.Pid); break;
                    case 5: cmp = string.Compare(a.ProcessName, b.ProcessName, StringComparison.OrdinalIgnoreCase); break;
                    case 6: cmp = a.MemoryMB.CompareTo(b.MemoryMB); break;
                    case 7: cmp = string.Compare(a.ServiceHint, b.ServiceHint, StringComparison.OrdinalIgnoreCase); break;
                    case 8: cmp = string.Compare(a.RemoteEndpoint, b.RemoteEndpoint, StringComparison.Ordinal); break;
                    default: cmp = string.Compare(a.ProcessPath, b.ProcessPath, StringComparison.OrdinalIgnoreCase); break;
                }
                return cmp * dir;
            });
        }

        private void KillSelectedProcess()
        {
            PortEntry entry = GetSelectedEntry();
            if (entry == null)
            {
                MessageBox.Show(this, "请先在列表中选中一个要结束的进程。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (entry.Pid <= 4)
            {
                MessageBox.Show(this, "该条目属于 Windows 核心系统进程（PID " + entry.Pid + "），不允许结束。", "安全保护", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult dr = MessageBox.Show(
                this,
                string.Format("确定要强制结束进程 [{0}] (PID: {1}，占用端口 {2}) 吗？", entry.ProcessName, entry.Pid, entry.LocalPort),
                "确认结束进程",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (dr != DialogResult.Yes) return;

            try
            {
                using (Process proc = Process.GetProcessById(entry.Pid))
                {
                    proc.Kill();
                    proc.WaitForExit(1500);
                }
                _lblStatus.ForeColor = AccentGreen;
                _lblStatus.Text = string.Format("已成功结束进程 {0} (PID {1})", entry.ProcessName, entry.Pid);
                RefreshData();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "结束进程失败（可能需要右键以管理员身份运行 PortRadar）：\n" + ex.Message,
                    "操作失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenSelectedProcessFolder()
        {
            PortEntry entry = GetSelectedEntry();
            if (entry == null) return;
            if (string.IsNullOrEmpty(entry.ProcessPath) || !File.Exists(entry.ProcessPath))
            {
                _lblStatus.ForeColor = AccentAmber;
                _lblStatus.Text = "无法获取该进程的可执行文件路径（可能需要管理员权限）";
                return;
            }
            try
            {
                Process.Start("explorer.exe", "/select,\"" + entry.ProcessPath + "\"");
            }
            catch { }
        }

        private void OnExportCsv(object sender, EventArgs e)
        {
            using (var sfd = new SaveFileDialog())
            {
                sfd.Title = "导出端口连接快照为 CSV";
                sfd.Filter = "CSV 表格 (*.csv)|*.csv";
                sfd.FileName = string.Format("PortRadar_{0:yyyyMMdd_HHmmss}.csv", DateTime.Now);
                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    PortScanner.ExportCsv(sfd.FileName, _filteredEntries);
                    _lblStatus.ForeColor = AccentGreen;
                    _lblStatus.Text = string.Format("已导出 {0} 条记录至 {1}", _filteredEntries.Count, sfd.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "导出失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnProbePort(object sender, EventArgs e)
        {
            string host = (_txtProbeHost.Text ?? "").Trim();
            int port;
            if (host.Length == 0 || !int.TryParse((_txtProbePort.Text ?? "").Trim(), out port) || port < 1 || port > 65535)
            {
                _lblProbeResult.ForeColor = AccentRed;
                _lblProbeResult.Text = "请输入合法的主机地址和端口号 (1~65535)";
                return;
            }

            _lblProbeResult.ForeColor = AccentAmber;
            _lblProbeResult.Text = string.Format("正在探测 {0}:{1} ...", host, port);

            ThreadPool.QueueUserWorkItem(delegate
            {
                string res = PortScanner.ProbeTcpPort(host, port, 2000);
                if (!IsDisposed)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _lblProbeResult.ForeColor = res.StartsWith("端口开放") ? AccentGreen : AccentRed;
                        _lblProbeResult.Text = res;
                    });
                }
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _refreshTimer.Stop();
                _refreshTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
