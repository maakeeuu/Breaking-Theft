"""Offline fixture tests for compare_probe.py. Run: python -m unittest discover -s Tools."""
import contextlib
import io
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import compare_probe as probe


def sample(mean="10.00", p95="14.00", gpu="RX 580"):
    text = f"ABQ TEST {gpu} Direct3D11 1920x1080 vSync=0\n"
    for i in range(3):
        text += f"ABQ TEST frames Quality{i} quality={i} DXR=False n=201 mean={mean}ms p95={p95}ms\n"
    return text + f"ABQ TEST walk quality=1 n=130 mean={mean}ms\nABQ TEST complete at (1, 0, 3). Passed = True\n"


class ProbeTests(unittest.TestCase):
    def compare(self, a, b):
        with tempfile.TemporaryDirectory() as td:
            paths = []
            for i, contents in enumerate(a + b):
                path = Path(td) / f"{i}.log"
                path.write_text(contents, encoding="utf-8-sig")
                paths.append(str(path))
            args = ["compare_probe", "--base", *paths[:len(a)], "--candidate", *paths[len(a):]]
            with patch.object(sys, "argv", args), contextlib.redirect_stderr(io.StringIO()), contextlib.redirect_stdout(io.StringIO()) as out:
                rc = probe.main()
            return rc, out.getvalue()

    def test_quality_walk_percentiles_and_decimal_comma(self):
        rc, output = self.compare([sample()] * 3, [sample("8,00", "15,40")] * 3)
        self.assertEqual(rc, 0)
        self.assertIn("-20.0%", output)
        self.assertIn("+10.0%", output)
        self.assertIn("walk", output)

    def test_rejects_bad_logs(self):
        for log in (sample().replace("Passed = True", "Passed = False"), sample() * 2,
                    sample().replace("TEST walk", "TEST unknown"), sample().replace("n=201", "n=0")):
            with self.subTest(log=log):
                with self.assertRaises(ValueError):
                    probe.parse(log)

    def test_rejects_mismatched_runs(self):
        a = [sample()] * 3
        for b in (a[:2], [sample(gpu="other GPU")] * 3,
                  [sample().replace("1920x1080", "1280x720")] * 3,
                  [sample().replace("DXR=False", "DXR=True")] * 3):
            with self.subTest(b=b):
                with self.assertRaises(SystemExit) as exc:
                    self.compare(a, b)
                self.assertEqual(exc.exception.code, 2)


if __name__ == "__main__":
    unittest.main()
