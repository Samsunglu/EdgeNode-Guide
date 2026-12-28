EdgeNode for Windows  |  Private setup
Windows 11 x64, .NET Framework 4.8 or newer, local administrator approval.
Experimental. Not tested on a Windows PC. Try it locally, not over Remote Desktop.

1. Extract the entire outer ZIP to a local folder. Keep the installer private.
2. Run Install.exe, select Install and approve the Windows prompt if you trust
   this copy. The installer is unsigned. Do not disable Windows security tools.
   The official engine downloads automatically unless its original ZIP is here.
3. Before connecting, close sensitive apps. Disconnect and quit any other VPN
   or proxy, including ShadowQUIC. Disable any previous NetworkGuard session.
   Do not run older hardening scripts. Setup itself does not connect.
4. Open EdgeNode on the desktop, double-click Connect and approve the prompt.
   Wait for Connected. The tunnel stays on when you close the result window.
5. Reopen Chrome. Check https://browserleaks.com/webrtc and compare public
   addresses with the expected server IPv4. Check https://www.dnsleaktest.com/
   as well. If a home IP appears or the result is unclear, stop and disconnect.

Desktop actions
  Connect             Start the tunnel for this PC.
  Status              Check the engine, filter count, routes, DNS and HTTPS exit.
  Disconnect          Stop EdgeNode and allow the ordinary network again.
  Emergency Recovery  Stop the local engine and remove EdgeNode's own filters.
If shortcuts are missing, use C:\Program Files\EdgeNode\EdgeNode.exe.
If recovery fails, restart Windows. Run Install.exe again to repair or remove.
To change servers, disconnect first, then repair with the new private installer.

Limits
  Connected means an HTTPS IPv4 check passed at that moment. It does not test
  every application or guarantee protection against WebRTC or DNS leaks.
  The connection check contacts api.ipify.org or ipinfo.io. LAN access, IPv6,
  UDP/443 and some calls may fail. Existing connections may still be active.
  Connection failure normally rolls back and direct access can resume.
  A crash after connection should leave outbound filters in place until you
  disconnect, recover, restart Windows or the filtering service stops.
  There is no automatic start or protection before connection or after reboot.
  Close sensitive apps first. Never assume a network failure is safe.
  No system time zone, browser preferences or permanent IPv6 settings are changed.

If GitHub download fails
  Place this exact unmodified file beside Install.exe. Do not unzip the inner ZIP.
  https://github.com/MetaCubeX/mihomo/releases/download/v1.19.35/mihomo-windows-amd64-v1-v1.19.35.zip
  SHA-256  41c6bb95874d4975a4438e7afbebbb148cfc3167bf81d421a7243ceb9a338962
  Retry Install. Do not use a renamed archive or a third-party download.

The installer contains a private access profile. Never post it, its ZIP or its
extracted contents to a repository, public file service or support forum.
