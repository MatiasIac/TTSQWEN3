# TTSLocal (Qwen3-TTS)

This repo provides a C# console app that wraps the official Qwen3-TTS Python package to synthesize speech inside a Docker container.

## Quick start

1. Build the container:

```bash
docker compose build
```

2. Run a synthesis job (output saved to `./out` on the host):

```bash
docker compose run --rm tts "Hello from Qwen3 TTS" -f MP3 -n hello
```

3. WAV output example:

```bash
docker compose run --rm tts "This is a WAV file" -f WAV -n demo_wav
```

## CLI usage

```
tts [options] <text>

Options:
  -f, --format MP3|WAV   Output format (default: MP3)
  -n, --name <name>      Output file name (without extension)
  --onnx                 Use ONNX pipeline if configured
```

The text to synthesize is passed on the command line. If no text is provided, the app will read from standard input.

## Output location and volume

The container bind-mounts the repository to `/workspace`. Output files are written to `./out` in the repo by default, so they are immediately available on the host.

Override the output directory with:

```
TTS_OUTPUT_DIR=/workspace/out
```

## Model settings (PyTorch path)

The app uses `qwen-tts` by default. You can override model settings using environment variables:

- `QWEN3_TTS_MODEL` (default: `Qwen/Qwen3-TTS-12Hz-0.6B-CustomVoice`)
- `QWEN3_TTS_SPEAKER` (default: `Ryan`)
- `QWEN3_TTS_LANGUAGE` (default: `Auto`)
- `QWEN3_TTS_INSTRUCT` (optional style prompt)
- `QWEN3_TTS_DEVICE` (default: `cpu`, use `cuda:0` for GPU)
- `QWEN3_TTS_DTYPE` (`float32`, `float16`, or `bfloat16`)
- `QWEN3_TTS_ATTN` (optional attention implementation)

The first run will download model weights into `./.cache` (persisted on the host via the bind mount).

## ONNX (optional)

If you have an ONNX export (for example the community conversion on Hugging Face), you can use it by setting a local path and passing `--onnx`:

```
QWEN3_ONNX_DIR=/workspace/models/qwen3-onnx
```

Example run:

```bash
QWEN3_ONNX_DIR=/workspace/models/qwen3-onnx docker compose run --rm tts --onnx "ONNX synthesis" -f MP3 -n onnx_demo
```

Optional ONNX env vars:

- `QWEN3_ONNX_MODEL_DIR` (if model files are in a subfolder)
- `QWEN3_ONNX_LANGUAGE` (default: `english`)
- `QWEN3_ONNX_INSTRUCT` (default: `A clear, natural speaking voice.`)
- `QWEN3_ONNX_PRECISION` (default: `fp16`)
- `QWEN3_ONNX_USE_GPU` (`true`/`false`)

The ONNX path runs the `synthesize.py` entry point from the ONNX repo.
