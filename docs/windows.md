[← 首页](../README.md)　/　Windows 11 x64　/　**未经测试**

# 在 Windows 上使用 EdgeNode

请在电脑前操作。连接会影响整台电脑的网络，远程桌面可能掉线。先保存工作并关闭需要保密的应用。没有管理员权限的受管电脑应联系管理员。所有安装器和按钮都使用英文。

<a id="trial"></a>
## A　已有私有试用包

只需要私下收到的 `EdgeNode-Windows.zip` 或 `EdgeNode-Windows-Offline.zip`。两者任选一个。**不要把安装包、解压目录或截图发到 GitHub**。安装器内含个人授权。

1. 右键 ZIP，选择“全部提取”，选择本机磁盘上的一个新文件夹。不要在 ZIP 预览里运行程序。首次在线安装要从 GitHub 下载内核。离线版会多一个以 `mihomo-windows` 开头的 ZIP，保持原名，无需解压。
2. 核对发送者提供的安装器 SHA-256。可在 `Install.exe` 所在文件夹地址栏输入 `powershell`，回车后运行 `Get-FileHash .\Install.exe -Algorithm SHA256`。不同、来源不明或电脑策略阻止运行时就停下，重新核实来源。安装器没有商业代码签名，不要关闭 Defender 或系统安全检查。
3. 直接跳到下方 [C　安装和连接](#connect)。无需执行自建步骤，无需提前安装 Clash Verge 或导入 YAML。

<a id="own"></a>
## B　改用自己的 Hetzner 服务器

先完成[服务端安装](server.md)。从试用迁移时，先关闭敏感应用，点桌面 **EdgeNode → Disconnect** 断开旧连接。使用自己当前网络的公网 IPv4 管理新服务器。若 SSH 超时，检查云防火墙 TCP 22 的来源。

**本机 · PowerShell**　如需重开窗口，先到仓库根目录，把下面示例 IP 换成自己的服务器 IPv4。已经下载过配置的情况下，先将旧文件转移到私密备份位置，避免覆盖。

```powershell
$VPS = "203.0.113.10"
$KEY = "$HOME\.ssh\edgenode"
New-Item -ItemType Directory -Force "$HOME\.edgenode" | Out-Null
scp -i "$KEY" -o IdentitiesOnly=yes "root@${VPS}:/opt/edgenode/clients/windows.yaml" "$HOME\.edgenode\windows.yaml"
```

1. 确认传输显示 100%。在资源管理器进入项目里的 `windows`，双击 **Build.cmd**，以普通用户身份构建。它从 `%USERPROFILE%\.edgenode` 读配置，调用本机 .NET Framework 4.8 的 64 位 C# 编译器，无需 Visual Studio。
2. 成功时自动打开 `.edgenode\Build-数字-数字`，里面有 `Install.exe` 和 `README.txt`。它们只属于你。失败则停下，别运行残缺的安装包，也不要从网上下载来路不明的编译器。
3. 运行新生成的安装器。如果电脑已装试用版，请选 **Repair installation** 替换本机配置。切换后重新检查公网地址是否已变为你自己的服务器。确认完成后删除旧的试用 ZIP 和解压目录，通知原服务器管理员撤销试用授权。

<a id="connect"></a>
## C　安装和连接

1. 双击 `Install.exe`，选择 **Install** 或 **Repair installation**。安装器会查找同目录的官方内核 ZIP，找不到就联网下载。两种路径都校验 SHA-256。安装阶段可以保留原来的联网工具以便下载。
2. 核实 Windows 权限提示对应刚刚运行的程序，再同意。等到 **Ready to connect**。会打开桌面上的 **EdgeNode** 文件夹。这一步只安装，没有开始接管流量。
3. 现在完整退出旧 VPN、代理客户端和实际运行的内核。如果运行过 GFW Killer，先在它自己的菜单关闭代理并退出，留意 ShadowQUIC 是否仍在运行。找不到旧程序时，关闭敏感应用并重启，确认旧客户端没有自动重连。若仍提示 `Another proxy engine`，先定位旧客户端。不要随意结束陌生系统进程。之前启用过 NetworkGuard 的，先用原工具解除。不要叠加旧版加固脚本。
4. 打开桌面 **EdgeNode**，双击 **Connect**，同意权限提示。等到明确出现 **Connected** 再关闭窗口。只有出现这个结果，才表示当时检测到预期的公网 IPv4。**Not verified** 或 **Disconnected** 都按未连接处理。
5. 重新打开 Chrome，完成[出口与 WebRTC 检查](verify.md)。如果是试用，请通过私下渠道向提供者核对预期出口。不要只根据地理位置判断。

| 桌面按钮 | 做什么 |
|---|---|
| Connect | 启动隧道。已有会话时检查当前状态 |
| Status | 检查内核、规则数量、网卡、DNS、抽样路由和 HTTPS IPv4 出口 |
| Disconnect | 停止本工具的内核，撤销本工具的限制，允许普通网络 |
| Emergency Recovery | 用于故障恢复，执行与断开相同的清理，不要求服务器在线 |

**保护范围**　启动时先临时限制普通出站连接，只为指定内核到本机配置的服务器 TCP 443、回环、DHCP 和选定虚拟网卡安排例外。验证通过后保留本次 Windows 会话的规则。若内核意外退出，设计上会继续阻止普通直连。初次连接失败会尝试回滚，可能立即恢复直连。手动断开、重启系统或停止系统筛选服务后不再依靠这层保护。它没有开机自启，也不持续监视每一条现有连接。参考 [Windows 筛选对象生命周期](https://learn.microsoft.com/en-us/windows/win32/fwp/object-management)。

## 常见问题

| 屏幕提示或现象 | 可以做什么 |
|---|---|
| Download failed | 从 [Mihomo 官方发布页](https://github.com/MetaCubeX/mihomo/releases/tag/v1.19.35) 取得 [原始 x64 内核 ZIP](https://github.com/MetaCubeX/mihomo/releases/download/v1.19.35/mihomo-windows-amd64-v1-v1.19.35.zip)，把它原样放到 `Install.exe` 旁边，再运行安装器 |
| Engine ZIP verification failed | 不要重命名其他版本。核对 `README.txt` 中的 SHA-256，重新获取正确原件 |
| Adapter / DNS / routes 或 WFP 报错 | 退出旧客户端，点 Emergency Recovery，再重启电脑。仍失败就记录错误码和系统版本，停止试用 |
| Unexpected exit / Could not verify | 暂停联网业务，检查服务器状态与配置是否对应。检测依赖 ipify 或 ipinfo 可用。勿把验证失败当成功 |
| 无法联网 | 先关敏感应用，再双击 Emergency Recovery。没有快捷方式就直接打开 `C:\Program Files\EdgeNode\EdgeNode.exe`，选择 Emergency Recovery。仍未恢复时重启 |
| 想卸载 | 先 Disconnect，再打开原安装器选择 Remove。手动清理下载的私有包、解压目录和不需要的本地配置 |

本工具不自动修改系统时区、浏览器设置、系统代理或永久禁用 IPv6。它也不会撤销其他工具已做的改动。
