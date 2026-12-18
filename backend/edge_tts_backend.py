"""Small JSON-in/JSON-out adapter for the optional edge-tts dependency."""

from __future__ import annotations

import argparse
import asyncio
import json
import sys
from pathlib import Path
from typing import Any


def list_voices() -> int:
    import edge_tts

    voices = asyncio.run(edge_tts.list_voices())
    result = [
        {
            "short_name": voice["ShortName"],
            "name": voice.get("Name", voice["ShortName"]),
            "locale": voice.get("Locale", ""),
            "gender": voice.get("Gender", ""),
        }
        for voice in voices
        if voice.get("ShortName")
    ]
    json.dump({"voices": result}, sys.stdout, ensure_ascii=False)
    sys.stdout.write("\n")
    return 0


def synthesize(destination: str) -> int:
    import edge_tts

    request = json.load(sys.stdin)
    text = request.get("text")
    voice = request.get("voice")
    if not isinstance(text, str) or not text.strip():
        raise ValueError("There is no text to speak.")
    if not isinstance(voice, str) or not voice.strip():
        raise ValueError("Select an online neural voice.")

    rate = max(-50, min(50, int(request.get("rate_percent", 0))))
    volume = max(-80, min(0, int(request.get("volume_percent", 0))))
    output_path = Path(destination)
    output_path.parent.mkdir(parents=True, exist_ok=True)

    communicator = edge_tts.Communicate(
        text,
        voice,
        rate=f"{rate:+d}%",
        volume=f"{volume:+d}%",
    )
    communicator.save_sync(str(output_path))
    if not output_path.is_file() or output_path.stat().st_size == 0:
        raise RuntimeError("The online speech service returned no audio.")

    json.dump({"ok": True}, sys.stdout)
    sys.stdout.write("\n")
    return 0


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser()
    actions = parser.add_mutually_exclusive_group(required=True)
    actions.add_argument("--list-voices", action="store_true")
    actions.add_argument("--synthesize", metavar="OUTPUT_MP3")
    args = parser.parse_args(argv)

    try:
        if args.list_voices:
            return list_voices()
        return synthesize(args.synthesize)
    except Exception as error:  # Return a compact error to the C# caller.
        json.dump({"error": str(error) or error.__class__.__name__}, sys.stdout, ensure_ascii=False)
        sys.stdout.write("\n")
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
