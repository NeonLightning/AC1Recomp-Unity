"""Run the offline save header tests against the base and staged Unity loaders."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / "unity"))
from prepare import patch


def main():
    runtime = root / "psxrecomp/runtime"
    with tempfile.TemporaryDirectory() as work:
        out = Path(work)
        source = out / "savestate.c"
        shutil.copyfile(runtime / "src/savestate.c", source)
        patch(root, source)
        binary = out / "test"
        for flags in ([], ["-DPSX_OVERLAY_FLAVOR=2"],
                      ["-DTEST_UNITY_COMPAT", "-I", out],
                      ["-DTEST_UNITY_COMPAT", "-I", out, "-DPSX_OVERLAY_FLAVOR=2"]):
            subprocess.run([os.environ.get("CC", "cc"), "-std=c11", "-Wall", "-Wextra",
                            "-I", runtime / "include", *flags,
                            root / "scripts/test_ac_state_compat.c", "-o", binary], check=True)
            subprocess.run([binary], check=True)


if __name__ == "__main__":
    main()
