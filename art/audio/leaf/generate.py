"""Generate candidate Leaf takes offline with Qwen3-TTS-12Hz-1.7B-Base."""
import argparse
import json
from pathlib import Path

import soundfile as sf
import torch
from qwen_tts import Qwen3TTSModel

ROOT = Path(__file__).resolve().parent
TAKES = {
    "L1": (23671, "Ooh! Hmm? Aaah! Hehehe! Mmm! Ahhh..."),
    "L2": (23715, "Hee hee hee! Hahaha! Hehehe! Ahahaha!"),
    "L3": (23928, "Whee! Yoo-hoo! Woohoo! Ooh!"),
    "L4": (24055, "Hmm? Mmm-hmm! Hmm... Mmmmm! Ahh..."),
    "L5": (24198, "Ah! Achoo! Achoo! Huh? Ahhh..."),
    "L6": (27123, "Mmmmm... Mmmmm! Hmmmmm... Mmm!"),
    "L8": (29622, "Woohoo! Hmm? Ooh! Hee hee hee! Mmmm! Ahh..."),
    "L9": (32711, "Ooh! Woo! Whee! Woohoo!"),
}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("model", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.mkdir(exist_ok=True, parents=True)
    model = Qwen3TTSModel.from_pretrained(
        str(args.model.resolve()), device_map="cuda:0", dtype=torch.bfloat16,
        attn_implementation="sdpa", local_files_only=True,
    )
    settings = json.loads((ROOT / "D8.json").read_text(encoding="utf-8"))["settings"]
    settings.pop("instruct")
    prompt = model.create_voice_clone_prompt(
        ref_audio=str(ROOT / "D8.wav"), ref_text=settings.pop("text"),
        x_vector_only_mode=False,
    )
    settings["max_new_tokens"] = 110
    for name, (seed, line) in TAKES.items():
        path = args.output / f"{name}.wav"
        if path.exists():
            continue
        print("Generating", name, flush=True)
        torch.manual_seed(seed)
        audio, rate = model.generate_voice_clone(
            text=line, voice_clone_prompt=prompt, **settings
        )
        sf.write(path, audio[0], rate, subtype="FLOAT")
        print(name, rate, len(audio[0]) / rate, flush=True)


if __name__ == "__main__":
    main()
