"""Offline checks with synthetic fixtures only. Run from the repository root."""
from pathlib import Path
import json
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "server"))
import deploy
import revoke

class Profiles(unittest.TestCase):
    def test_isolation(self):
        a,b = "a"*43, "b"*43
        payload = deploy.files("203.0.113.10", a, b)
        server = json.loads(payload["config.json"])["inbounds"][0]
        self.assertEqual(server["tls"]["reality"]["private_key"], a)
        ids = {x["name"]: x["uuid"] for x in server["users"]}
        self.assertEqual(len(set(ids.values())), 3)
        for k,f in deploy.DEVICES.items():
            body = payload["clients/"+f]
            self.assertIn(b, body)
            self.assertIn(server["tls"]["reality"]["short_id"][0], body)
            self.assertNotIn(a, body)
            self.assertIn("203.0.113.10",body)
            self.assertEqual([x for x,v in ids.items() if v in body],[k])
            self.assertNotIn("@", body)
        self.assertNotEqual(deploy.files("203.0.113.10", a, b),payload)
        self.assertEqual(json.loads(payload["clients/iphone.json"])["route"]["final"],"vps-reality")
        for osname in ("macos","windows"):
            body = payload["clients/"+osname+".yaml"]
            self.assertIn("strict-route: true", body)
            self.assertIn("MATCH,VPS-Exit", body)
            self.assertNotIn("DIRECT",body)

    def test_revoke(self):
        raw = deploy.files("203.0.113.10", "x"*43, "y"*43)["config.json"]
        for name in deploy.DEVICES:
            newer = revoke.changed(raw, name)
            source = json.loads(raw)["inbounds"][0]["users"]
            self.assertEqual(json.loads(newer)["inbounds"][0]["users"], [u for u in source if u["name"]!=name])
            with self.assertRaises(RuntimeError):
                revoke.changed(newer, name)
        with self.assertRaises(RuntimeError):
            revoke.changed(raw, "unknown")

    def test_inputs(self):
        for addr in ["127.0.0.1","192.168.0.1","0.0.0.0","203.0.113.10","::1","error"]:
            with self.assertRaises(RuntimeError):
                deploy.address(addr)
        self.assertEqual(deploy.address("1.1.1.1"),"1.1.1.1")
        with self.assertRaises(RuntimeError):
            deploy.load_keypair("invalid")
        with patch.object(deploy, "command", return_value='["example.org/other@sha256:'+"0"*64+'"]'):
            with self.assertRaises(RuntimeError):
                deploy.pinned_image()

    def test_stage(self):
        pair = "PrivateKey: "+"x"*43+"\nPublicKey: "+"y"*43
        image=deploy.REPO+"@sha256:"+"0"*64
        with tempfile.TemporaryDirectory() as folder, patch.object(deploy, "command",return_value=pair) as cmd:
            root=Path(folder)
            deploy.stage(root, "203.0.113.10", image)
            self.assertEqual(cmd.call_count,4)
            self.assertTrue((root/"clients/windows.yaml").is_file())
            self.assertIn(image,(root/".env").read_text())
            self.assertNotIn("x"*43,(root/"clients/iphone.json").read_text())
            self.assertEqual(cmd.call_args.args[-1],"check")

if __name__=="__main__":
    unittest.main()
