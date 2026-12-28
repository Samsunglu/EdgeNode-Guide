#!/usr/bin/env bash
# First-time setup only. This never changes SSH configuration or firewall rules.
set -euo pipefail
cd "$(dirname "$0")"
fail() { echo "STOP: $1" >&2; exit 1; }
[[ $EUID -eq 0 && -n "${SSH_CONNECTION:-}" ]] || fail "Use a root SSH session on a new server."
. /etc/os-release
[[ $ID = ubuntu && $VERSION_ID = 24.04 && $(dpkg --print-architecture) = amd64 ]] || fail "Expected Ubuntu 24.04 x86-64."
[[ ! -e /opt/edgenode && ! -L /opt/edgenode ]] || fail "Existing installation found. See recovery instructions."
[[ -z "$(ss -H -ltn 'sport = :443')" ]] || fail "TCP 443 is in use."
if ! command -v docker >/dev/null; then
    export DEBIAN_FRONTEND=noninteractive
    apt-get update
    apt-get install -y --no-install-recommends ca-certificates curl gpg python3
    work="$(mktemp -d)"
    trap 'rm -rf -- "$work"' EXIT
    curl -q --proto '=https' --fail --silent --show-error --max-time 60 https://download.docker.com/linux/ubuntu/gpg -o "$work/docker.asc"
    key=$(gpg --batch --show-keys --with-colons "$work/docker.asc" |
        awk -F: '$1=="pub"{nextkey=1} $1=="fpr" && nextkey {print $10;nextkey=0}')
    [[ $key = 9DC858229FC7DD38854AE2D88D81803C0EBFCD88 ]] || fail "Verify the current Docker signing key with Docker before continuing."
    install -d -m 0755 /etc/apt/keyrings
    install -m 0644 "$work/docker.asc" /etc/apt/keyrings/edgenode-docker.asc
    cat >/etc/apt/sources.list.d/edgenode-docker.sources <<'EOF'
Types: deb
URIs: https://download.docker.com/linux/ubuntu
Suites: noble
Components: stable
Architectures: amd64
Signed-By: /etc/apt/keyrings/edgenode-docker.asc
EOF
    apt-get update
    apt-get install -y docker-ce docker-ce-cli containerd.io docker-compose-plugin
    systemctl enable --now docker
fi
python3 deploy.py
