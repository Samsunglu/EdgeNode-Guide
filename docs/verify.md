[← 首页](../README.md)　/　连接验收

# 怎样判断真的接管了流量

只打开网页不能说明 WebRTC 的 UDP 也走了同一条路。先记下**预期的服务器公网 IPv4**。自建时用 Hetzner 详情页的 Primary IPv4，试用时和提供者私下核对。以下检测会把连接来源和部分浏览器信息提供给对应的检测网站。只在同意的情况下使用，避免把截图公开。

## 第一次连接按这个顺序做

1. **关掉敏感应用和旧 VPN**。如需对照，并且可以接受检测站点看见本地公网 IP，可在连接前用 [ipify](https://api.ipify.org/) 记下原网络公网 IPv4。它可能随网络变化。没有必要为了取样强行断开已在用的安全连接。
2. **启动新连接**。Windows 等到 `Connected`，Mac 核对 TUN 已经开启，iPhone 核对 VPN 扩展已启动。退出旧浏览器进程再重开，避免复用旧连接。
3. **核对 HTTPS IPv4**。重新访问 [ipify](https://api.ipify.org/)。结果要与预期 IPv4 逐个数字相同。在 Windows PowerShell 还能运行下方第一条命令。Mac 使用第二条。它们不使用 HTTP 代理设置，可以帮助确认虚拟网卡也接管了终端软件。
4. **检查 WebRTC**。Chrome 新建标签页，打开 [BrowserLeaks WebRTC](https://browserleaks.com/webrtc)。Windows 按 `Ctrl + Shift + R`，Mac 按 `⌘ + Shift + R` 强制刷新。等页面完成候选地址收集，约 10–20 秒，再读下表。iPhone 用 Safari 下拉刷新。无需开摄像头或麦克风。
5. **检查 DNS 和 IPv6**。在 [DNS Leak Test](https://www.dnsleaktest.com/) 跑一次 Extended test。再到 [BrowserLeaks IP](https://browserleaks.com/ip) 检查 IPv6。按下表判断。
6. **再做一次切网测试**。先关闭敏感应用，从 Wi‑Fi 切换到手机热点或蜂窝网络，等客户端显示稳定后重复第 3–5 步。必要时重新连接。在每一种实际使用的浏览器里单独测一遍。

**Windows PowerShell**

```powershell
curl.exe -4 --max-time 12 --noproxy "*" https://api.ipify.org
```

**Mac 终端**

```bash
curl -4 --max-time 12 --noproxy '*' https://api.ipify.org
```

## 怎样读结果

| 项目 | 符合预期 | 值得停下来查的结果 |
|---|---|---|
| 网页和终端 IPv4 | 都是预期的 VPS 地址 | 网页是 VPS，但终端仍是原宽带。可能只启用了浏览器或系统代理 |
| WebRTC Public IP、UDP 或 srflx | 只出现预期服务器地址 | 出现原宽带或蜂窝网络的公网地址。即使同时显示 VPS 也要暂停 |
| WebRTC 没有候选 | 本次没有观察到候选泄漏 | 不能据此推出 UDP 一定经过 VPS。可能被禁用、阻断或检测失败 |
| Local IP、host、mDNS | `.local` 名称、`10.x`、`192.168.x` 等属于本地信息 | 本地信息也可能用于识别设备，但与真实公网出口泄漏分开判断 |
| DNS | 预期使用的递归解析服务，例如 Cloudflare 或 Google | 出现家宽运营商时检查客户端 DNS 覆写、浏览器安全 DNS、其他网络工具。地理位置和解析服务商名称单独都不能证明具体路由 |
| IPv6 | 本配置预期没有可用的直连公网 IPv6 | 出现本地运营商的公网 IPv6，暂停使用 |

WebRTC 的 `relay` 候选可能是第三方 TURN 中继。对陌生地址先记录候选类型，再比对运营商和实际地址。归属城市数据库会出错。**“同一个省”和“同一个公网 IP”是两件不同的事。**

## 如果检测到异常

先关闭相关网页和敏感应用，再断开或恢复。断开后可能立即使用本地公网。请勿一边处理文件上传或通话一边调试。重启浏览器、退出其他代理，按对应设备教程检查 TUN、系统 VPN 和 DNS 接管，再重新验收。不要为了让结果消失而只关闭 WebRTC。

可以使用下面这份记录。只填写相同、不同、未观察到、无法确认等描述，避免粘贴完整 IP、密钥或配置文件。

```text
Device and OS:
App / version:
Network: Wi-Fi / hotspot / cellular
HTTPS exit matches server:
Terminal exit matches server:
WebRTC public candidates:
Home ISP DNS observed:
Public IPv6 observed:
After switching networks:
First error message (redacted):
```

一次成功仅说明当前设备、当前网络、当前时刻的结果。系统升级、换内核、从睡眠恢复或切换网络之后都值得复测。断线测试仅限无敏感业务的场景。手动点 Disconnect 会主动恢复普通网络，不能用来验证意外断线阻断。
