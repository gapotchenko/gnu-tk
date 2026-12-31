// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2025

using Gapotchenko.FX.Collections.Generic;
using Gapotchenko.GnuTK.Helpers;
using Gapotchenko.GnuTK.Hosting;
using Gapotchenko.GnuTK.IO;
using Gapotchenko.Shields.BusyBox.Deployment;

namespace Gapotchenko.GnuTK.Toolkits.BusyBox;

sealed class BusyBoxToolkit(
    BusyBoxToolkitFamily family,
    IBusyBoxSetupInstance setupInstance,
    ToolkitTraits traits) :
    IScriptableToolkit
{
    public string Name => "busybox";

    public string Description => setupInstance.DisplayName;

    public string? InstallationPath => setupInstance.ResolvePath(setupInstance.ProductPath);

    public ToolkitTraits Traits => traits;

    public IToolkitFamily Family => family;

    public int ExecuteFile(string path, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string?> environment, ToolkitExecutionOptions options)
    {
        // 'exec' replaces the current shell process with the specified program or command.
        return ExecuteShellCommand(
            "exec \"$0\" \"$@\"",
            [path, .. arguments],
            environment,
            options);
    }

    public int ExecuteShellCommand(string command, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string?> environment, ToolkitExecutionOptions options)
    {
        return ExecuteShell(
            ["-e", "-o", "pipefail", "-c", command, .. arguments],
            environment);
    }

    public int ExecuteShellFile(string path, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string?> environment, ToolkitExecutionOptions options)
    {
        return ExecuteShell(
            [path, .. arguments],
            environment);
    }

    int ExecuteShell(
        IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string?> environment)
    {
        return ExecuteApplet("sh", arguments, environment);
    }

    int ExecuteApplet(
        string applet,
        IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string?> environment)
    {
        string busyboxPath = setupInstance.ResolvePath(setupInstance.ProductPath);

        var psi = new ProcessStartInfo
        {
            FileName = busyboxPath
        };

        ToolkitEnvironment.CombineWith(psi.Environment, environment);

        // Let the shell expand wildcards in shell code.
        // BusyBox for Windows would otherwise expand them in literal arguments
        // before the shell sees them.
        if (OperatingSystem.IsWindows())
            psi.Environment["BB_GLOBBING"] = "0";

        var busyboxArguments = psi.ArgumentList;
        busyboxArguments.Add(applet);
        busyboxArguments.AddRange(arguments);

        return ProcessHelper.ExecuteCommand(psi);
    }

    public string ConvertPathToGuestFormat(string path, ToolkitPathConversionOptions options)
    {
        if (path.Length == 0)
            return path;

        if (options.HasFlag(ToolkitPathConversionOptions.Absolute))
            path = Path.GetFullPath(path);

        return path.Replace(Path.DirectorySeparatorChar, '/');
    }

    public string ConvertPathToHostFormat(string path, ToolkitPathConversionOptions options)
    {
        if (path.Length == 0)
            return path;

        if (HostEnvironment.FilePathFormat == FilePathFormat.Windows)
        {
            path = path.Replace('/', '\\');

            if (path == "~" || path.StartsWith(@"~\", StringComparison.Ordinal))
            {
                string? home = Environment.GetEnvironmentVariable("HOME");
                if (string.IsNullOrEmpty(home))
                    home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

                home = home.Replace('/', '\\');
                path = path.Length == 1 ? home : home.TrimEnd('\\') + path[1..];
            }
        }

        if (options.HasFlag(ToolkitPathConversionOptions.Absolute))
            path = Path.GetFullPath(path);

        return path;
    }
}
