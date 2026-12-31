// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2025

using Gapotchenko.FX.Collections.Generic;

namespace Gapotchenko.GnuTK.Tests;

static class ShellServices
{
    public static int ExecuteProcess(
        string filePath,
        IEnumerable<string> arguments,
        string? workingDirectory = null,
        IReadOnlyDictionary<string, string?>? environment = null,
        TextWriter? output = null,
        TextWriter? error = null,
        string? input = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = filePath,
            CreateNoWindow = true,
            RedirectStandardInput = input != null,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        psi.ArgumentList.AddRange(arguments);

        if (workingDirectory != null)
            psi.WorkingDirectory = workingDirectory;

        if (environment != null)
        {
            var processEnvironment = psi.Environment;
            foreach (var (key, value) in environment)
                processEnvironment[key] = value;
        }

        using var process =
            Process.Start(psi) ??
            throw new InvalidOperationException(string.Format("Cannot start process '{0}'.", psi.FileName));

        process.OutputDataReceived += (sender, e) => Process_DataReceived(output ?? Console.Out, e);
        process.ErrorDataReceived += (sender, e) => Process_DataReceived(error ?? Console.Error, e);

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (input != null)
        {
            using var writer = process.StandardInput;
            writer.Write(input);
        }

        process.WaitForExit();
        return process.ExitCode;
    }

    static void Process_DataReceived(TextWriter writer, DataReceivedEventArgs e)
    {
        if (e.Data is { } data)
            writer.WriteLine(data);
    }
}
