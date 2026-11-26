# PortRadar — 超轻量 Windows 原生端口占用透视与进程管理神器 (C#)

<p align="left">
  <a href="https://github.com/xiaoA0v0/PortRadar/releases/latest">
    <img src="https://img.shields.io/badge/Download-PortRadar.exe%20(~30%20KB)-0284c7?style=for-the-badge&logo=windows&logoColor=white" alt="Download" />
  </a>
  <img src="https://img.shields.io/badge/Language-C%23%20(WinForms%20%2B%20Win32%20iphlpapi)-7c3aed?style=for-the-badge&logo=csharp&logoColor=white" alt="C#" />
  <img src="https://img.shields.io/badge/Runtime-.NET%20Framework%204.x%20(%E7%B3%BB%E7%BB%9F%E8%87%AA%E5%B8%A6)-34d399?style=for-the-badge" alt="Zero Dependencies" />
  <img src="https://img.shields.io/badge/License-MIT-6366f1?style=for-the-badge" alt="License" />
</p>

一款仅约 **30 KB**、纯 **C# + Win32 `iphlpapi.dll`** 编写的 **Windows 原生暗黑极客风端口占用透视与进程管理工具**。直接调用系统底层内核 API 毫秒级读取全量 TCP / UDP 连接表，彻底告别反复敲 `netstat -ano | findstr` 与手动查 PID 的繁琐操作！

---

## ✨ 核心功能

- **⚡ 内核级瞬时扫描（无黑框闪烁）**：直接 P/Invoke 调用 `iphlpapi.dll` 的 `GetExtendedTcpTable` 与 `GetExtendedUdpTable`，毫秒级列出所有本机 TCP/UDP 端口、状态、远端地址、PID、进程名、内存占用与可执行文件路径。
- **🔍 实时过滤与多维度排序**：
  - 顶部一键切换 **`监听中 LISTEN`**、**`已连接 ESTAB`**、**`UDP 端口`** 与 **`全部连接`**。
  - 按 `Ctrl + F` 实时按端口号（如 `8080`）、进程名、PID、IP 或服务类型过滤；点击任意列标题支持升降序排列。
  - 自动标注 40+ 常见服务端口（SSH、HTTP/HTTPS、SMB、KMS 1688、RDP 3389、MySQL、Redis、Docker、WireGuard、Vite 等）。
- **🛠️ 一键进程与排障操作**：
  - 右键菜单 / 顶部按钮：**一键强制结束占用端口的进程**（自带系统核心进程 PID ≤ 4 安全保护）、**在资源管理器中直接定位程序目录**、复制端口号或 `taskkill` 命令。
  - **一键导出 CSV 连接快照**，方便网络排查留档。
- **📡 内置异步 TCP 端口连通性探测器**：
  - 底部自带端口测试条，输入任意本机/远程 IP 与端口即可异步测量 TCP 握手耗时（支持右键列表条目一键填入测试）。
- **🌙 暗黑极客 UI**：Tokyo Night 配色 + 双缓冲防闪烁列表 + Windows 10/11 原生深色标题栏。

---

## 🚀 使用与编译

### 方式一：直接下载成品运行
前往 [Releases 页面](https://github.com/xiaoA0v0/PortRadar/releases/latest) 下载 `PortRadar.exe`，双击直接运行（如需结束系统级或管理员权限进程，右键选择「以管理员身份运行」）。

### 方式二：零依赖 1 秒源码编译
直接利用 Windows 系统自带的 `csc.exe`，无需安装 Visual Studio：

```cmd
git clone https://github.com/xiaoA0v0/PortRadar.git
cd PortRadar
build.cmd
```

编译产物位于 `dist\PortRadar.exe`。

---

## 📁 项目结构

```text
PortRadar/
├── build.cmd             # 零依赖一键编译脚本（调用系统自带 csc.exe）
├── src/
│   ├── AssemblyInfo.cs   # 程序集版本与元数据
│   ├── NativeNet.cs      # Win32 iphlpapi.dll TCP/UDP 连接表与 DWM 深色标题栏
│   ├── PortScanner.cs    # 端口-进程关联引擎、服务标注、CSV 导出与 TCP 探测
│   ├── MainForm.cs       # Tokyo Night 暗黑极客 UI、双缓冲排序列表与交互逻辑
│   └── Program.cs        # DPI 感知、自检入口与窗体启动
├── LICENSE
└── README.md
```

---

## 📄 开源协议

本项目基于 [MIT License](./LICENSE) 开源。
