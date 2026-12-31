// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2025

using Gapotchenko.GnuTK.Diagnostics;

namespace Gapotchenko.GnuTK.Helpers;

static class ProcessHelper
{
    public static int ExecuteCommand(ProcessStartInfo psi)
    {
        // Keyboard signals can reach both GNU-TK and its child on a shared Windows
        // console or in the same foreground process group on Unix. Let the child handle them.
        using var sigIntRegistration = PosixSignalRegistration.Create(PosixSignal.SIGINT, IgnorePosixSignal);
        using var sigQuitRegistration = PosixSignalRegistration.Create(PosixSignal.SIGQUIT, IgnorePosixSignal);

        using var process = StartProcess(psi);
        process.WaitForExit();

        return process.ExitCode;
    }

    static void IgnorePosixSignal(PosixSignalContext context)
    {
        context.Cancel = true;
    }

    public static int ExecuteApplet(ProcessStartInfo psi, TextWriter output, TextWriter? error = null)
    {
        // Keep the caller's input for the command. Even a helper such as
        // 'wsl.exe --exec wslpath' can otherwise read ahead from a pipe.
        psi.RedirectStandardInput = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = error != null;
#if NET11_0_OR_GREATER
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
            psi.KillOnParentExit = true;
#endif

        using var process = StartProcess(psi);

        // Standard input.
        process.StandardInput.Close();

        // Standard output.
        bool hasOutput = false;
        process.OutputDataReceived += (sender, e) => Process_DataReceived(output, ref hasOutput, e);
        process.BeginOutputReadLine();

        // Standard error.
        if (error != null)
        {
            bool hasError = false;
            process.ErrorDataReceived += (sender, e) => Process_DataReceived(error, ref hasError, e);
            process.BeginErrorReadLine();
        }

        process.WaitForExit();

        return process.ExitCode;

        static void Process_DataReceived(TextWriter writer, ref bool hasText, DataReceivedEventArgs e)
        {
            if (e.Data is { } data)
            {
                if (hasText)
                    writer.WriteLine();
                writer.Write(data);
                hasText = true;
            }
        }
    }

    static Process StartProcess(ProcessStartInfo psi)
    {
        try
        {
            return
                Process.Start(psi) ??
                throw new DiagnosticException(
                    DiagnosticMessages.CannotStartProcess(psi.FileName),
                    DiagnosticCode.ProcessStartError);
        }
        catch (Win32Exception e)
        {
            throw new DiagnosticException(e, DiagnosticCode.ProcessStartError);
        }
    }
}
