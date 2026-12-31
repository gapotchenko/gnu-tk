// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2025

using Gapotchenko.FX.AppModel;
using Gapotchenko.FX.Linq;
using Gapotchenko.GnuTK.Cli;
using Gapotchenko.GnuTK.Diagnostics;
using Gapotchenko.GnuTK.Hosting;
using Gapotchenko.GnuTK.IO;
using Gapotchenko.GnuTK.Toolkits;
using Gapotchenko.Shields.Microsoft.Wsl.Runtime;
using System.Text;

namespace Gapotchenko.GnuTK;

/// <summary>
/// The GNU-TK engine.
/// </summary>
sealed class Engine
{
    /// <summary>
    /// Gets or initializes the names of toolkits to use.
    /// </summary>
    /// <value>
    /// The names of toolkits to use,
    /// or <see langword="null"/> to select the toolkit automatically.
    /// </value>
    public IReadOnlyList<string>? ToolkitNames { get; init; }

    /// <summary>
    /// Gets or initializes a list of portable toolkit paths.
    /// </summary>
    public IReadOnlyList<string> ToolkitPaths { get; init; } = [];

    /// <summary>
    /// Gets or initializes the toolkit isolation levels to use.
    /// </summary>
    /// <value>
    /// The toolkit isolation levels to use,
    /// or <see langword="null"/> to not impose restrictions on isolation levels.
    /// </value>
    public IReadOnlyList<ToolkitIsolation>? IsolationLevels { get; init; }

    /// <summary>
    /// Gets or initializes a value indicating whether to
    /// use a toolkit with strict GNU semantics.
    /// </summary>
    public bool Strict { get; init; }

    /// <summary>
    /// Gets or initializes a value indicating whether to
    /// enable POSIX-compliant behavior.
    /// </summary>
    public bool Posix { get; init; }

    /// <summary>
    /// Gets or initializes a value indicating whether to
    /// suppress auxiliary messages.
    /// </summary>
    public bool Quiet { get; init; }

    /// <summary>
    /// Executes the specified shell command line.
    /// </summary>
    /// <param name="arguments">The shell command-line arguments.</param>
    /// <returns>The exit code.</returns>
    public int ExecuteShellCommandLine(IReadOnlyList<string> arguments)
    {
        if (!arguments.Any(HasWildcards))
            return ExecuteShellCommand("\"$0\" \"$@\"", arguments);

        // Expand patterns in the guest shell after path translation. An empty IFS
        // prevents word splitting, and quoting the other arguments preserves empty
        // strings. Only positional references are inserted into the shell code.
        var command = new StringBuilder("IFS=; set --");
        for (int i = 0; i < arguments.Count; ++i)
        {
            if (HasWildcards(arguments[i]))
                command.Append(" ${").Append(i).Append('}');
            else
                command.Append(" \"${").Append(i).Append("}\"");
        }
        command.Append("; unset IFS; \"$@\"");
        return ExecuteShellCommand(command.ToString(), arguments);

        static bool HasWildcards(string argument) => argument.AsSpan().IndexOfAny('*', '?', '[') >= 0;
    }

    /// <summary>
    /// Executes the specified shell command.
    /// </summary>
    /// <param name="command">The shell command to execute.</param>
    /// <param name="arguments">The command arguments.</param>
    /// <param name="verbatim">The value indicating whether to pass command-line arguments as-is, without escaping.</param>
    /// <returns>The exit code.</returns>
    public int ExecuteShellCommand(string command, IReadOnlyList<string> arguments, bool verbatim = false)
    {
        var toolkit = GetToolkit();
        return toolkit.ExecuteShellCommand(
            command,
            verbatim
                ? arguments
                : PrepareCommandArguments(toolkit, arguments),
            GetToolkitExecutionEnvironment(),
            GetToolkitExecutionOptions());
    }

    /// <summary>
    /// Executes the specified shell file.
    /// </summary>
    /// <param name="path">The path of a shell file to execute.</param>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The exit code.</returns>
    public int ExecuteShellFile(string path, IReadOnlyList<string> arguments)
    {
        if (path is "-")
        {
            // Read the pipe directly: /dev/stdin cannot always be reopened or mapped
            // into the guest. The first argument to sh -c supplies $0, not $1.
            return ExecuteShellCommand(
                "exec sh -s -- \"$@\"",
                ["sh", .. arguments]);
        }
        else
        {
            var toolkit = GetToolkit();
            return toolkit.ExecuteShellFile(
                TranslateFilePath(toolkit, path),
                PrepareCommandArguments(toolkit, arguments),
                GetToolkitExecutionEnvironment(),
                GetToolkitExecutionOptions());
        }
    }

    /// <summary>
    /// Executes the specified file in a GNU environment.
    /// </summary>
    /// <param name="path">The path of a file to execute.</param>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The exit code.</returns>
    public int ExecuteFile(string path, IReadOnlyList<string> arguments)
    {
        var toolkit = GetToolkit();

        return toolkit.ExecuteFile(
            TranslateFilePath(toolkit, path),
            PrepareCommandArguments(toolkit, arguments),
            GetToolkitExecutionEnvironment(),
            GetToolkitExecutionOptions());
    }

    static string TranslateFilePath(IScriptableToolkit toolkit, string path)
    {
        if (path.Length == 0)
            throw new DiagnosticException(DiagnosticMessages.InvalidProgramArguments, DiagnosticCode.InvalidProgramArguments);

        // Resolve Windows paths on the host before conversion. Otherwise a leading
        // slash can refer to the guest root, and wslpath can strip a leading "./".
        if (OperatingSystem.IsWindows())
            return toolkit.ConvertPathToGuestFormat(Path.GetFullPath(path), ToolkitPathConversionOptions.None);

        // Keep Unix paths intact (including symbolic links) and avoid a PATH search for bare names.
        return Path.GetDirectoryName(path) is [] ? "./" + path : path;
    }

    static IReadOnlyList<string> PrepareCommandArguments(IScriptableToolkit toolkit, IReadOnlyList<string> arguments)
    {
        if (toolkit.Family.Traits.HasFlag(ToolkitFamilyTraits.PathConversion))
        {
            // A drive-like prefix can also occur in ordinary command arguments.
            return [.. arguments.Select(argument => ConvertPathToGuestFormat(toolkit, argument, ToolkitPathConversionOptions.BestEffort, false))];
        }
        else
        {
            return arguments;
        }
    }

    IScriptableToolkit GetToolkit()
    {
        var names = ToolkitNames;
        return
            TryGetToolkit(EnumerateToolkits(), names) ??
            throw new DiagnosticException(
                DiagnosticMessages.SuitableToolkitNotFound(names),
                DiagnosticCode.SuitableToolkitNotFound);
    }

    IReadOnlyDictionary<string, string?> GetToolkitExecutionEnvironment()
    {
        var environment = ToolkitEnvironment.Create();

        if (Posix)
            environment[ToolkitEnvironment.PosixlyCorrect] = string.Empty;

        if (ToolkitNames is { } toolkitNames)
            environment["GNU_TK_TOOLKIT"] = string.Join(',', toolkitNames);
        if (Strict)
            environment["GNU_TK_STRICT"] = string.Empty;
        if (IsolationLevels is { } isolationLevels)
            environment["GNU_TK_ISOLATION"] = string.Join(',', isolationLevels.Select(ToolkitIsolationFormatter.GetString));

        var version = AppInformation.Current.ProductVersion;
        // Version in YYYYmmbb format (2025.9.3 -> 20250903).
        environment["GNU_TK_VERSION"] = Invariant($"{version.Major:D4}{version.Minor:D2}{version.Build:D2}");

        environment["GNU_TK_HOST_OS"] = HostEnvironment.OSName.ToLowerInvariant();

        return environment;
    }

    ToolkitExecutionOptions GetToolkitExecutionOptions()
    {
        var options = ToolkitExecutionOptions.None;
        if (Strict)
            options |= ToolkitExecutionOptions.Strict;
        return options;
    }

    /// <summary>
    /// Lists all available toolkits.
    /// </summary>
    public void ListToolkits()
    {
        bool quiet = Quiet;

        bool hasToolkits = false;

        foreach (var toolkit in EnumerateToolkits().OrderBy(x => x.Name))
        {
            const int delimiterWidth = 2;
            const int nameColumnWidth = 17 + delimiterWidth;
            const int descriptionColumnWidth = 25 + delimiterWidth;

            if (!hasToolkits)
            {
                if (!quiet)
                {
                    using (TuiStyles.Scope.Title(Console.Out))
                        Console.Write("Available GNU Toolkits");
                    Console.WriteLine();

                    Console.WriteLine();
                }

                Console.Write("Name".PadRight(nameColumnWidth));
                Console.Write("Description".PadRight(descriptionColumnWidth));
                Console.WriteLine("Location");

                Console.WriteLine("------------------------------------------------------------------------------");

                hasToolkits = true;
            }

            Console.Write(toolkit.Name.PadRight(nameColumnWidth));
            Console.Write(toolkit.Description.PadRight(descriptionColumnWidth));
            Console.Write(GetToolkitLocation(toolkit));
            Console.WriteLine();
        }

        if (!hasToolkits)
            Console.WriteLine("No available GNU toolkits are found.");

        if (quiet)
            return;

        // Be kind and helpful by providing automatically generated tips.

        Console.WriteLine();

        using (TuiStyles.Scope.Title(Console.Out))
            Console.Write("Tips:");
        Console.WriteLine();

        var families =
            EnumerateToolkitFamilies()
            .Where(family => (family.Traits & ToolkitFamilyTraits.Unofficial) == 0)
            .Memoize();

        if (!families.Any())
        {
            if (Strict && ToolkitServices.SupportedToolkitFamilies.Count != 0)
            {
                Console.WriteLine(
                    """
                      - GNU-TK is not aware of any toolkits with strict GNU semantics that can be
                        used on this operating system
                    """);
            }
            else
            {
                Console.WriteLine(
                    """
                      - GNU-TK is not aware of any GNU toolkits that can be used on this operating
                        system
                    """);
            }
        }
        else
        {
            var traits = families.Select(x => x.Traits).Aggregate((a, b) => a | b);

            if (traits.HasFlag(ToolkitFamilyTraits.Installable))
            {
                Console.WriteLine(
                    """
                      - You can install a supported GNU toolkit to add it to the list:
                        https://gapt.ch/help/gnu-tk/install-toolkits
                    """);
            }

            if (traits.HasFlag(ToolkitFamilyTraits.Portable))
            {
                char ps = Path.PathSeparator;
                Console.WriteLine(
                    $"""
                      - You can use 'GNU_TK_TOOLKIT_PATH' environment variable to specify the
                        directory paths of portable GNU toolkits, separated by a '{ps}' character
                    """);
            }

            if ((traits & ToolkitFamilyTraits.DeploymentMask) != 0)
            {
                string os = HostEnvironment.OSName;
                var deployableFamilies = families.Where(x => (x.Traits & ToolkitFamilyTraits.DeploymentMask) != 0);
                string supportedToolkits = string.Join(", ", deployableFamilies.Select(x => x.InformativeName ?? x.Name).Order());
                Console.WriteLine(
                    $"""
                      - GNU toolkits supported on {os}: {supportedToolkits}
                    """);
            }
            else
            {
                Console.WriteLine(
                    """
                      - GNU-TK is not aware of any GNU toolkits that can be used on this operating
                        system alongside the default one(s)
                    """);
            }
        }
    }

    /// <summary>
    /// Checks the toolkit.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> if the toolkit passes all checks;
    /// otherwise, <see langword="false"/>.
    /// </returns>
    public bool CheckToolkit()
    {
        bool quiet = Quiet;

        var toolkits = EnumerateToolkits().Memoize();
        var names = ToolkitNames;
        var toolkit = TryGetToolkit(toolkits, names);

        if (toolkit is null)
        {
            var error = Console.Error;

            if (toolkits.Any() ||
                Strict && EnumerateToolkits(ToolkitServices.SupportedToolkitFamilies).Any())
            {
                using (TuiStyles.Scope.Error(error))
                {
                    TuiStyles.ErrorPrologue(error, DiagnosticCode.SuitableToolkitNotFound);
                    if (Strict)
                        error.Write(DiagnosticMessages.SuitableStrictToolkitNotFound(names));
                    else
                        error.Write(DiagnosticMessages.SuitableToolkitNotFound(names));
                }
                error.WriteLine();

                if (!quiet)
                {
                    error.WriteLine();
                    error.WriteLine("To list all available toolkits, use 'gnu-tk list' command.");
                }
            }
            else
            {
                using (TuiStyles.Scope.Error(error))
                {
                    TuiStyles.ErrorPrologue(error, DiagnosticCode.SuitableToolkitNotFound);
                    error.Write("No available GNU toolkits are found.");
                }
                error.WriteLine();

                if (!quiet)
                {
                    error.WriteLine();
                    error.WriteLine("Learn more: https://gapt.ch/help/gnu-tk/install-toolkits");
                }
            }

            return false;
        }

        if (!quiet)
        {
            using (TuiStyles.Scope.Title(Console.Out))
                Console.Write("GNU Toolkit Integration Check");
            Console.WriteLine();
            Console.WriteLine();
        }

        Console.WriteLine("Name: {0}", toolkit.Name);
        Console.WriteLine("Description: {0}", toolkit.Description);
        if (GetToolkitLocation(toolkit) is { } location)
            Console.WriteLine("Location: {0}", location);
        Console.WriteLine("Semantics: {0}", toolkit.Family.Traits.HasFlag(ToolkitFamilyTraits.Alike) ? "GNU-like" : "GNU");
        Console.WriteLine(
            "Isolation: {0}",
            toolkit.Isolation switch
            {
                ToolkitIsolation.None => "none",
                ToolkitIsolation.VirtualMachine => "VM",
                ToolkitIsolation.Container => "container"
            });

        if (!quiet)
            Console.WriteLine();
        Console.Write("Check status: ");
        using (TuiStyles.Scope.Success(Console.Out))
        {
            if (!quiet &&
                (RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ||
                (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && WslRuntime.RunningInstance is null)))
            {
                Console.Write("✔ ");
            }

            Console.Write("PASS");
        }
        Console.WriteLine();

        if (!quiet)
        {
            Console.WriteLine();

            using (TuiStyles.Scope.Title(Console.Out))
                Console.Write("Tips:");
            Console.WriteLine();

            Console.WriteLine(
                """
                  - To list all available toolkits, use 'gnu-tk list' command
                """);

            if (toolkits.CountIsAtLeast(2))
            {
                Console.WriteLine(
                    """
                      - To change the selected toolkit, specify '--toolkit' command-line option or
                        its shorthand '-t'
                      - Alternatively, you can set 'GNU_TK_TOOLKIT' environment variable to the
                        name of a GNU toolkit to use by default
                    """);
            }
        }

        return true;
    }

    static IScriptableToolkit? TryGetToolkit(IEnumerable<IToolkit> toolkits, IEnumerable<string>? names) =>
        ToolkitServices.TryGetScriptableToolkit(ToolkitServices.SelectToolkits(toolkits, names));

    IEnumerable<IToolkit> EnumerateToolkits() => EnumerateToolkits(EnumerateToolkitFamilies());

    IEnumerable<IToolkit> EnumerateToolkits(IEnumerable<IToolkitFamily> families)
    {
        var toolkits = ToolkitServices.EnumerateToolkits(families, ToolkitPaths);

        if (IsolationLevels is { } isolationLevels)
        {
            toolkits = toolkits.Where(
                toolkit =>
                {
                    if (toolkit is IScriptableToolkit scriptableToolkit)
                        return isolationLevels.Contains(scriptableToolkit.Isolation);
                    else
                        return true;
                });
        }

        return toolkits;
    }

    IEnumerable<IToolkitFamily> EnumerateToolkitFamilies()
    {
        var families = ToolkitServices.SupportedToolkitFamilies.AsEnumerable();
        if (Strict)
            families = families.Where(family => !family.Traits.HasFlag(ToolkitFamilyTraits.Alike));
        return families;
    }

    static string? GetToolkitLocation(IToolkit toolkit)
    {
        return (toolkit.Traits & ToolkitTraits.BuiltIn) != 0
            ? "(built-in)"
            : toolkit.InstallationPath;
    }

    [return: NotNullIfNotNull(nameof(path))]
    public string? ConvertPathToHostFormat(string? path, ToolkitPathConversionOptions options)
    {
        if (!IsConvertiblePath(path, options))
            return path;

        static bool IsConvertiblePath([NotNullWhen(true)] string? path, ToolkitPathConversionOptions options)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            else if (options.HasFlag(ToolkitPathConversionOptions.Absolute))
            {
                return true;
            }
            else if (HostEnvironment.FilePathFormat == FilePathFormat.Windows || WslRuntime.RunningInstance != null)
            {
                return path.ContainsAny(['/', '~']);
            }
            else
            {
                // The host system already has a Unix file path format.
                return false;
            }
        }

        var toolkit = GetToolkit();
        return toolkit.ConvertPathToHostFormat(path, options);
    }


    [return: NotNullIfNotNull(nameof(path))]
    public string? ConvertPathToGuestFormat(string? path, ToolkitPathConversionOptions options)
    {
        return ConvertPathToGuestFormat(GetToolkit(), path, options, true);
    }

    /// <summary>
    /// Converts the specified file path from host to guest system format.
    /// </summary>
    /// <param name="toolkit">The toolkit to convert the path with.</param>
    /// <param name="path">The file path to convert, presumably in host system format.</param>
    /// <param name="diligent">Indicates whether to do a diligent conversion.</param>
    /// <returns>The converted file path in guest system format.</returns>
    [return: NotNullIfNotNull(nameof(path))]
    static string? ConvertPathToGuestFormat(
        IScriptableToolkit toolkit,
        string? path,
        ToolkitPathConversionOptions options,
        bool diligent)
    {
        return IsConvertiblePath(path, diligent, options)
            ? toolkit.ConvertPathToGuestFormat(path, options)
            : path;

        static bool IsConvertiblePath([NotNullWhen(true)] string? path, bool diligent, ToolkitPathConversionOptions options)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            else if (options.HasFlag(ToolkitPathConversionOptions.Absolute))
            {
                return true;
            }
            else if (HostEnvironment.FilePathFormat == FilePathFormat.Windows || WslRuntime.RunningInstance != null)
            {
                return
                    path.Length >= 2 && path[1] == ':' && char.IsAsciiLetter(path[0]) ||
                    diligent && path.Contains('\\', StringComparison.Ordinal);
            }
            else
            {
                // The host system already has a Unix file path format.
                return false;
            }
        }
    }
}
