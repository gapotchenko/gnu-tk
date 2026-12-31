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

        using var process =
            Process.Start(psi) ??
            throw new InvalidOperationException(DiagnosticMessages.CannotStartProcess(psi.FileName));
        process.WaitForExit();

        return process.ExitCode;
    }

    static void IgnorePosixSignal(PosixSignalContext context)
    {
        context.Cancel = true;
    }

    public static int ExecuteApplet(ProcessStartInfo psi, TextWriter output)
    {
        psi.RedirectStandardOutput = true;
#if NET11_0_OR_GREATER
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
            psi.KillOnParentExit = true;
#endif

        using var process =
            Process.Start(psi) ??
            throw new InvalidOperationException(DiagnosticMessages.CannotStartProcess(psi.FileName));

        bool hasOutput = false;

        void Process_OutputDataReceived(object sender, DataReceivedEventArgs e)
        {
            if (e.Data is { } data)
            {
                if (hasOutput)
                    output.WriteLine();
                output.Write(data);
                hasOutput = true;
            }
        }

        process.OutputDataReceived += Process_OutputDataReceived;
        process.BeginOutputReadLine();

        process.WaitForExit();

        return process.ExitCode;
    }
}
