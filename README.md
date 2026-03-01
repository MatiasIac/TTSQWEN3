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

3. Override the voice and speaking style:

```bash
docker compose run --rm tts "Hello from Ryan in a very happy tone" -v Ryan -i "Very happy and upbeat." -n happy_ryan
```

4. WAV output example:

```bash
docker compose run --rm tts "This is a WAV file" -f WAV -n demo_wav
```

## CLI usage

```
tts [options] <text>

Options:
  -f, --format MP3|WAV   Output format (default: MP3)
  -n, --name <name>      Output file name (without extension)
  -v, --voice <voice>    Override the speaker/voice
  -i, --instruct <text>  Override the style instruction
  --onnx                 Use ONNX pipeline if configured
```

The text to synthesize is passed on the command line. If no text is provided, the app will read from standard input.

If `-v` is omitted, the app uses the existing default speaker (`Ryan`) or `QWEN3_TTS_SPEAKER` if you changed it in the environment. If `-i` is omitted, the app keeps the current default instruction behavior from the environment (`QWEN3_TTS_INSTRUCT` for the PyTorch path, `QWEN3_ONNX_INSTRUCT` for the ONNX path).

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

The `-v` and `-i` CLI options override these defaults for a single run without changing the environment.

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

The ONNX path runs the `synthesize.py` entry point from the ONNX repo. In ONNX mode, `-i` still overrides the instruction text, but `-v` is ignored because the current ONNX wrapper does not expose a speaker parameter.
