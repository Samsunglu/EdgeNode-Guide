[← 首页](../README.md)　/　故障处理与维护

# 如何排障，怎样安全停用

这里假定你管理的是按本教程新建的服务器。用试用包时，只操作自己的客户端。服务器状态和撤销授权交给服务器所有者处理。

## 先定位失败的环节

| 现象 | 建议按顺序检查 |
|---|---|
| SSH 超时 | 主机已开机、Primary IPv4 正确、防火墙已关联、TCP 22 的来源包含管理电脑当前公网地址。切换 VPN 后这个地址可能变化 |
| Permission denied (publickey) | 用户名为 `root`，`-i` 指向私钥，新建主机时选中了配对的公钥。新加到控制台的密钥通常不会自动写进已有主机 |
| 主机密钥指纹不一致 | 暂停，先通过 Hetzner 核实主机身份和重装记录。不要关闭校验或直接删除整份 known_hosts |
| Clock not synchronized | 在服务器查看 `timedatectl status`。打开 `timedatectl set-ntp true`，等同步后重试。校时无需修改设备时区 |
| Docker 安装失败 | 确认是新装 Ubuntu 24.04 x86-64，等待 cloud-init 和系统更新完成。签名不匹配应核实官方签名，别跳过校验 |
| Docker pull / check 失败 | 核对官方镜像标签、GitHub Container Registry 可达性、时钟、磁盘和模板版本。失败若发生在临时目录阶段，不会覆盖正式配置 |
| 服务器 READY，客户端连不上 | 核对 TCP 443 云防火墙来源、主机本地防火墙、两端时钟和客户端配置是否来自这台主机。不要用直接浏览 VPS 地址代替隧道验收 |
| 连接后有网站或会议无法使用 | 先测试普通 HTTPS。禁用直接 IPv6、UDP 443 和局域网访问可能影响部分软件。对端也可能限制数据中心 IP |
| Chrome 出口对，WebRTC 仍显示原公网地址 | 立即停止敏感业务。重新检查残留代理、TUN 和应用例外，重新启动浏览器并按[验收页](verify.md)复测 |
| Windows 断网或安装失败 | 先看 [Windows 恢复说明](windows.md)。手动恢复后可能立即使用本地网络 |

## 服务端自检

使用原来的 SSH 登录。在服务器执行以下**只读检查**。

```bash
cd /opt/edgenode
docker compose ps -a
docker compose config --images
ss -ltn 'sport = :443'
timedatectl status
df -h /opt
```

如果 `cd` 找不到目录，在原安装窗口中检查失败步骤。确认尚未生成正式目录且没有同名容器后，再到 `/root/edgenode-setup` 运行 `bash install.sh`。不要删除已经存在的 `/opt/edgenode` 来绕过检查。已有目录说明密钥可能已生成，请保留它。

若配置已生成但容器没能启动，在 `/opt/edgenode` 内先检查文件，然后再决定是否启动。错误消息或日志可能含 IP 或凭据，只在自己可信终端里查看。

```bash
docker compose run --rm --no-deps sing-box -D /tmp -c /etc/sing-box/config.json check
```

检查成功且 TCP 443 没被其他程序占用时，可执行下面三行。若配置文件是通过原子替换更新的，强制重建才能保证重新挂载最新文件。现有连接将中断。

```bash
docker compose up -d --force-recreate sing-box
docker compose ps
docker compose logs --tail=30 sing-box
```

## 只撤销一台设备

如果一份配置丢失、安装包被误发或某设备停用，先在设备上断开。以下示例撤销 **Windows**。在新机上操作时，只有 `windows`、`macos`、`iphone` 三个名字有效。没有导入过的设备也可以撤销。操作永久作废该设备的 UUID，**其他设备会短暂掉线**。备份恢复时要注意，旧快照可能重新启用已经撤销的授权。

**服务器**　需要撤销哪台，就把命令末尾写成对应的小写名字。程序会再要求输入一次名字。

```bash
cd /root/edgenode-setup
python3 revoke.py windows
```

程序先校验更新后的配置，然后停止旧服务、替换配置并重建容器。成功后删除服务器上对应的旧客户端文件。其他设备无需重新导入。出现 `STOP` 时不能假定撤销已经完成，核对实际服务状态和剩余设备名。只有最后一台设备时，直接停用整个服务。

```bash
cd /opt/edgenode
python3 -c 'import json; print([u["name"] for u in json.load(open("config.json"))["inbounds"][0]["users"]])'
docker compose ps
```

如果泄漏了服务端私钥或管理员 SSH 私钥，单独撤销客户端不够。先限制云防火墙入口，保留可信管理通道，再更换受影响密钥或重建干净主机。所有客户端重新导入新配置，不再复用旧安装包。

## 日常维护与停用

- 建议定期检查 Ubuntu 更新、[sing-box 发行记录](https://github.com/SagerNet/sing-box/releases)、[Mihomo 发行记录](https://github.com/MetaCubeX/mihomo/releases) 和账单。服务端使用拉取时记录的镜像摘要。不要把它改成自动追踪 latest。更新前备份整个 `/opt/edgenode`，包括隐藏的 `.env`，使用加密存储。先在测试环境验证新版本和回滚流程。
- 镜像固定不代表会自动收到补丁。Windows 发布版本和哈希一起固定在 `windows/src/Common.cs`，升级前同时核对官方 SHA-256、客户端模板和文档，在本机重新构建、安装、验收。Apple 客户端升级后也要复测。
- 不要在日常使用中分发 SSH 登录权限。给别人试用时可单独分配客户端授权。即便授权独立，流量仍会共用公网出口。不同服务可能基于出口地址一起触发验证码、限速或投诉。
- 临时停用时，先断开各个客户端，再登录服务器执行 `cd /opt/edgenode && docker compose down`。此命令保留配置文件。恢复时执行 `cd /opt/edgenode && docker compose up -d`，然后重新验收。
- **停止容器或关闭服务器后仍可能计费。** 确认不再需要、备份处理完毕后，在 Hetzner 控制台删除对应云服务器，再检查 Primary IPv4、卷、快照和备份等剩余资源。不要误删其他项目。参考 [Hetzner 计费说明](https://docs.hetzner.com/cloud/billing/faq/)。
