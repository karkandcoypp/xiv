import json
from pathlib import Path
import sys
import tempfile
import unittest
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from update_repository import update

class RelicPlannerPublication(unittest.TestCase):
    def test_new_entry_preserves_other_plugins(self):
        with tempfile.TemporaryDirectory() as d:
            index=Path(d)/'index.json'; manifest=Path(d)/'manifest.json'
            others=[{'InternalName':'HuntRoute','AssemblyVersion':'0.4.102.0','custom':'unchanged'}]
            index.write_text(json.dumps(others)); manifest.write_text(json.dumps({'InternalName':'RelicPlanner','AssemblyVersion':'0.2.0.0','DalamudApiLevel':15}))
            update(index,manifest,'karkandcoypp/xiv','rp-v0.2.0')
            result=json.loads(index.read_text())
            self.assertEqual(result[:-1],others)
            self.assertEqual(result[-1]['DownloadLinkInstall'],'https://github.com/karkandcoypp/xiv/releases/download/rp-v0.2.0/RelicPlanner.zip')
            with self.assertRaises(ValueError):update(index,manifest,'karkandcoypp/xiv','hr-v0.2.0')
            with self.assertRaises(ValueError):update(index,manifest,'karkandcoypp/xiv','rp-v0.1.0')
