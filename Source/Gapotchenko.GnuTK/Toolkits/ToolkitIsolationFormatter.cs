// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2026

namespace Gapotchenko.GnuTK.Toolkits;

static class ToolkitIsolationFormatter
{
    public static string GetString(ToolkitIsolation value)
    {
        return value switch
        {
            ToolkitIsolation.None => "none",
            ToolkitIsolation.VirtualMachine => "vm",
            ToolkitIsolation.Container => "container"
        };
    }

    public static bool TryParse(ReadOnlySpan<char> s, out ToolkitIsolation value)
    {
        foreach (var level in Enum.GetValues<ToolkitIsolation>())
        {
            if (s.Equals(GetString(level), StringComparison.OrdinalIgnoreCase))
            {
                value = level;
                return true;
            }
        }

        value = default;
        return false;
    }
}
