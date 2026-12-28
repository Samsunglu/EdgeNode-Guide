"""Install a private sing-box service on a new Ubuntu host. No secrets go to stdout."""
import ipaddress
import json
import os
from pathlib import Path
import re
import secrets
import shutil
import subprocess
import sys
import tempfile
import time
import uuid

SOURCE = Path(__file__).resolve().parent
DEST = Path("/opt/edgenode")
REPO = "ghcr.io/sagernet/sing-box"
TAG = REPO + ":v1.14.11"
DEVICES = {"windows": "windows.yaml", "macos": "macos.yaml", "iphone": "iphone.json"}


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def command(*args, cwd=None, timeout=90):
    # Config check errors can contain credentials. Do not copy raw output to logs.
    try:
        proc = subprocess.run(args, cwd=cwd, text=True, capture_output=True, timeout=timeout)
    except (OSError, subprocess.TimeoutExpired):
        raise RuntimeError("Command unavailable or timed out: " + args[0]) from None
    require(proc.returncode == 0, "Command failed: " + " ".join(args[:2]) + ". See troubleshooting.")
    return proc.stdout.strip()


def load_keypair(text):
    def part(label):
        items = re.findall(r"(?im)^\s*" + label + r"\s*:\s*([a-z0-9_-]{43})\s*$", text)
        require(len(items) == 1, "The engine did not return the expected key format.")
        return items[0]
    private, public = part("PrivateKey"), part("PublicKey")
    require(private != public, "Unexpected key output.")
    return private, public


def address(raw):
    try:
        ip = ipaddress.IPv4Address(raw)
    except ValueError:
        raise RuntimeError("Use the public IPv4 address of the SSH server.") from None
    require(ip.is_global and not ip.is_multicast, "A public unicast IPv4 address is required.")
    return str(ip)


def files(ip, private, public):
    short = secrets.token_hex(8)
    users = []
    output = {}
    for device, name in DEVICES.items():
        client = str(uuid.uuid4())
        users.append(dict(name=device, uuid=client, flow="xtls-rprx-vision"))
        text = (SOURCE / "templates" / (name + ".in")).read_text(encoding="ascii")
        for key, value in (("@IP@", ip), ("@SHORT@", short), ("@PUBLIC@", public), ("@UUID@", client)):
            require(text.count(key) == 1, "Invalid client template: " + name)
            text = text.replace(key, value)
        require("@" not in text and private not in text, "Invalid profile output.")
        if name.endswith(".json"):
            json.loads(text)
        output["clients/" + name] = text
    server = json.loads((SOURCE / "templates/server.json.in").read_text(encoding="ascii"))
    inbound, = server["inbounds"]
    inbound["users"] = users
    inbound["tls"]["reality"].update(private_key=private, short_id=[short])
    output["config.json"] = json.dumps(server, indent=2) + "\n"
    return output


def pinned_image():
    print("Pulling " + TAG + " ...", flush=True)
    command("docker", "pull", TAG, timeout=360)
    refs = json.loads(command("docker", "image", "inspect", "--format", "{{json .RepoDigests}}", TAG))
    for ref in refs:
        if re.fullmatch(re.escape(REPO) + r"@sha256:[0-9a-f]{64}", ref):
            return ref
    raise RuntimeError("Image digest unavailable.")


def listening():
    return bool(command("ss", "-H", "-ltn", "sport = :443"))


def preflight():
    require(os.geteuid() == 0, "Run this from a root SSH session on a new server.")
    require(not DEST.exists() and not DEST.is_symlink(), "Existing installation found. No overwrite.")
    session = os.environ.get("SSH_CONNECTION", "").split()
    require(len(session) == 4, "Connect by SSH directly to the new public IPv4 address.")
    ip = address(session[2])
    require(not listening(), "TCP 443 is already in use.")
    require(command("timedatectl", "show", "-p", "NTPSynchronized", "--value") == "yes",
            "Clock not synchronized. Check timedatectl and retry.")
    require(not command("docker", "ps", "-aq", "--filter", "label=com.docker.compose.project=edgenode"),
            "The Docker Compose project already exists.")
    command("docker", "compose", "version")
    return ip


def stage(root, ip, image):
    keylog = command("docker", "run", "--rm", "--network", "none", image, "generate", "reality-keypair")
    private, public = load_keypair(keylog)
    (root / "clients").mkdir(mode=0o700)
    for name, text in files(ip, private, public).items():
        (root / name).write_text(text, encoding="ascii")
    (root / ".env").write_text("EDGENODE_IMAGE=" + image + "\n", encoding="ascii")
    shutil.copyfile(SOURCE / "compose.yaml", root / "compose.yaml")
    command("docker", "compose", "config", "-q", cwd=root)
    for name in ("config.json", "clients/iphone.json"):
        print("Checking " + name + " ...", flush=True)
        command("docker", "run", "--rm", "--network", "none", "--read-only",
                "--tmpfs", "/tmp", "-v", str(root / name) + ":/tmp-input.json:ro",
                image, "-D", "/tmp", "-c", "/tmp-input.json", "check")


def main():
    os.umask(0o077)
    for key in list(os.environ):
        if key.startswith("COMPOSE_") or key in ("EDGENODE_IMAGE", "DOCKER_HOST", "DOCKER_CONTEXT"):
            del os.environ[key]
    ip = preflight()
    image = pinned_image()
    tmp = Path(tempfile.mkdtemp(prefix=".edgenode-", dir="/opt"))
    try:
        stage(tmp, ip, image)
        require(not DEST.exists() and not DEST.is_symlink() and not listening(), "Host changed during staging.")
        tmp.rename(DEST)
    finally:
        if tmp.exists():
            shutil.rmtree(tmp)
    print("Starting the service. Private files are in /opt/edgenode.", flush=True)
    command("docker", "compose", "up", "-d", cwd=DEST)
    time.sleep(3)
    ids = command("docker", "compose", "ps", "-q", "sing-box", cwd=DEST).split()
    require(len(ids) == 1 and command("docker", "inspect", "--format", "{{.State.Running}}", ids[0]) == "true"
            and listening(), "Service not ready. Inspect the installation before retrying.")
    print("READY: TCP 443 is listening. Verify the exit from the client next.")
    print("Private profiles: /opt/edgenode/clients/  (do not publish)")


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print("STOP: " + (str(exc) if isinstance(exc, RuntimeError) else type(exc).__name__), file=sys.stderr)
        if DEST.exists():
            print("Installation directory retained. See the recovery guide.", file=sys.stderr)
        sys.exit(1)
