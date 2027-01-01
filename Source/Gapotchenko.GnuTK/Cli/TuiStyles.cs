// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2025

using Gapotchenko.FX.Console;
using Gapotchenko.GnuTK.Diagnostics;

namespace Gapotchenko.GnuTK.Cli;

static class TuiStyles
{
    public static void ErrorPrologue(TextWriter writer, DiagnosticCode? errorCode)
    {
        writer.Write("Error");
        if (errorCode is { } code)
        {
            writer.Write(' ');
            writer.Write(DiagnosticServices.GetErrorIdentifier(code));
        }
        writer.Write(": ");
    }

    public readonly struct Scope : IDisposable
    {
        public static Scope Title(TextWriter writer) =>
            RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ||
            RuntimeInformation.IsOSPlatform(OSPlatform.Linux)
                ? new(writer, bold: true)
                : new(writer, foregroundColor: ConsoleColor.White);

        public static Scope Success(TextWriter writer) => new(writer, foregroundColor: ConsoleColor.Green);

        public static Scope Error(TextWriter writer) => new(writer, foregroundColor: ConsoleColor.Red);

        Scope(TextWriter writer, ConsoleColor? foregroundColor = null, bool bold = false)
        {
            if (!ConsoleTraits.IsColorEnabled)
                return;

            if (bold)
            {
                writer.Write("\e[1m");
                m_Writer = writer;
            }

            if (foregroundColor is { } fgColor)
            {
                m_SavedForegroundColor = Console.ForegroundColor;
                Console.ForegroundColor = fgColor;
            }
        }

        public void Dispose()
        {
            if (m_SavedForegroundColor is { } fgColor)
                Console.ForegroundColor = fgColor;

            if (m_Writer is { } writer)
                writer.Write("\e[0m");
        }

        readonly ConsoleColor? m_SavedForegroundColor;
        readonly TextWriter? m_Writer;
    }
}
