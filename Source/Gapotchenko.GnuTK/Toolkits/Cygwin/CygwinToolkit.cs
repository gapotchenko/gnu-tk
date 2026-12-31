// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2025

using Gapotchenko.FX.Collections.Generic;
using Gapotchenko.GnuTK.Diagnostics;
using Gapotchenko.GnuTK.Helpers;
using Gapotchenko.Shields.Cygwin.Deployment;
using System.Text;

namespace Gapotchenko.GnuTK.Toolkits.Cygwin;

sealed class CygwinToolkit(
    CygwinToolkitFamily family,
    ICygwinSetupInstance setupInstance,
    ToolkitTraits traits) :
    IScriptableToolkit,
    IToolkitEnvironment
{
    public string Name => "cygwin";

    public string Description => setupInstance.DisplayName;

    public string? InstallationPath => setupInstance.InstallationPath;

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
        // The POSIX shell of Cygwin is Bash in disguise.
        return ExecuteShell(
            command,
            arguments,
            environment,
            ["-e", "-o", "pipefail"]);
    }

    public int ExecuteShellFile(string path, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string?> environment, ToolkitExecutionOptions options)
    {
        return ExecuteShell(
            "exec sh \"$0\" \"$@\"",
            [path, .. arguments],
            environment,
            null);
    }

    int ExecuteShell(
        string command,
        IReadOnlyList<string> commandArguments,
        IReadOnlyDictionary<string, string?> environment,
        IEnumerable<string>? extraShellArguments)
    {
        string shellPath = GetShellPath();

        var psi = new ProcessStartInfo
        {
            FileName = shellPath
        };

        var processEnvironment = psi.Environment;
        ToolkitEnvironment.CombineWith(processEnvironment, environment);
        ConfigureShellEnvironment(processEnvironment);

        // Launch the shell in POSIX mode to discourage usage of non-standard features.
        // This also makes a shell to start a lot faster.
        const bool posixifyShell = true;

        bool posixlyCorrect = processEnvironment.ContainsKey(ToolkitEnvironment.PosixlyCorrect);
        if (posixifyShell || posixlyCorrect)
        {
            // POSIX-compliant behavior requires us to add a lookup path for the shell directory.
            // Otherwise, the files in the shell directory cannot be found by the shell.
            ToolkitEnvironment.PrependPaths(processEnvironment, Path.GetDirectoryName(shellPath));
        }

        var shellArguments = psi.ArgumentList;
        if (posixifyShell && !posixlyCorrect)
            shellArguments.Add("-posix");
        shellArguments.Add("-l");
        if (extraShellArguments != null)
            shellArguments.AddRange(extraShellArguments);
        shellArguments.Add("-c");

        var commandBuilder = new StringBuilder();
        if (!posixlyCorrect)
        {
            // 'sh.exe' forcibly sets 'POSIXLY_CORRECT' environment variable.
            // Unset it if not instructed by a user.
            commandBuilder.Append("unset POSIXLY_CORRECT;");
        }
        commandBuilder.Append(m_Runtime.AdjustCommandLineArgument(command));
        shellArguments.Add(commandBuilder.ToString());

        if (commandArguments is [])
            shellArguments.Add(shellPath);
        else
            shellArguments.AddRange(commandArguments.Select(m_Runtime.AdjustCommandLineArgument));

        return ProcessHelper.ExecuteCommand(psi);
    }

    string GetShellPath()
    {
        string shellPath = setupInstance.ResolvePath(Path.Join("bin", "sh.exe"));
        if (!File.Exists(shellPath))
            throw new ProgramException(DiagnosticMessages.ModuleNotFound(shellPath));
        return shellPath;
    }

    public IReadOnlyDictionary<string, string?> Environment => field ??= GetEnvironmentCore();

    IReadOnlyDictionary<string, string?> GetEnvironmentCore()
    {
        var environment = ToolkitEnvironment.Create();

        string binPath = setupInstance.ResolvePath("bin");
        if (Directory.Exists(binPath))
            environment["PATH"] = binPath;

        return environment;
    }

    void ConfigureShellEnvironment(IDictionary<string, string?> environment)
    {
        ToolkitEnvironment.SetDefaultCharacterLocale(environment, "C.UTF-8");

        // Cygwin will not do 'cd "${HOME}"' if 'CHERE_INVOKING' environment variable is defined.
        environment["CHERE_INVOKING"] = "1";

        MapPath("GNU_TK");

        void MapPath(string name)
        {
            if (environment.TryGetValue(name, out string? value) && !string.IsNullOrEmpty(value))
                environment[name] = ConvertPathToGuestFormat(value, ToolkitPathConversionOptions.None);
        }
    }

    public string ConvertPathToGuestFormat(string path, ToolkitPathConversionOptions options) =>
        m_Runtime.ConvertPathToGuestFormat(path, options);

    public string ConvertPathToHostFormat(string path, ToolkitPathConversionOptions options) =>
        m_Runtime.ConvertPathToHostFormat(path, options);

    readonly CygwinRuntime m_Runtime = new(
        getToolPath: name => setupInstance.ResolvePath(Path.Join("bin", name)));
}
