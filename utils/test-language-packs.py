#!/usr/bin/env python3
"""Regression tests for source validation and offline translation safeguards."""
import importlib.util
from pathlib import Path
import shutil
import tempfile
import unittest
from unittest.mock import patch
import xml.etree.ElementTree as ET

from language_tokens import boundaries, filenames_intact, slots


def load_script(name):
    spec = importlib.util.spec_from_file_location(name, Path(__file__).with_name(name + ".py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


validator = load_script("validate-language-packs")
translator = load_script("complete-language-packs")


class LanguageTokens(unittest.TestCase):
    def test_exact_substitutions_allow_reordering(self):
        source = "*Mac address* {0,-4:N2} *Profile name* {1} {1}"
        self.assertEqual(slots(source), slots("{1} *Profile name* {1} {0,-4:N2} *Mac address*"))
        for old, new in [("*Mac address*", "*MAC address*"), ("*Profile name*", "*perfil*"),
                         ("{0,-4:N2}", "{0,-4}"), (" {1} {1}", " {1}")]:
            with self.subTest(old=old):
                self.assertNotEqual(slots(source), slots(source.replace(old, new)))

    def test_examples_and_escaped_braces_are_not_placeholders(self):
        self.assertEqual([], slots("*.xml | *.* | 2 * 3 * 4 | {{0}} | *ABC"))

    def test_windows_filenames_and_filters(self):
        self.assertTrue(filenames_intact("Open Actions.xml.", "打开actions.xml文件。"))
        self.assertTrue(filenames_intact("*.XML (*.*)", "(*.*) *.xml"))
        for bad in ["Actions.xml.bak", "MyActions.xml", "Ações.xml", "Actions.txt"]:
            with self.subTest(bad=bad):
                self.assertFalse(filenames_intact("Actions.xml", bad))
        self.assertFalse(filenames_intact("*.xml", "*.txt"))

    def test_edge_whitespace_only(self):
        self.assertEqual((" \n", "\t"), boundaries(" \nLaunch\nprogram\t"))
        self.assertNotEqual(boundaries("a "), boundaries(" a"))

    def test_generation_protects_and_rechecks_tokens(self):
        source = " Open *Profile name* in viiper-debug.log or *.xml {0:N1}"
        self.assertEqual(["*Profile name*", "viiper-debug.log", "*.xml", "{0:N1}"],
                         translator.TOKEN.findall(source))
        self.assertTrue(translator.technical_names_intact(source, source.replace("Open", "Abrir")))
        for bad in [source.strip(), source.replace("name", "nome"), source.replace("debug", "depurar")]:
            self.assertFalse(translator.technical_names_intact(source, bad))


class LanguageReport(unittest.TestCase):
    def test_damaged_pack_reports_the_exact_resources(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            (root / "utils").mkdir()
            (root / "utils/localization-interface-catalog.json").write_text("{}", encoding="utf-8")
            for folder, family in [("Properties", "Resources"), ("Translations", "Strings")]:
                directory = Path("DS4Windows") / folder
                (root / directory).mkdir(parents=True)
                for suffix in ["", ".pt-BR"]:
                    relative = directory / (family + suffix + ".resx")
                    shutil.copyfile(validator.ROOT / relative, root / relative)
            with patch.object(validator, "ROOT", root), patch.object(validator, "CULTURES", ["pt-BR"]):
                self.assertEqual([], validator.validate()["failures"])
                props = root / "DS4Windows/Properties/Resources.pt-BR.resx"
                tree = ET.parse(props)
                for key, text in [("LoadProfile", "Carregar *perfil*"), ("XMLActionsCorrupt", "Ações.xml"),
                                  ("OpenScpDriver", "VIIPER"), ("LaunchProgram", " *program*")]:
                    tree.find(f"data[@name='{key}']/value").text = text
                tree.write(props, encoding="utf-8")
                result = validator.validate()
                self.assertTrue(result["failures"])
                row = next(r for r in result["coverage"] if r["family"] == "Resources")
                self.assertEqual(["LoadProfile"], row["placeholder_errors"])
                self.assertEqual(["XMLActionsCorrupt"], row["filename_errors"])
                self.assertEqual(["OpenScpDriver"], row["repair_path_errors"])
                self.assertEqual(["LaunchProgram"], row["boundary_errors"])

    def test_setup_help_uses_the_actual_tabs(self):
        labels = {validator.SETTINGS: "Configurações", validator.COMPONENTS: "Componentes",
                  validator.REPAIR: "Instalar / Reparar VIIPER"}
        for path, invalid in [("Configurações > Componentes", False),
                              ("Configurações ← Componentes", False),
                              ("Configurações → Controles", True),
                              ("Componentes > Configurações", True)]:
            values = {"DriverSetupPausedHelp": path}
            self.assertEqual(invalid, "DriverSetupPausedHelp" in validator.repair_errors("Strings", values, labels))


if __name__ == "__main__":
    unittest.main()
