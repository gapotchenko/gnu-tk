// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2026

using Gapotchenko.FX.IO;
using Gapotchenko.GnuTK.Diagnostics;
using Gapotchenko.GnuTK.Helpers;

namespace Gapotchenko.GnuTK.Toolkits.Wsl;

/// <summary>
/// Converts paths using wslpath, either inside WSL or via wsl.exe on Windows.
/// </summary>
sealed class WslToolkitRuntime(Func<string>? getWslPath = null) : ToolkitRuntime
{
    public override string ConvertPathToGuestFormat(string path, ToolkitPathConversionOptions options)
    {
        if (path.Length == 0)
            return path;

        // Inside WSL, wslpath -u would interpret an existing Linux path as a
        // Windows path rooted on the current drive, or strip a leading "./".
        if (!OperatingSystem.IsWindows() && !IsDrivePath(path) && !path.Contains('\\'))
            return NativeToolkitRuntime.Instance.ConvertPathToGuestFormat(path, options);

        // Only Windows knows the current directory of a drive-relative path such as C:file.
        if (OperatingSystem.IsWindows() && options.HasFlag(ToolkitPathConversionOptions.Absolute) &&
            IsDrivePath(path) && !Path.IsPathFullyQualified(path))
        {
            path = Path.GetFullPath(path);
        }

        return ConvertPathToGuestFormatCore(path, options);
    }

    public override string ConvertPathToHostFormat(string path, ToolkitPathConversionOptions options)
    {
        if (path.Length == 0)
            return path;

        // Check if the path is already a Windows path.
        // (The only possible WSL host is Windows.)
        if (IsDrivePath(path))
        {
            // Handle it here because 'wslpath' produces bad results (in WSL 2.6.3.0 at least).

            path = path.Replace('/', '\\');

            if (options.HasFlag(ToolkitPathConversionOptions.Absolute))
            {
                if (OperatingSystem.IsWindows())
                    path = Path.GetFullPath(path);
                else
                    path = ConvertPathToHostFormatCore(ConvertPathToGuestFormatCore(path, options), options);
            }

            return path;
        }

        return ConvertPathToHostFormatCore(path, options);
    }

    static bool IsDrivePath(string path) =>
        path.Length >= 2 && path[1] == ':' && char.IsAsciiLetter(path[0]);

    string ConvertPathToGuestFormatCore(string path, ToolkitPathConversionOptions options) =>
        ConvertPath("-u", NormalizePath(path), options);

    string ConvertPathToHostFormatCore(string path, ToolkitPathConversionOptions options) =>
        ConvertPath("-w", path, options);

    string ConvertPath(string format, string path, ToolkitPathConversionOptions options)
    {
        var psi = new ProcessStartInfo();
        var args = psi.ArgumentList;

        if (getWslPath is null)
        {
            psi.FileName = "wslpath";
        }
        else
        {
            psi.FileName = getWslPath();
            psi.WorkingDirectory = NormalizePath(Directory.GetCurrentDirectory());
            args.Add("--exec");
            args.Add("wslpath");
        }

        args.Add(format);
        if (options.HasFlag(ToolkitPathConversionOptions.Absolute))
            args.Add("-a");

        args.Add("--");
        args.Add(path);

        var output = new StringWriter();

        // Ordinary arguments such as "a:b" can look like drive-relative paths.
        // A failed conversion probe should be silent when we keep the argument.
        bool bestEffort = options.HasFlag(ToolkitPathConversionOptions.BestEffort);
        int exitCode = ProcessHelper.ExecuteApplet(psi, output, bestEffort ? TextWriter.Null : null);
        if (exitCode != 0)
        {
            if (bestEffort)
                return path;

            throw new DiagnosticException(DiagnosticMessages.PathTranslationError(path), DiagnosticCode.PathTranslationError);
        }

        return output.ToString();
    }

    public static string NormalizePath(string path)
    {
        // WSL cannot map paths on substituted drives (as of v2.5.7.0).
        if (OperatingSystem.IsWindows() && PathUtil.IsSubstitutedPath(path))
        {
            // Workaround that by explicitly mapping such a path to the real path.
            return FileSystem.GetRealPath(path);
        }
        else
        {
            return path;
        }
    }
}
