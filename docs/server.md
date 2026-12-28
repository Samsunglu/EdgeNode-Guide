[← 首页](../README.md)　/　服务端

<a id="prepare"></a>
# 1　从零创建一台服务器

本页只适用于**新建、没有其他业务**的 Ubuntu 24.04 LTS x86-64 云服务器。不要在现有网站、办公服务器、试用服务器或带面板的机器上执行安装。你需要一台 Windows 11 或 Mac 电脑管理服务器。iPhone 只需导入配置。

三种窗口各有用途，先区分清楚。

| 看到的标签 | 该在哪里操作 |
|---|---|
| 本机 · Windows | 打开“终端”，选择 Windows PowerShell。普通用户即可 |
| 本机 · Mac | 打开“终端”应用 |
| 服务器 | 通过 SSH 登录后出现的 Linux 命令行，通常以 `root@…#` 结尾 |

每次只执行自己系统的一组命令。命令报错就停在该步。`exit` 可以退出 SSH 回到本机。代码框外的说明不用输入。

## 1.1 下载公开项目

在 GitHub 仓库首页点绿色 **Code → Download ZIP**，解压到本地非同步目录。打开能直接看到 `README.md`、`server`、`windows`、`docs` 的那一层。

- Windows 在该文件夹地址栏输入 `powershell`，回车。执行 `Get-ChildItem`，应能看到 `server`。
- Mac 在终端输入 `cd `，保留末尾空格，把该文件夹拖进终端，回车。执行 `ls`，应能看到 `server`。
- 已安装 Git 也可以用 **Code → HTTPS** 复制仓库地址，用 `git clone` 拉取，然后进入仓库根目录。无需把私有文件加入 Git。

## 1.2 在本机创建 SSH 登录密钥

先确认 `ssh -V` 有版本输出。Windows 找不到命令时，从系统“可选功能”安装 **OpenSSH 客户端**。不需要启用 OpenSSH 服务器。

**本机 · Windows**

```powershell
New-Item -ItemType Directory -Force "$HOME\.ssh" | Out-Null
ssh-keygen -t ed25519 -a 64 -f "$HOME\.ssh\edgenode" -C "edgenode"
Get-Content "$HOME\.ssh\edgenode.pub"
```

**本机 · Mac**

```bash
mkdir -p ~/.ssh
chmod 700 ~/.ssh
ssh-keygen -t ed25519 -a 64 -f ~/.ssh/edgenode -C edgenode
cat ~/.ssh/edgenode.pub
```

看到 `Overwrite` 就输入 `n`，避免覆盖已有密钥。可以继续使用之前为本项目创建的密钥。新建时设一个保存好的口令，输入时屏幕不会显示字符。最后只复制以 `ssh-ed25519` 开头的一整行公钥。**无 .pub 后缀的文件是私钥，只保留在自己的设备和加密备份中。**

## 1.3 在 Hetzner Console 创建主机

1. 登录 [Hetzner Console](https://console.hetzner.com/)，完成账户验证和付款方式设置，开启双因素登录并保存恢复码。建一个项目，名称可用 `EdgeNode`。
2. 进入 **Security → SSH Keys** 添加公钥。名称可用 `edgenode`。如果创建主机页面直接提供添加入口，也可以在那里粘贴。
3. 在项目 **Firewalls** 新建防火墙，按下面的表填写，删除不需要的默认入站端口。确认本机管理连接使用的公网 IPv4，最好先退出其他 VPN 再从 [ipify](https://api.ipify.org/) 查看。此地址会告诉检测站点你当前的公网 IPv4。`/32` 只代表这个地址，不能填局域网地址。
4. 进入 **Servers → Add server**，按第二张表选择。**确认选中了公钥和刚建的防火墙**。核对控制台显示的地区、计费、税费、流量和备份选项，再决定是否下单。
5. 创建完成后在服务器详情页核对防火墙确实关联成功。记下 **Primary IPv4**。它是新服务器的地址，和上一步本机的公网地址不同。稍等几分钟，让首次启动完成。

| 入站协议 | 端口 | 来源 | 用途 |
|---|---|---|---|
| TCP | 22 | 管理电脑出口 IPv4 加 `/32` | SSH 登录、上传、下载 |
| TCP | 443 | `0.0.0.0/0` 或所有设备可用的明确地址范围 | 接收客户端连接 |

出站规则保留为空，按 Hetzner 默认规则允许出站。无需开放入站 UDP、DNS、7890、管理面板和 Docker API。搬家、切热点或关掉旧代理后，如果 SSH 超时，先把 22 的来源更新为当前实际出口。保留有效的旧来源直至新会话验证成功。

| 选项 | 建议 |
|---|---|
| Location | Helsinki 可复用本方案的地区选择。先确认库存和实际延迟 |
| Image | Ubuntu 24.04 LTS，纯系统镜像 |
| Type | Shared CPU，x86-64 / AMD 或 Intel。单人可从 2 vCPU、4 GB 内存档起步。避免选 ARM |
| Networking | 勾选 Public IPv4。可同时保留 IPv6，本方案只使用 IPv4 入口 |
| SSH Keys / Firewalls | 两者都勾选，主机名可填 `edge-01` |
| Volumes / Backups | 本方案无需额外磁盘。备份包含私钥，有对应费用和访问控制要求 |

参考 [Hetzner 创建服务器](https://docs.hetzner.com/cloud/servers/getting-started/creating-a-server/) 与 [Cloud Firewall 规则](https://docs.hetzner.com/cloud/firewalls/faq/)。

<a id="install"></a>
# 2　上传并运行安装程序

## 2.1 登录并上传

以下 `203.0.113.10` 是文档示例。**把它换成新机 Primary IPv4**，只保留数字和点。后续命令都沿用本机窗口内的 `VPS` 和 `KEY` 两个变量，关闭窗口后要重新赋值。

**本机 · Windows**

```powershell
$VPS = "203.0.113.10"
$KEY = "$HOME\.ssh\edgenode"
ssh -i "$KEY" -o IdentitiesOnly=yes "root@$VPS"
```

**本机 · Mac**

```bash
VPS=203.0.113.10
KEY="$HOME/.ssh/edgenode"
ssh -i "$KEY" -o IdentitiesOnly=yes "root@$VPS"
```

首次连接会询问是否信任主机。在 Hetzner 选中新服务器，点右上角控制台图标，通过独立的网页控制台核对主机密钥指纹。仅使用 SSH 公钥创建的主机可能没有可用的控制台密码。如确实需要，请参考 [Hetzner 网页控制台说明](https://docs.hetzner.com/cloud/servers/getting-started/vnc-console/) 为这台新机设置并保管控制台密码，无需开启 SSH 密码登录。若提示 ED25519，服务器控制台可执行 `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub`。核对 SHA256 指纹和地址一致后输入 `yes`。若拿不到可信指纹或发生变化，请先向服务商确认，不要禁用主机校验。随后输入自己设置的密钥口令。

**服务器**　核对版本以及是否为首次安装。最后一行退出登录。

```bash
cat /etc/os-release
uname -m
timedatectl status
ls -ld /opt/edgenode /root/edgenode-setup
exit
```

预期显示 Ubuntu 24.04、`x86_64`、时钟同步。最后两个目录在新机上应提示不存在。若已经存在，请先看[维护和恢复](maintenance.md)，别覆盖旧目录。

**本机 · Windows 或 Mac**　确认仍在项目根目录，执行以下两行。第一行成功后再执行第二行。

```bash
scp -i "$KEY" -o IdentitiesOnly=yes -r ./server "root@${VPS}:/root/edgenode-setup"
ssh -i "$KEY" -o IdentitiesOnly=yes "root@$VPS"
```

## 2.2 安装并验收监听

**服务器**　安装前可阅读 `install.sh` 和 `deploy.py`。前者在缺少 Docker 时安装官方 Docker Engine 和 Compose 插件，后者会下载固定版本、生成密钥、检查配置并启动服务。脚本不改 SSH 端口、系统防火墙和登录策略，入站保护依赖你刚才绑定的 Hetzner 防火墙。

```bash
cd /root/edgenode-setup
bash install.sh
```

等到显示 `READY: TCP 443 is listening.` 再继续。脚本从本次 SSH 连接读取服务器 IPv4，在服务器本地调用 sing-box 生成 REALITY 密钥。三份客户端配置使用不同 UUID。服务器私钥只进入服务端配置。Docker 镜像拉取后，程序将仓库摘要记入 `/opt/edgenode/.env`，用于后续重建。不会输出密钥。

**服务器**

```bash
cd /opt/edgenode
docker compose ps
ss -ltn 'sport = :443'
ls -l clients
exit
```

预期容器为 `Up`，TCP 443 显示 `LISTEN`，并列出三个文件。不要把文件内容复制进聊天或在线转换站。此时只说明服务开始监听，实际出口仍要用设备确认。

| 文件 | 用途 |
|---|---|
| `/opt/edgenode/config.json` | 服务端配置，绝不能下载给客户端 |
| `/opt/edgenode/clients/windows.yaml` | Windows 本地构建安装器 |
| `/opt/edgenode/clients/macos.yaml` | MacBook 导入 Clash Verge Rev |
| `/opt/edgenode/clients/iphone.json` | iPhone 导入 sing-box |

接下来只下载需要的文件。按设备进入 [Windows](windows.md#own)、[MacBook](apple.md#mac) 或 [iPhone](apple.md#iphone)。遇到 `STOP` 时查看[恢复说明](maintenance.md)，不要连续重跑。

参考 [Docker Ubuntu 安装文档](https://docs.docker.com/engine/install/ubuntu/) 和 [sing-box 官方镜像](https://github.com/SagerNet/sing-box/pkgs/container/sing-box)。本仓库新装固定使用 `v1.14.11`，没有将此前设备方案的测试结果外推到新镜像。
