[← 首页](../README.md)　/　Apple 设备

# MacBook 和 iPhone

先完成[新服务器部署](server.md)。以下文件要通过自己的 SSH 连接下载，不能直接使用 GitHub 上的模板。示例地址 `203.0.113.10` 要换成自己的服务器 IPv4。如有同名旧文件，先移动到安全位置备份。

<a id="mac"></a>
## MacBook · 已测试

**本机 · Mac 终端**

```bash
VPS=203.0.113.10
KEY="$HOME/.ssh/edgenode"
mkdir -p "$HOME/.edgenode"
chmod 700 "$HOME/.edgenode"
scp -i "$KEY" -o IdentitiesOnly=yes "root@${VPS}:/opt/edgenode/clients/macos.yaml" "$HOME/.edgenode/macos.yaml"
chmod 600 "$HOME/.edgenode/macos.yaml"
open "$HOME/.edgenode"
```

1. 在“关于本机”查看芯片，从 [Clash Verge Rev 的官方 Release](https://github.com/clash-verge-rev/clash-verge-rev/releases/latest) 下载对应的 macOS 文件。Apple 芯片选 arm64 / aarch64，Intel 选 x64。将应用放进“应用程序”。不要从第三方下载配置转换器。
2. 退出之前使用的 VPN。打开 Clash Verge Rev，进入订阅或配置页，新建本地文件配置，导入刚下载的 `macos.yaml` 并选中。如果文件选择器看不见隐藏文件夹，按 `⌘⇧G`，输入 `~/.edgenode`。
3. 在设置中安装并启用 **Service Mode（服务模式）**。核对应用来源后，按系统提示授权。启用 **TUN Mode（虚拟网卡）** 及其自动设置系统 DNS 选项。避免叠加另一款系统 VPN。
4. 将 **System Proxy（系统代理）**、**DNS Override（DNS 覆写）** 关闭。保持 IPv6 总开关开启，让配置内的 IPv6 拒绝规则有机会接管流量。混合端口为 `7890`，局域网共享关闭。模式选 **Rule（规则）**，节点组选 `VPS-Exit → VPS-Reality`。
5. 在运行时配置中核对 `tun.enable`、`auto-route` 和 `strict-route` 为 `true`，`dns.ipv6` 为 `false`，最后一条为 `MATCH,VPS-Exit`。客户端不同版本名称会变，优先核对实际运行配置。运行时配置包含凭据，不要截图公开。
6. 重新打开浏览器，完成[验收](verify.md)。若浏览器正常而下方终端仍显示原出口，先检查服务模式和 TUN。

```bash
curl -4 --max-time 12 --noproxy '*' https://api.ipify.org
echo
route -n get 1.1.1.1 | grep interface
scutil --dns | grep nameserver
```

第一条应显示服务器 IPv4。第二条通常显示 `utun` 接口，但其他系统服务也能建立这种接口。第三条只反映当前解析器清单，单独出现本地地址不能证明请求已经发给本地运营商。结合网页 DNS 测试判断。

**恢复**　退出敏感应用，关闭 TUN，然后退出客户端。若之前手动设置过 DNS，按连接前记录还原对应网络服务的 DNS。不要清空受公司管理的 DNS 设置。关掉 TUN 后普通网络可能马上恢复。

<a id="iphone"></a>
## iPhone · 已测试

iPhone 使用自己的 `iphone.json`，不要导入电脑的 YAML。先在有 SSH 管理密钥的电脑上执行下面对应的一组命令。

**本机 · Mac 终端**

```bash
VPS=203.0.113.10
KEY="$HOME/.ssh/edgenode"
mkdir -p "$HOME/.edgenode"
chmod 700 "$HOME/.edgenode"
scp -i "$KEY" -o IdentitiesOnly=yes "root@${VPS}:/opt/edgenode/clients/iphone.json" "$HOME/.edgenode/iphone.json"
chmod 600 "$HOME/.edgenode/iphone.json"
open "$HOME/.edgenode"
```

**本机 · Windows PowerShell**

```powershell
$VPS = "203.0.113.10"
$KEY = "$HOME\.ssh\edgenode"
New-Item -ItemType Directory -Force "$HOME\.edgenode" | Out-Null
scp -i "$KEY" -o IdentitiesOnly=yes "root@${VPS}:/opt/edgenode/clients/iphone.json" "$HOME\.edgenode\iphone.json"
explorer.exe "$HOME\.edgenode"
```

1. 用 iPhone 打开 [sing-box 官方 Apple 客户端页面](https://sing-box.sagernet.org/clients/apple/)，从官方入口安装可用的 iOS 客户端。先确认所在地区可取得该客户端。若只有旧版客户端，核对其内核是否支持本配置。
2. Mac 可用 AirDrop 发到自己的 iPhone。Windows 可通过可信的加密文件传输工具，或使用 iPhone 能读取的个人外接存储。核对接收设备，保存到“文件 → 我的 iPhone”。不要使用公开网盘链接、在线订阅转换或公共二维码。
3. 在 sing-box 的 Profiles / 配置页面，点添加，选择本地文件导入 `iphone.json`，名称填 `EdgeNode`，保存并选中。若提示格式错误，先检查文件名和版本，别把服务端 `config.json` 导入手机。
4. 在扩展或 VPN 设置里检查 **Include All Networks（包含所有网络）**、按需连接以及局域网、蜂窝、推送等例外。需要全网络接管时开启包含所有网络，保留模板里的 `gvisor`。按需连接方便重连，也可能在手动断开后自动恢复。
5. 退出旧 VPN，启动当前配置。核实应用后授权添加 VPN 配置。用 Safari 在 Wi‑Fi 下验收，再关闭 Wi‑Fi 切换到蜂窝网络，等 VPN 重新连接后复测。两边都要对照服务器公网 IPv4。
6. 确认配置能重启并重新连接后，安全清理中转文件。确保留下可恢复的受保护备份。更换客户端或系统升级后重新验收。

**恢复**　先关闭按需连接，再停止 VPN。如需彻底卸载，在 iOS 设置的“VPN 与设备管理”中只移除自己创建的对应配置。断开后蜂窝网络或 Wi‑Fi 将直接联网。

[下一步，验证公网出口、WebRTC 和 DNS →](verify.md)
