import struct
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from build import package
from build.extract_archiphysik_hf65 import decode_fields, join, scalar


class ReaderTest(unittest.TestCase):
    def test_release_roster_excludes_local_vendor_material(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            (root / 'evidence').mkdir()
            (root / 'evidence' / 'vendor.4DD').touch()
            (root / 'validation').mkdir()
            (root / 'validation' / 'derived.json').touch()
            with patch.object(package, 'ROOT', root):
                self.assertEqual(package.paths(), ['validation/derived.json'])

    def test_strict_scalar_types(self):
        self.assertEqual(scalar(1, b'\x01'), 1)
        self.assertIsNone(scalar(255, b'\x00'))
        self.assertIsNone(scalar(6, struct.pack('<d', float('nan'))))
        self.assertIsNone(scalar(10, struct.pack('<I', 20) + b'A\x00'))
        self.assertEqual(scalar(10, struct.pack('<I', 1) + b'A\x00'), 'A')

    def test_bounds_and_directory(self):
        payload = struct.pack('<hi', 3, 42)
        valid = payload + struct.pack('<IIII', 0, 3, 2, 4)
        names = {0: 'first', 1: 'second'}
        self.assertEqual(decode_fields(valid, 0, 6, 2, names), {'first': 3, 'second': 42})
        with self.assertRaises(ValueError):
            decode_fields(valid[:-1], 0, 6, 2, names)
        with self.assertRaises(ValueError):
            decode_fields(payload + struct.pack('<IIII', 0, 3, 7, 4), 0, 6, 2, names)

    def test_join_keeps_discriminators_and_rejects_duplicates(self):
        def row(offset, **fields):
            return dict(offset=offset, fields=fields)
        project = row(10, ProjSequNr=1)
        rlt = row(20, ProjSequNr=1, KT_AnlageNr=2, AnlageArt=3)
        cold = row(30, ProjSequNr=1, AnlageNr=2, AnlageArt=3)
        other = row(40, ProjSequNr=1, AnlageNr=2, AnlageArt=4)
        rows = {6: [project], 134: [rlt], 153: [cold, other]}
        self.assertEqual(join(rows), ([((1, 2, 3), rlt, cold)], []))
        rows[153].append(cold.copy())
        self.assertEqual(join(rows), ([], [20]))
        rows[153].pop()
        rows[6].append(project.copy())
        self.assertEqual(join(rows), ([], [20]))
