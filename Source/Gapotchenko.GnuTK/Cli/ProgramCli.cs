// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2026

using Gapotchenko.FX.Collections.Generic;
using Gapotchenko.FX.Diagnostics;
using Gapotchenko.GnuTK.Diagnostics;
using Gapotchenko.GnuTK.Toolkits;
using System.CommandLine;
using System.CommandLine.Help;

namespace Gapotchenko.GnuTK.Cli;

sealed class ProgramCli
{
    readonly Option<string> m_Toolkit = new("--toolkit", "-t")
    {
        Description = "Use the specified GNU toolkit.",
        HelpName = "name"
    };

    readonly Option<bool> m_Strict = Flag("--strict", "Use a toolkit with strict GNU semantics.", "-s");

    readonly Option<bool> m_Integrated = Flag("--integrated", "Use a toolkit that operates within the host environment.", "-i");

    readonly Option<bool> m_Quiet = Flag("--quiet", "Do not print any auxiliary messages.", "-q");

    readonly Option<bool> m_Posix = Flag("--posix", "Enable POSIX-compliant behavior.", "-p");

    readonly Option<bool> m_Verbatim = Flag("--verbatim", "Pass command-line arguments as-is, without escaping.");

    // A flag must never consume a following path such as "true" or "false".
    static Option<bool> Flag(string name, string description, params string[] aliases)
    {
        return new(name, aliases)
        {
            Arity = ArgumentArity.Zero,
            Description = description
        };
    }

    public int Run(IReadOnlyList<string> args)
    {
        if (args is [])
            throw MissingArguments("gnu-tk");

        // Unix shebangs can pass all interpreter options in a single argument.
        if (args is [var first, var file] && first.StartsWith('-') && first.Contains(' '))
            args = [.. CommandLine.Split(first), file];

        if (args is ["path"])
            throw MissingArguments("gnu-tk path");

        var root = CreateRootCommand();

        // An @file argument belongs to the invoked program.
        var result = root.Parse(args, new ParserConfiguration { ResponseFileTokenReplacer = null });
        if (result.Errors is [var error, ..])
            throw new DiagnosticException(error.Message, DiagnosticCode.InvalidProgramArguments);

        if (result.Action is HelpAction && !result.GetValue(m_Quiet))
        {
            CliShell.ShowLogo();
            Console.WriteLine();
        }

        return result.Invoke(new InvocationConfiguration { EnableDefaultExceptionHandler = false });
    }

    static DiagnosticException MissingArguments(string command)
    {
        return new(DiagnosticMessages.MissingProgramArguments, DiagnosticCode.MissingProgramArguments)
        {
            Hint = DiagnosticMessages.TryXForMoreInformation($"{command} --help")
        };
    }

    RootCommand CreateRootCommand()
    {
        var root = new RootCommand("Provides portable access to GNU toolkits.") { HelpName = "gnu-tk" };

        // Reserve -h for "path --host" and use GNU-TK's version formatting.
        root.Options.Clear();
        root.Directives.Clear();

        var help = new HelpOption("--help") { Recursive = false };
        if (OperatingSystem.IsWindows())
        {
            help.Aliases.Add("-?");
            help.Aliases.Add("/?");
        }

        var version = Flag("--version", "Show version.");

        root.Options.AddRange([help, version, m_Quiet, m_Toolkit, m_Strict, m_Integrated, m_Posix, m_Verbatim]);
        root.SetAction(result =>
        {
            if (!result.GetValue(version))
                throw new DiagnosticException(DiagnosticMessages.InvalidProgramArguments, DiagnosticCode.InvalidProgramArguments);

            if (result.GetValue(m_Verbatim) || result.GetValue(m_Posix) || result.GetValue(m_Strict) ||
                result.GetValue(m_Integrated) || result.GetResult(m_Toolkit) is { Implicit: false })
            {
                throw new DiagnosticException("Only --quiet can be combined with --version.", DiagnosticCode.InvalidProgramArguments);
            }

            CliShell.ShowVersion(result.GetValue(m_Quiet));
            return 0;
        });

        var commandLine = CreateExecutionCommand(
            "-l", "--command-line", "argument", "Execute a command line using a GNU shell.",
            (result, args) =>
            {
                var engine = CreateEngine(result);
                if (result.GetValue(m_Verbatim))
                    return engine.ExecuteShellCommand(CliVerbatim.GetCommandToExecute(args), [], true);
                else
                    return engine.ExecuteShellCommandLine(args);
            });

        root.Subcommands.Add(CreateExecutionCommand(
            "-c", "--command", "command", "Execute a command using a GNU shell.",
            (result, args) => CreateEngine(result).ExecuteShellCommand(args[0], args[1..])));
        root.Subcommands.Add(commandLine);
        root.Subcommands.Add(CreateExecutionCommand(
            "-f", "--file", "file", "Run a script from a host path or standard input (-) using a GNU shell.",
            (result, args) => CreateEngine(result).ExecuteShellFile(args[0], args[1..])));
        root.Subcommands.Add(CreateExecutionCommand(
            "-x", "--execute", "file", "Execute a file specified by its host path in a GNU environment.",
            (result, args) => CreateEngine(result).ExecuteFile(args[0], args[1..])));

        var list = new Command("list", "List available GNU toolkits.")
        {
            Options = { m_Strict, m_Integrated, m_Quiet, help }
        };
        list.SetAction(result =>
        {
            CreateEngine(result).ListToolkits();
            return 0;
        });

        var check = new Command("check", "Check GNU toolkit integration.")
        {
            Options = { m_Toolkit, m_Strict, m_Integrated, m_Quiet, help }
        };
        check.SetAction(result => CreateEngine(result).CheckToolkit() ? 0 : 1);

        var path = CreatePathCommand(help);

        root.Subcommands.Add(list);
        root.Subcommands.Add(check);
        root.Subcommands.Add(path);

        // Options preceding a subcommand are parsed on the root. Check that they
        // apply to the selected command before starting a process.
        foreach (var command in root.Subcommands)
        {
            command.Validators.Add(result =>
            {
                if (result.GetValue(version))
                    result.AddError("--version cannot be combined with a command.");
                if (result.GetValue(m_Verbatim) && command != commandLine)
                    result.AddError("--verbatim requires --command-line.");
                if (command == list && result.GetResult(m_Toolkit) is { Implicit: false })
                    result.AddError("--toolkit cannot be used with list.");

                if (result.GetValue(m_Posix) && (command == list || command == check || command == path))
                    result.AddError("--posix requires -c, -l, -f or -x.");
                if (result.GetValue(m_Quiet) && command != list && command != check)
                    result.AddError("--quiet requires list, check, --help or --version.");
            });
        }

        return root;
    }

    static Command CreateExecutionCommand(
        string name,
        string alias,
        string argumentName,
        string description,
        Func<ParseResult, string[], int> execute)
    {
        // The entire tail belongs to the child, including options and subcommand names.
        var arguments = new Argument<string[]>(argumentName)
        {
            Arity = ArgumentArity.OneOrMore,
            CaptureRemainingTokens = true
        };
        var command = new Command(name, description)
        {
            Aliases = { alias },
            Arguments = { arguments }
        };
        command.SetAction(result => execute(result, result.GetRequiredValue(arguments)));
        return command;
    }

    Command CreatePathCommand(HelpOption help)
    {
        var guest = Flag("--guest", "Convert path to guest system format.", "-g");
        var host = Flag("--host", "Convert path to host system format.", "-h");
        var absolute = Flag("--absolute", "Produce an absolute path.", "-a");
        var path = new Argument<string>("path") { Description = "Path to translate." };

        var command = new Command("path", "Translate a file path between guest and host system formats.")
        {
            Options = { guest, host, absolute, m_Toolkit, m_Strict, m_Integrated, m_Quiet, help },
            Arguments = { path }
        };
        command.Validators.Add(result =>
        {
            if (result.GetValue(guest) == result.GetValue(host))
                result.AddError("Specify exactly one of --guest and --host.");
        });
        command.SetAction(result =>
        {
            var engine = CreateEngine(result);
            string value = result.GetRequiredValue(path);
            var options = result.GetValue(absolute) ? ToolkitPathConversionOptions.Absolute : ToolkitPathConversionOptions.None;
            Console.WriteLine(
                result.GetValue(guest)
                    ? engine.ConvertPathToGuestFormat(value, options)
                    : engine.ConvertPathToHostFormat(value, options));
            return 0;
        });
        return command;
    }

    Engine CreateEngine(ParseResult result)
    {
        return new Engine()
        {
            ToolkitNames = GetToolkitNames(result.GetValue(m_Toolkit)),
            ToolkitPaths = GetToolkitPaths(),
            IsolationLevels = GetIsolationLevels(result.GetValue(m_Integrated)),
            Strict = result.GetValue(m_Strict) || Environment.GetEnvironmentVariable("GNU_TK_STRICT") != null,
            Posix = result.GetValue(m_Posix),
            Quiet = result.GetValue(m_Quiet)
        };

        static IReadOnlyList<string>? GetToolkitNames(string? names)
        {
            // Keep an explicit "auto" so it overrides the inherited selection
            // both here and in nested GNU-TK invocations.
            names ??= Environment.GetEnvironmentVariable("GNU_TK_TOOLKIT");
            if (string.IsNullOrEmpty(names))
                return null;

            return [.. names
                .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)];
        }

        static IReadOnlyList<string> GetToolkitPaths() =>
            Environment.GetEnvironmentVariable("GNU_TK_TOOLKIT_PATH")
            ?.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ??
            [];

        static IReadOnlyList<ToolkitIsolation>? GetIsolationLevels(bool integrated)
        {
            if (integrated)
                return [ToolkitIsolation.None];

            const string variable = "GNU_TK_ISOLATION";
            string[]? names =
                Environment.GetEnvironmentVariable(variable)
                ?.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (names is null or [])
                return null;

            var levels = new ToolkitIsolation[names.Length];
            for (int i = 0; i < names.Length; ++i)
            {
                if (!ToolkitIsolationFormatter.TryParse(names[i], out levels[i]))
                {
                    throw new DiagnosticException(
                        DiagnosticMessages.InvalidEnvironmentVariableValue(
                            variable, names[i], Enum.GetValues<ToolkitIsolation>().Select(ToolkitIsolationFormatter.GetString)),
                        DiagnosticCode.InvalidEnvironmentVariableValue);
                }
            }
            return levels;
        }
    }
}
