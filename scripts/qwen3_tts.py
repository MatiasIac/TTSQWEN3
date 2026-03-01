import argparse
import os
import shutil
import subprocess
import sys

import soundfile as sf
import torch
from qwen_tts import Qwen3TTSModel


def parse_args():
    parser = argparse.ArgumentParser(description="Qwen3 TTS runner.")
    parser.add_argument("--text", required=True, help="Text to synthesize.")
    parser.add_argument("--output", required=True, help="Output file path.")
    parser.add_argument("--format", choices=["mp3", "wav"], default="mp3")
    parser.add_argument("--voice", help="Override the speaker/voice.")
    parser.add_argument("--instruct", help="Override the style instruction.")
    parser.add_argument("--onnx", action="store_true", help="Use ONNX pipeline if configured.")
    return parser.parse_args()


def resolve_dtype():
    dtype_env = os.getenv("QWEN3_TTS_DTYPE", "float32").lower()
    if dtype_env == "float16":
        return torch.float16
    if dtype_env == "bfloat16":
        return torch.bfloat16
    return torch.float32


def synthesize_pytorch(text, wav_path, voice=None, instruct_override=None):
    model_id = os.getenv("QWEN3_TTS_MODEL", "Qwen/Qwen3-TTS-12Hz-0.6B-CustomVoice")
    device = os.getenv("QWEN3_TTS_DEVICE", "cpu")
    attn_impl = os.getenv("QWEN3_TTS_ATTN")

    kwargs = {
        "device_map": device,
        "dtype": resolve_dtype(),
    }
    if attn_impl:
        kwargs["attn_implementation"] = attn_impl

    model = Qwen3TTSModel.from_pretrained(model_id, **kwargs)

    speaker = voice.strip() if voice and voice.strip() else os.getenv("QWEN3_TTS_SPEAKER", "Ryan")
    language = os.getenv("QWEN3_TTS_LANGUAGE", "Auto")
    if instruct_override and instruct_override.strip():
        instruct = instruct_override.strip()
    else:
        instruct = os.getenv("QWEN3_TTS_INSTRUCT", "").strip()
    if not instruct:
        instruct = None

    wavs, sample_rate = model.generate_custom_voice(
        text=text,
        language=language,
        speaker=speaker,
        instruct=instruct,
    )
    sf.write(wav_path, wavs[0], sample_rate)


def synthesize_onnx(text, wav_path, voice=None, instruct_override=None):
    onnx_dir = os.getenv("QWEN3_ONNX_DIR")
    if not onnx_dir:
        raise RuntimeError("QWEN3_ONNX_DIR is required for --onnx.")

    synth_script = os.path.join(onnx_dir, "synthesize.py")
    if not os.path.isfile(synth_script):
        raise RuntimeError(f"ONNX synthesize.py not found at {synth_script}.")

    if voice and voice.strip():
        print("Warning: --voice is ignored in ONNX mode.", file=sys.stderr)

    model_dir = os.getenv("QWEN3_ONNX_MODEL_DIR", onnx_dir)
    language = os.getenv("QWEN3_ONNX_LANGUAGE", "english")
    if instruct_override and instruct_override.strip():
        instruct = instruct_override.strip()
    else:
        instruct = os.getenv("QWEN3_ONNX_INSTRUCT", "A clear, natural speaking voice.")
    precision = os.getenv("QWEN3_ONNX_PRECISION", "fp16")
    use_gpu = os.getenv("QWEN3_ONNX_USE_GPU", "false").lower() in ("1", "true", "yes")

    cmd = [
        sys.executable,
        synth_script,
        "--model_dir",
        model_dir,
        "--text",
        text,
        "--instruct",
        instruct,
        "--language",
        language,
        "--precision",
        precision,
        "--output",
        wav_path,
    ]
    if use_gpu:
        cmd.append("--use_gpu")

    subprocess.run(cmd, check=True)


def convert_to_mp3(wav_path, mp3_path):
    if not shutil.which("ffmpeg"):
        raise RuntimeError("ffmpeg is required for MP3 output but was not found.")

    cmd = [
        "ffmpeg",
        "-y",
        "-loglevel",
        "error",
        "-i",
        wav_path,
        "-codec:a",
        "libmp3lame",
        "-q:a",
        "2",
        mp3_path,
    ]
    subprocess.run(cmd, check=True)


def main():
    args = parse_args()

    output_path = os.path.abspath(args.output)
    output_dir = os.path.dirname(output_path)
    if output_dir:
        os.makedirs(output_dir, exist_ok=True)

    if args.format == "wav":
        wav_path = output_path
    else:
        wav_path = output_path + ".tmp.wav"

    if args.onnx:
        synthesize_onnx(args.text, wav_path, args.voice, args.instruct)
    else:
        synthesize_pytorch(args.text, wav_path, args.voice, args.instruct)

    if args.format == "mp3":
        convert_to_mp3(wav_path, output_path)
        if os.path.isfile(wav_path):
            os.remove(wav_path)


if __name__ == "__main__":
    main()
