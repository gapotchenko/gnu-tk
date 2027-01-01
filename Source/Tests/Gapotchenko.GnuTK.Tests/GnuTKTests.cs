// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2025

namespace Gapotchenko.GnuTK.Tests;

[TestClass]
public class GnuTKTests
{
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("--verbatim -l", "<two   words><double   quoted><><--help>")]
    [DataRow("--verbatim --command-line --", "<two   words><double   quoted><><--help>")]
    [DataRow("-l", "<'two><words'><double   quoted><><--help>")]
    public void GnuTK_WindowsCommandLine(string options, string expected)
    {
        // Arguments supplies the original text to CreateProcess. ArgumentList
        // would quote each token before GNU-TK receives the command line.
        var psi = new ProcessStartInfo
        {
            FileName = TestServices.ToolPath,
            Arguments = $"""-t "busybox" {options} printf "<%s>" 'two   words' "double   quoted" "" --help""",
            CreateNoWindow = true,
            RedirectStandardOutput = true
        };

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Cannot start GNU-TK.");
        string actual = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        Assert.AreEqual(0, process.ExitCode);
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DynamicData(nameof(GnuTK_TestData_Toolkits))]
    public void GnuTK_LiteralArguments(string toolkit)
    {
        string[] values =
        [
            @"a\b", @"a\b c", @"a\\b", @"a\\b c", @"end\", @"end \", "a\\\"b", "a'b", "",
            "unmatched-*.xyz", "unmatched-?.xyz"
        ];
        var psi = new ProcessStartInfo
        {
            FileName = TestServices.ToolPath,
            WorkingDirectory = Path.Combine(TestServices.BasePath, "Tests", "Shell"),
            ArgumentList = { "-t", toolkit, "-l", "printf", "<%s>" },
            CreateNoWindow = true,
            RedirectStandardOutput = true
        };
        foreach (string value in values)
            psi.ArgumentList.Add(value);

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Cannot start GNU-TK.");
        string actual = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        Assert.AreEqual(0, process.ExitCode);
        Assert.AreEqual(string.Concat(values.Select(value => $"<{value}>")), actual);
    }

    [TestMethod]
    [DynamicData(nameof(GnuTK_TestData_Toolkits))]
    public void GnuTK_CommandLineWildcards(string toolkit)
    {
        var directory = Directory.CreateTempSubdirectory("gnu-tk ");
        try
        {
            var data = directory.CreateSubdirectory("data files");
            foreach (string name in new[] { "_a.txt", "_two words.txt", "other.txt" })
                File.WriteAllText(Path.Combine(data.FullName, name), string.Empty);

            using var output = new StringWriter();
            int exitCode = ShellServices.ExecuteProcess(
                TestServices.ToolPath,
                [
                    "-t", toolkit, "-l", "printf", "<%s>",
                    "data files/_*", "", "two words", "data files/_?.txt", "data files/[op]*", "no match.*"
                ],
                workingDirectory: directory.FullName,
                output: output);

            Assert.AreEqual(0, exitCode);
            Assert.AreEqual(
                "<data files/_a.txt><data files/_two words.txt><><two words><data files/_a.txt><data files/other.txt><no match.*>",
                output.ToString().TrimEnd());
        }
        finally
        {
            DeleteWorkingDirectory(directory);
        }
    }

    [TestMethod]
    [DynamicData(nameof(GnuTK_TestData_Toolkits))]
    public void GnuTK_ShellCommandWildcards(string toolkit)
    {
        var directory = Directory.CreateTempSubdirectory("gnu-tk ");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "first.txt"), string.Empty);
            File.WriteAllText(Path.Combine(directory.FullName, "two words.txt"), string.Empty);

            // Only the unquoted pattern in the command should expand.
            using var output = new StringWriter();
            int exitCode = ShellServices.ExecuteProcess(
                TestServices.ToolPath,
                ["-t", toolkit, "-c", """printf '<%s>' *.txt "*.txt" "$@";""", "sh", "*.txt"],
                workingDirectory: directory.FullName,
                output: output);

            Assert.AreEqual(0, exitCode);
            Assert.AreEqual("<first.txt><two words.txt><*.txt><*.txt>", output.ToString().TrimEnd());
        }
        finally
        {
            DeleteWorkingDirectory(directory);
        }
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("cygwin")]
    [DataRow("msys2")]
    [DataRow("git")]
    public void GnuTK_Cygwin_NoGlob(string toolkit)
    {
        if (!TestServices.EnumerateToolkits().Contains(toolkit))
            Assert.Inconclusive($"The '{toolkit}' toolkit is unavailable.");

        // The nested launcher inherits both runtime options from the first shell.
        const string cygwin = "noglob";
        const string msys = "winsymlinks:native noglob";
        var psi = new ProcessStartInfo
        {
            FileName = TestServices.ToolPath,
            ArgumentList =
            {
                "-t", toolkit, "-c", """exec "$GNU_TK" -t "$GNU_TK_TOOLKIT" -c "$0" "$@";""",
                """printf '<%s>' "$0" "$@" "$CYGWIN" "$MSYS";""",
                @"a\b", @"two words\", "a\"b", "", "*"
            },
            CreateNoWindow = true,
            RedirectStandardOutput = true
        };
        psi.Environment["GNU_TK"] = TestServices.ToolPath;
        psi.Environment["CYGWIN"] = cygwin;
        psi.Environment["MSYS"] = msys;

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Cannot start GNU-TK.");
        string actual = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        Assert.AreEqual(0, process.ExitCode);
        Assert.AreEqual($"<a\\b><two words\\><a\"b><><*><{cygwin}><{msys}>", actual);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DynamicData(nameof(GnuTK_TestData_Toolkits))]
    public void GnuTK_LiteralPathPatterns(string toolkit)
    {
        // Both run-tests.bat and run-tests.sh match the first pattern.
        string directory = Path.Combine(TestServices.BasePath, "Tests", "Shell");

        var environment = new Dictionary<string, string?>
        {
            // Enforce glob expansion to ensure it's inhibited in path translation.
            ["CYGWIN"] = "glob",
            ["MSYS"] = "glob"
        };

        foreach (string pattern in new[] { "run-tests.*", "run-tests.s?" })
        {
            using var output = new StringWriter();
            int exitCode = ShellServices.ExecuteProcess(
                TestServices.ToolPath,
                ["-t", toolkit, "path", "-g", "-a", pattern],
                workingDirectory: directory,
                environment: environment,
                output: output);

            Assert.AreEqual(0, exitCode);
            string path = output.ToString().TrimEnd();
            Assert.EndsWith("/" + pattern, path);
            Assert.DoesNotContain("\n", path);
        }
    }

    [TestMethod]
    [DynamicData(nameof(GnuTK_TestData_Toolkits))]
    public void GnuTK_ShellExitCode(string toolkit)
    {
        // A login shell's logout script can fail when clearing a redirected terminal.
        var environment = new Dictionary<string, string?> { ["TERM"] = "dumb" };
        foreach (int code in new[] { 0, 42 })
        {
            Assert.AreEqual(
                code,
                ShellServices.ExecuteProcess(
                    TestServices.ToolPath,
                    ["-t", toolkit, "-c", $"exit {code}"],
                    environment: environment));
        }
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void GnuTK_Wsl_LiteralArguments()
    {
        const string toolkit = "wsl";

        if (!TestServices.EnumerateToolkits().Contains(toolkit))
            Assert.Inconclusive("WSL is unavailable.");

        // The sed expression looks like a drive-relative path. Probing it must
        // neither consume sed's input nor produce diagnostics.
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exitCode = ShellServices.ExecuteProcess(
            TestServices.ToolPath,
            ["-t", toolkit, "-l", "sed", "s:a:b:"],
            output: output,
            error: error,
            input: "abc\n");

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("bbc", output.ToString().TrimEnd());
        Assert.AreEqual(string.Empty, error.ToString());
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void GnuTK_WslPathTranslation()
    {
        if (!TestServices.EnumerateToolkits().Contains("wsl"))
            Assert.Inconclusive("WSL is unavailable.");

        string directory = TestServices.BasePath;
        if (Path.GetPathRoot(directory) is not [_, ':', '\\'])
            Assert.Inconclusive("A working directory on a Windows drive is required.");

        // Resolve drive-relative paths against the host working directory.
        var expected = Translate(Path.Combine(directory, "Tests"));
        Assert.AreEqual(0, expected.ExitCode, expected.Error);
        var actual = Translate($"{directory[0]}:Tests");
        Assert.AreEqual(0, actual.ExitCode, actual.Error);
        Assert.AreEqual(expected.Output, actual.Output);

        // An unmapped drive cannot be translated by wslpath.
        string? unusedDrive = "ZYXWVUTSRQPONMLKJIHGFEDCBA"
            .Select(c => $@"{c}:\")
            .Except(DriveInfo.GetDrives().Select(d => d.Name), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (unusedDrive == null)
            Assert.Inconclusive("An unused drive letter is required.");

        string path = Path.Combine(unusedDrive, "test.txt");
        var failure = Translate(path);
        Assert.AreNotEqual(0, failure.ExitCode);
        Assert.AreEqual(string.Empty, failure.Output);
        Assert.Contains("GNUTK0007", failure.Error);
        Assert.Contains(path, failure.Error);

        (int ExitCode, string Output, string Error) Translate(string path)
        {
            using var output = new StringWriter();
            using var error = new StringWriter();
            int exitCode = ShellServices.ExecuteProcess(
                TestServices.ToolPath,
                ["-t", "wsl", "path", "-g", "-a", path],
                workingDirectory: directory,
                output: output,
                error: error);
            return (exitCode, output.ToString(), error.ToString());
        }
    }

    [TestMethod]
    [DataRow(" NoNe, VM ; Container ", "none,vm,container")]
    [DataRow(" , ; ", null)]
    public void GnuTK_ToolkitIsolation(string isolation, string? expected)
    {
        var environment = new Dictionary<string, string?> { ["GNU_TK_ISOLATION"] = isolation };
        using var output = new StringWriter();
        int exitCode = ShellServices.ExecuteProcess(
            TestServices.ToolPath,
            expected == null ? ["check", "-q"] : ["-c", """printf '%s' "$GNU_TK_ISOLATION" """],
            environment: environment,
            output: output);

        Assert.AreEqual(0, exitCode);
        if (expected != null)
            Assert.AreEqual(expected, output.ToString().TrimEnd());
    }

    [TestMethod]
    public void GnuTK_InvalidToolkitIsolation()
    {
        var environment = new Dictionary<string, string?> { ["GNU_TK_ISOLATION"] = "none,foo,vm" };
        using var error = new StringWriter();
        int exitCode = ShellServices.ExecuteProcess(
            TestServices.ToolPath,
            ["check", "-q"],
            environment: environment,
            error: error);

        Assert.AreEqual(1, exitCode);
        string message = error.ToString();
        Assert.Contains("GNUTK0009", message);
        Assert.Contains("GNU_TK_ISOLATION", message);
        Assert.Contains("'foo'", message);
        Assert.Contains("'none'", message);
        Assert.Contains("'vm'", message);
        Assert.Contains("'container'", message);

        // An explicit integration request takes precedence over the environment.
        Assert.AreEqual(
            0,
            ShellServices.ExecuteProcess(
                TestServices.ToolPath,
                ["-i", "-c", """test "$GNU_TK_ISOLATION" = none"""],
                environment: environment));
    }

    [TestMethod]
    public void GnuTK_AutoToolkitOverride()
    {
        var environment = new Dictionary<string, string?>
        {
            ["GNU_TK_TOOLKIT"] = "missing-toolkit",
            ["GNU_TK"] = TestServices.ToolPath
        };

        using var error = new StringWriter();
        Assert.AreEqual(
            1,
            ShellServices.ExecuteProcess(
                TestServices.ToolPath,
                ["check", "-q"],
                environment: environment,
                error: error));
        Assert.Contains("GNUTK0004", error.ToString());

        Assert.AreEqual(
            0,
            ShellServices.ExecuteProcess(
                TestServices.ToolPath,
                ["-t", "auto", "check", "-q"],
                environment: environment));

        // Nested invocations should inherit the explicit selection.
        Assert.AreEqual(
            0,
            ShellServices.ExecuteProcess(
                TestServices.ToolPath,
                ["-t", "auto", "-c", """test "$GNU_TK_TOOLKIT" = auto && exec "$GNU_TK" check -q"""],
                environment: environment));
    }

    [TestMethod]
    [DynamicData(nameof(GnuTK_TestData_Toolkits))]
    public void GnuTK_Toolkit_Availability(string toolkit)
    {
        Assert.AreEqual(
            0,
            ShellServices.ExecuteProcess(
                TestServices.ToolPath,
                ["-t", toolkit, "check", "-q"]));
    }

    [TestMethod]
    [DynamicData(nameof(GnuTK_TestData_Toolkits))]
    public void GnuTK_ScriptFromStandardInput(string toolkit)
    {
        var psi = new ProcessStartInfo
        {
            FileName = TestServices.ToolPath,
            ArgumentList = { "-t", toolkit, "-f", "-", "--help", "two words", "" },
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        };

        using var process = Process.Start(psi) ?? throw new InvalidOperationException("Cannot start GNU-TK.");
        using (var input = process.StandardInput)
        {
            input.Write("printf '<%s>' \"$#\" \"$@\"\n");
            input.Write("exit 37\n");
        }
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        Assert.AreEqual(37, process.ExitCode);
        Assert.AreEqual("<3><--help><two words><>", output);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void GnuTK_ProcessStartError()
    {
        string missingFile = Path.GetRandomFileName();
        using var error = new StringWriter();
        int exitCode = ShellServices.ExecuteProcess(
            TestServices.ToolPath,
            ["-t", "system", "-x", missingFile],
            error: error);

        Assert.AreEqual(1, exitCode);
        Assert.Contains("GNUTK0008", error.ToString());
        Assert.Contains(missingFile, error.ToString());

        // A program that starts and returns 1 must not produce a launcher diagnostic.
        error.GetStringBuilder().Clear();
        exitCode = ShellServices.ExecuteProcess(
            TestServices.ToolPath,
            ["-t", "system", "-x", "/bin/sh", "-c", "exit 1"],
            error: error);

        Assert.AreEqual(1, exitCode);
        Assert.AreEqual(string.Empty, error.ToString());
    }

    [TestMethod]
    [DynamicData(nameof(GnuTK_TestData_Toolkits))]
    public void GnuTK_HostFilePaths(string toolkit)
    {
        var directory = Directory.CreateTempSubdirectory("gnu-tk ");
        try
        {
            // Distinguish the local script from the guest's echo and shell options.
            string script = Path.Combine(directory.FullName, "echo");
            File.WriteAllText(script, "#!/bin/sh\nexit 37\n");
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            File.Copy(script, Path.Combine(directory.FullName, "--help"));
            File.Copy(script, Path.Combine(directory.FullName, "-"));

            Check("-x", "echo");
            Check("-x", "./echo");
            Check("-x", "-");
            Check("-x", "./-");
            Check("-f", "--help");

            if (OperatingSystem.IsWindows())
            {
                // A leading slash selects the root of the current Windows drive.
                string rootedPath = "/" + Path.GetRelativePath(Path.GetPathRoot(script)!, script).Replace('\\', '/');
                Check("-x", rootedPath);
                Check("-f", rootedPath);
            }

            void Check(string mode, string path) =>
                Assert.AreEqual(
                    37,
                    ShellServices.ExecuteProcess(
                        TestServices.ToolPath,
                        ["-t", toolkit, mode, "--", path],
                        workingDirectory: directory.FullName),
                    $"{mode} {path}");
        }
        finally
        {
            DeleteWorkingDirectory(directory);
        }
    }

    static void DeleteWorkingDirectory(DirectoryInfo directory)
    {
        // WSL can briefly retain the working directory after wsl.exe exits.
        for (int attempt = 0; ; ++attempt)
        {
            try
            {
                directory.Delete(true);
                break;
            }
            catch (IOException e) when (e.HResult == unchecked((int)0x80070020) && attempt < 10)
            {
                Thread.Sleep(50);
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(GnuTK_TestData_Toolkits))]
    public void GnuTK_Toolkit_ShellTests(string toolkit)
    {
        string directoryPath = Path.Combine(TestServices.BasePath, "Tests", "Shell");

        // By using a full script path, we also test the file mapping between the host and GNU environments.
        string scriptPath = Path.Combine(directoryPath, "run-tests.sh");

        // File asset path argument is passed to test the file mapping between the host and GNU environments.
        string fileAssetPath = Path.Combine(directoryPath, "assets", "file.txt");

        var environment = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["GNU_TK"] = TestServices.ToolPath
        };

        Assert.AreEqual(
            0,
            ShellServices.ExecuteProcess(
                TestServices.ToolPath,
                ["-t", toolkit, "-f", scriptPath, fileAssetPath],
                environment: environment));
    }

    static IEnumerable<string> GnuTK_TestData_Toolkits => TestServices.EnumerateToolkits();
}
