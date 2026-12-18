import contextlib
import io
import json
import os
import sys
import types
import unittest
from pathlib import Path
from unittest.mock import patch

import edge_tts_backend


class EdgeTtsBackendTests(unittest.TestCase):
    def test_lists_voice_metadata_as_json(self):
        async def fake_list_voices():
            return [
                {
                    "ShortName": "en-US-AriaNeural",
                    "Name": "Microsoft Server Speech Text to Speech Voice",
                    "Locale": "en-US",
                    "Gender": "Female",
                }
            ]

        fake_edge_tts = types.SimpleNamespace(list_voices=fake_list_voices)
        output = io.StringIO()
        with patch.dict(sys.modules, {"edge_tts": fake_edge_tts}), contextlib.redirect_stdout(output):
            self.assertEqual(edge_tts_backend.main(["--list-voices"]), 0)

        self.assertEqual(json.loads(output.getvalue())["voices"][0]["short_name"], "en-US-AriaNeural")

    def test_synthesizes_to_requested_mp3_path(self):
        class FakeCommunicate:
            def __init__(self, text, voice, **settings):
                self.text = text
                self.voice = voice
                self.settings = settings

            def save_sync(self, path):
                Path(path).write_bytes(b"fake mp3")

        fake_edge_tts = types.SimpleNamespace(Communicate=FakeCommunicate)
        output = io.StringIO()
        destination = Path(__file__).resolve().parent / f"edge-tts-test-{os.getpid()}.mp3"
        request = io.StringIO(json.dumps({
            "text": "Hello from a neural voice.",
            "voice": "en-US-AriaNeural",
            "rate_percent": 10,
            "volume_percent": -20,
        }))
        try:
            with (
                patch.dict(sys.modules, {"edge_tts": fake_edge_tts}),
                patch("sys.stdin", request),
                contextlib.redirect_stdout(output),
            ):
                result = edge_tts_backend.main(["--synthesize", str(destination)])
            self.assertEqual(result, 0, output.getvalue())
            self.assertEqual(destination.read_bytes(), b"fake mp3")
        finally:
            destination.unlink(missing_ok=True)
        self.assertTrue(json.loads(output.getvalue())["ok"])


if __name__ == "__main__":
    unittest.main()
