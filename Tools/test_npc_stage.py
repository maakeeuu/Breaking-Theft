"""Tests for content-bound final NPC export acceptance (no game asset writes)."""
import hashlib
import json
import tempfile
import unittest
from pathlib import Path
import stage_npc_appearances as stage

class NpcStageAudit(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory()
        self.root=Path(self.temp.name)
        self.model=self.root/"NPCMale.fbx"
        self.model.write_bytes(b"fixture hash only, never imported as model")
        self.packet=("Male",{"NPCMale.fbx":self.model},{})
        self.report=self.root/"RawCheck.json"
        self.data={"sha256":hashlib.sha256(self.model.read_bytes()).hexdigest(),"version":7400,
                   "channels":[{"name":"NPC_Blink","deformPercent":[0.0]}],"nonzero":0}

    def tearDown(self):
        self.temp.cleanup()

    def check(self):
        self.report.write_text(json.dumps(self.data),encoding="utf-8")
        return stage.raw_shape_gate(self.packet,self.report)

    def test_exact_zero_default_audit(self):
        result=self.check()
        self.assertEqual(result["channels"],1)
        self.assertEqual(result["sha256"],self.data["sha256"])
        self.assertEqual(result["nonzero"],0)

    def test_stale_audit_rejected(self):
        self.model.write_bytes(b"different final export")
        with self.assertRaisesRegex(ValueError,"hash differs"):self.check()

    def test_spurious_neutral_claim_rejected(self):
        self.data["channels"][0]["deformPercent"]=[100.0]
        with self.assertRaisesRegex(ValueError,"nonzero or missing"):self.check()

    def test_unreported_defaults_rejected(self):
        self.data["channels"][0]["deformPercent"]=[]
        with self.assertRaisesRegex(ValueError,"nonzero or missing"):self.check()
