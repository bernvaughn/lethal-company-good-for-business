import importlib.util
import unittest
from pathlib import Path

_spec = importlib.util.spec_from_file_location(
    "check_dll", Path(__file__).resolve().parents[1] / "check_dll.py"
)
check_dll = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(check_dll)

GOOD = [
    "netstandard",
    "BepInEx",
    "Assembly-CSharp",
    "LethalLib",
    "0Harmony",
    "UnityEngine.CoreModule",
    "Unity.Netcode.Runtime",
    "Newtonsoft.Json",
    "InteractiveTerminalAPI",
]


class CheckDllTests(unittest.TestCase):
    def test_the_known_references_pass(self):
        self.assertEqual(check_dll.check([("GoodForBusiness", "X")], GOOD), [])

    def test_a_hard_reference_to_an_optional_mod_fails_and_is_named(self):
        for mod in ("JPOGRaptor", "Gorilla", "HungToDry", "LethalCasino", "FairAI"):
            problems = check_dll.check([], GOOD + [mod])
            self.assertEqual(len(problems), 1)
            self.assertIn(mod, problems[0])

    def test_a_missing_required_reference_fails(self):
        refs = [r for r in GOOD if r != "LethalLib"]
        problems = check_dll.check([], refs)
        self.assertTrue(any("LethalLib" in p for p in problems))

    def test_a_game_type_defined_in_the_dll_fails(self):
        problems = check_dll.check([("UnityEngine", "Vector3")], GOOD)
        self.assertTrue(any("forbidden types" in p for p in problems))


if __name__ == "__main__":
    unittest.main()
