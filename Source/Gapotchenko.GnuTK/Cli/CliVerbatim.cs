// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2025

using Gapotchenko.FX.Diagnostics;
using Gapotchenko.FX.IO;
using Gapotchenko.GnuTK.Diagnostics;

namespace Gapotchenko.GnuTK.Cli;

static class CliVerbatim
{
    public static string GetCommandToExecute(IReadOnlyList<string> arguments)
    {
        if (OperatingSystem.IsWindows())
        {
            // Environment.CommandLine can be reconstructed from argv by the runtime.
            // Only the native string preserves the shell's original spacing and quoting.
            string commandLine =
                Marshal.PtrToStringUni(NativeMethods.GetCommandLine()) ??
                throw new InternalException("Cannot read the Windows command line.");

            // The token immediately before the captured arguments is the execution
            // command (possibly bundled) or its optional "--" separator. Locate it
            // in the native string, which can include a host prefix such as "dotnet".
            string boundary = Environment.GetCommandLineArgs()[^(arguments.Count + 1)];
            var reader = new PositionTrackingTextReader(new StringReader(commandLine));
            foreach (string token in CommandLine.Split(reader))
            {
                if (token == boundary)
                    return commandLine[(int)reader.Position..];
            }

            throw new InternalException("Cannot extract a verbatim command from the command line.");
        }
        else
        {
            return CommandLine.Build(arguments);
        }
    }

    [SupportedOSPlatform("windows")]
    static class NativeMethods
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern nint GetCommandLine();
    }
}
