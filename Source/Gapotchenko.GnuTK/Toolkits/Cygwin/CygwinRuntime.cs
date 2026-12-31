// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2025

using Gapotchenko.FX.Collections.Generic;
using Gapotchenko.GnuTK.Diagnostics;
using Gapotchenko.GnuTK.Helpers;
using System.Text;

namespace Gapotchenko.GnuTK.Toolkits.Cygwin;

/// <summary>
/// Provides Cygwin runtime functionality.
/// </summary>
/// <param name="getToolPath">
/// The function that returns a path of the specified Cygwin tool (<c>cygpath.exe</c>, <c>cygcheck.exe</c>, etc).
/// </param>
class CygwinRuntime(Func<string, string> getToolPath) :
    ToolkitRuntime
{
    /// <summary>
    /// Configures the native Windows command line for a Cygwin-based shell.
    /// </summary>
    public void ConfigureShellArguments(
        ProcessStartInfo psi,
        string command,
        IReadOnlyList<string> commandArguments,
        IEnumerable<string>? extraShellArguments,
        bool posixifyShell,
        bool posixlyCorrect)
    {
        // Use a non-login shell. With 'set -e', a failed logout command (e.g. clear
        // on a redirected terminal) can override the command's explicit exit status.
        var builder = new StringBuilder();
        if (posixifyShell && !posixlyCorrect)
            builder.Append("-posix");
        if (extraShellArguments != null)
        {
            foreach (string argument in extraShellArguments)
                AppendArgument(argument);
        }
        AppendArgument("-c");

        // sh.exe sets POSIXLY_CORRECT in POSIX mode. Restore the caller's choice.
        if (!posixlyCorrect)
            command = "unset POSIXLY_CORRECT;" + command;

        // With 'noglob', the runtime strips double quotes without recognizing escaped
        // quotes. Enable its normal parser just for startup, then restore the original
        // options from a positional argument so they are never interpreted as shell code.
        string optionsVariableName = RuntimeOptionsVariable;
        string? originalOptions = null;
        if (psi.Environment.TryGetValue(optionsVariableName, out string? options) &&
            options != null &&
            IsGlobbingDisabled(options))
        {
            originalOptions = options;
            psi.Environment[optionsVariableName] = options + " glob";
            command = $"export {optionsVariableName}=\"$1\"; shift; " + command;
        }

        AppendArgument(command);
        AppendArgument(commandArguments.Count == 0 ? psi.FileName : commandArguments[0]); // $0
        if (originalOptions != null)
            AppendArgument(originalOptions);
        for (int i = 1; i < commandArguments.Count; ++i)
            AppendArgument(commandArguments[i]);

        psi.Arguments = builder.ToString();

        void AppendArgument(string value)
        {
            if (builder.Length != 0)
                builder.Append(' ');

            // Cygwin interprets backslashes differently inside and outside double quotes.
            // Always quote the entire argument and escape both special characters once.
            // ProcessStartInfo.ArgumentList would apply Windows quoting a second time.

            builder.Append('"');
            foreach (char c in value)
            {
                if (c is '\\' or '"')
                    builder.Append('\\');
                builder.Append(c);
            }
            builder.Append('"');
        }
    }

    static bool IsGlobbingDisabled(string options)
    {
        // Runtime options are processed left to right. The last glob setting wins.
        bool disabled = false;
        foreach (string option in options.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            int separator = option.IndexOfAny([':', '=']);
            string name = separator < 0 ? option : option[..separator];
            if (name.Equals("noglob", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("-glob", StringComparison.OrdinalIgnoreCase))
            {
                disabled = true;
            }
            else if (name.Equals("glob", StringComparison.OrdinalIgnoreCase))
            {
                disabled = separator == option.Length - 1;
            }
        }
        return disabled;
    }

    protected virtual string RuntimeOptionsVariable => "CYGWIN";

    public override string ConvertPathToGuestFormat(string path, ToolkitPathConversionOptions options)
    {
        if (path.Length == 0)
            return path;
        else
            return ConvertPath(["-u"], path, options);
    }

    public override string ConvertPathToHostFormat(string path, ToolkitPathConversionOptions options)
    {
        if (path.Length == 0)
            return path;
        else
            return ConvertPath(["-w"], path, options);
    }

    string ConvertPath(IList<string> args, string path, ToolkitPathConversionOptions options)
    {
        if (options.HasFlag(ToolkitPathConversionOptions.Absolute))
            args.Add("-a");
        return Cygpath(args, path);
    }

    string Cygpath(IEnumerable<string> args, string path)
    {
        string toolPath = GetToolPath("cygpath.exe");

        var psi = new ProcessStartInfo
        {
            FileName = toolPath
        };

        // cygpath must translate a single literal path even when a pattern matches files.
        string optionsVariableName = RuntimeOptionsVariable;
        psi.Environment.TryGetValue(optionsVariableName, out string? options);
        psi.Environment[optionsVariableName] = string.IsNullOrEmpty(options) ? "noglob" : options + " noglob";

        var toolArgs = psi.ArgumentList;
        toolArgs.AddRange(args);
        toolArgs.Add("--");
        toolArgs.Add(path);

        var output = new StringWriter();

        int exitCode = ProcessHelper.ExecuteApplet(psi, output);
        if (exitCode != 0)
            return path;

        return output.ToString();
    }

    string GetToolPath(string name)
    {
        string toolPath = getToolPath(name);
        if (!File.Exists(toolPath))
            throw new ProgramException(DiagnosticMessages.ModuleNotFound(name));
        return toolPath;
    }
}
