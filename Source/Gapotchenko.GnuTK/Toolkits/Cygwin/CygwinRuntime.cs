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

#pragma warning disable CA1822 // Mark members as static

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
    /// Builds the native Windows command line for a Cygwin-based shell.
    /// </summary>
    public string BuildShellArguments(
        string shellPath,
        string command,
        IReadOnlyList<string> commandArguments,
        IEnumerable<string>? extraShellArguments,
        bool posixifyShell,
        bool posixlyCorrect)
    {
        var builder = new StringBuilder();
        if (posixifyShell && !posixlyCorrect)
            builder.Append("-posix ");
        builder.Append("-l");
        if (extraShellArguments != null)
        {
            foreach (string argument in extraShellArguments)
                AppendArgument(argument);
        }
        builder.Append(" -c");

        // sh.exe sets POSIXLY_CORRECT in POSIX mode. Restore the caller's choice.
        if (!posixlyCorrect)
            command = "unset POSIXLY_CORRECT;" + command;
        AppendArgument(command);

        if (commandArguments is [])
        {
            AppendArgument(shellPath);
        }
        else
        {
            foreach (string argument in commandArguments)
                AppendArgument(argument);
        }

        return builder.ToString();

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
