using System.Diagnostics;

namespace TtsLocal;

internal static class Program
{
    private enum OutputFormat
    {
        Mp3,
        Wav
    }

    private sealed record CliOptions(string? OutputName, OutputFormat Format, bool UseOnnx, string? Voice, string? Instruct);

    private static int Main(string[] args)
    {
        try
        {
            var options = ParseArgs(args, out var textParts);
            var text = string.Join(" ", textParts).Trim();

            if (string.IsNullOrWhiteSpace(text))
            {
                if (Console.IsInputRedirected)
                {
                    text = Console.In.ReadToEnd().Trim();
                }

                if (string.IsNullOrWhiteSpace(text))
                {
                    PrintUsage();
                    return 2;
                }
            }

            var repoRoot = FindRepoRoot();
            var outputDir = ResolveOutputDir(repoRoot);
            Directory.CreateDirectory(outputDir);

            var outputName = ResolveOutputName(options.OutputName, options.Format);
            var outputPath = Path.Combine(outputDir, outputName);

            var scriptPath = FindScriptPath(repoRoot);
            RunPython(scriptPath, text, outputPath, options.Format, options.UseOnnx, options.Voice, options.Instruct);

            Console.WriteLine($"Saved: {outputPath}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"ERROR: {ex.Message}");
            return 1;
        }
    }

    private static CliOptions ParseArgs(string[] args, out List<string> textParts)
    {
        textParts = new List<string>();
        string? name = null;
        string? voice = null;
        string? instruct = null;
        var format = OutputFormat.Mp3;
        var useOnnx = false;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];

            if (arg.Equals("-f", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("--format", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    throw new ArgumentException("Missing value for -f/--format.");
                }

                var value = args[++i];
                if (value.Equals("mp3", StringComparison.OrdinalIgnoreCase))
                {
                    format = OutputFormat.Mp3;
                }
                else if (value.Equals("wav", StringComparison.OrdinalIgnoreCase))
                {
                    format = OutputFormat.Wav;
                }
                else
                {
                    throw new ArgumentException("Invalid format. Use MP3 or WAV.");
                }

                continue;
            }

            if (arg.Equals("-n", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("--name", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    throw new ArgumentException("Missing value for -n/--name.");
                }

                name = args[++i];
                continue;
            }

            if (arg.Equals("-v", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("--voice", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    throw new ArgumentException("Missing value for -v/--voice.");
                }

                voice = args[++i];
                continue;
            }

            if (arg.Equals("-i", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("--instruct", StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 >= args.Length)
                {
                    throw new ArgumentException("Missing value for -i/--instruct.");
                }

                instruct = args[++i];
                continue;
            }

            if (arg.Equals("--onnx", StringComparison.OrdinalIgnoreCase))
            {
                useOnnx = true;
                continue;
            }

            textParts.Add(arg);
        }

        return new CliOptions(name, format, useOnnx, voice, instruct);
    }

    private static string ResolveOutputName(string? name, OutputFormat format)
    {
        var ext = format == OutputFormat.Mp3 ? ".mp3" : ".wav";

        if (string.IsNullOrWhiteSpace(name))
        {
            name = $"tts_{DateTime.Now:yyyyMMdd_HHmmss}";
        }

        name = SanitizeFileName(name);

        var currentExt = Path.GetExtension(name);
        if (!string.IsNullOrEmpty(currentExt))
        {
            name = Path.GetFileNameWithoutExtension(name);
        }

        return name + ext;
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var ch in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(ch, '_');
        }

        return name.Trim();
    }

    private static string ResolveOutputDir(string repoRoot)
    {
        var outputDir = Environment.GetEnvironmentVariable("TTS_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(outputDir))
        {
            return Path.Combine(repoRoot, "out");
        }

        return Path.IsPathRooted(outputDir)
            ? outputDir
            : Path.Combine(repoRoot, outputDir);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null)
        {
            var scriptsDir = Path.Combine(dir.FullName, "scripts");
            if (Directory.Exists(scriptsDir))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root (missing scripts/ directory).");
    }

    private static string FindScriptPath(string repoRoot)
    {
        var script = Path.Combine(repoRoot, "scripts", "qwen3_tts.py");
        if (!File.Exists(script))
        {
            throw new FileNotFoundException("Python script not found.", script);
        }

        return script;
    }

    private static void RunPython(
        string scriptPath,
        string text,
        string outputPath,
        OutputFormat format,
        bool useOnnx,
        string? voice,
        string? instruct)
    {
        var pythonExe = Environment.GetEnvironmentVariable("PYTHON_EXE") ?? "python3";
        var formatArg = format == OutputFormat.Mp3 ? "mp3" : "wav";

        var psi = new ProcessStartInfo
        {
            FileName = pythonExe,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        psi.ArgumentList.Add(scriptPath);
        psi.ArgumentList.Add("--text");
        psi.ArgumentList.Add(text);
        psi.ArgumentList.Add("--output");
        psi.ArgumentList.Add(outputPath);
        psi.ArgumentList.Add("--format");
        psi.ArgumentList.Add(formatArg);
        if (!string.IsNullOrWhiteSpace(voice))
        {
            psi.ArgumentList.Add("--voice");
            psi.ArgumentList.Add(voice.Trim());
        }

        if (!string.IsNullOrWhiteSpace(instruct))
        {
            psi.ArgumentList.Add("--instruct");
            psi.ArgumentList.Add(instruct.Trim());
        }

        if (useOnnx)
        {
            psi.ArgumentList.Add("--onnx");
        }

        using var process = new Process { StartInfo = psi };
        process.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data))
            {
                Console.WriteLine(e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrEmpty(e.Data))
            {
                Console.Error.WriteLine(e.Data);
            }
        };

        if (!process.Start())
        {
            throw new InvalidOperationException("Failed to start python process.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Python TTS process failed with exit code {process.ExitCode}.");
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine("Usage: tts [options] <text>");
        Console.WriteLine("Options:");
        Console.WriteLine("  -f, --format MP3|WAV   Output format (default: MP3)");
        Console.WriteLine("  -n, --name <name>      Output file name (without extension)");
        Console.WriteLine("  -v, --voice <voice>    Override the speaker/voice");
        Console.WriteLine("  -i, --instruct <text>  Override the style instruction");
        Console.WriteLine("  --onnx                 Use ONNX pipeline if configured");
    }
}
