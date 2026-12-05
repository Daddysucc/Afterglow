using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Afterglow.Core;
using Afterglow.PlatformInterop;
using Afterglow.Services;
using AwesomeAssertions;
using Xunit;

namespace Afterglow.Tests;

// Game detection against the real system: the native calls it makes, and what it never calls
public class GameDetectionPlatformSpecs : IDisposable
{
    private readonly string _directoryPath = Path.Combine(
        Path.GetTempPath(),
        "Afterglow.Tests." + Guid.NewGuid().ToString("N")
    );

    public GameDetectionPlatformSpecs() => Directory.CreateDirectory(_directoryPath);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directoryPath, true);
        }
        catch (IOException) { }
    }

    private static string RepositoryPath([CallerFilePath] string filePath = "") =>
        Path.GetDirectoryName(Path.GetDirectoryName(filePath)!)!;

    // ---- Native calls ----

    [Fact]
    public void I_can_list_processes_with_their_parents_and_file_names()
    {
        // Arrange
        using var current = System.Diagnostics.Process.GetCurrentProcess();

        // Act
        var snapshot = ProcessSnapshot.TryTake();

        // Assert
        snapshot.Should().NotBeNull();
        snapshot!.Count.Should().BeGreaterThan(10);

        var self = snapshot.Single(p => p.ProcessId == Environment.ProcessId);
        self.ExeFileName.Should().BeEquivalentTo(Path.GetFileName(Environment.ProcessPath));
        self.ParentProcessId.Should().BeGreaterThan(0);
        snapshot.Should().Contain(p => p.ProcessId == self.ParentProcessId);
    }

    [Fact]
    public void I_can_get_a_process_s_file_name_without_opening_it()
    {
        // Act & assert
        ProcessSnapshot
            .TryGetExeFileName(Environment.ProcessId)
            .Should()
            .BeEquivalentTo(Path.GetFileName(Environment.ProcessPath));
    }

    [Fact]
    public void I_can_get_a_process_s_full_path_without_opening_it()
    {
        // Arrange
        var map = new DevicePathMap(
            DosDevices.GetDriveDevices,
            () => DateTimeOffset.Now,
            TimeSpan.FromSeconds(30)
        );

        // Act
        var imagePath = ProcessSnapshot.TryGetImagePath(Environment.ProcessId);
        var path = map.TryConvert(imagePath);

        // Assert
        imagePath.Should().StartWith(@"\Device\");
        path.Should().BeEquivalentTo(Environment.ProcessPath);
    }

    [Fact]
    public void I_can_get_the_device_the_system_drive_stands_for()
    {
        // Arrange
        var systemDrive = Path.GetPathRoot(Environment.SystemDirectory)![..2];

        // Act
        var devices = DosDevices.GetDriveDevices();

        // Assert
        devices.Should().ContainKey(systemDrive);
        devices[systemDrive].Should().StartWith(@"\Device\");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    // Process IDs are multiples of four, so this one never exists
    [InlineData(int.MaxValue - 2)]
    public void I_cannot_get_the_file_name_of_a_process_that_is_not_running(int processId)
    {
        // Act & assert
        ProcessSnapshot.TryGetExeFileName(processId).Should().BeNull();
    }

    [Fact]
    public void I_can_get_when_a_process_started()
    {
        // Arrange
        using var current = System.Diagnostics.Process.GetCurrentProcess();

        // Act
        using var process = PlatformInterop.Process.TryGet(Environment.ProcessId);
        var startTime = process?.TryGetStartTime();

        // Assert
        startTime.Should().NotBeNull();
        startTime!.Value.Should().BeCloseTo(current.StartTime, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void I_can_get_the_details_of_a_process_for_game_detection()
    {
        // Arrange
        using var process = PlatformInterop.Process.TryGet(Environment.ProcessId);

        // Act
        var path = process?.TryGetExecutableFilePath();

        // Assert
        path.Should().BeEquivalentTo(Environment.ProcessPath);
    }

    [Fact]
    public void I_can_read_the_game_stores_on_this_computer_without_failing()
    {
        // Act
        var sources = GameSources.Load();

        // Assert (whatever is installed here, every path is a full one)
        sources.KnownGames.Should().OnlyContain(g => Path.IsPathFullyQualified(g.Path));
        sources.GameFolders.Should().OnlyContain(f => Path.IsPathFullyQualified(f.Path));
    }

    [Fact]
    public void I_can_look_for_games_on_this_computer_without_failing()
    {
        // Arrange
        var filePath = Path.Combine(_directoryPath, "Settings.json");
        var settings = new SettingsService(filePath);
        var service = new GameDetectionService(settings);

        // Act
        var perMonitor = service.Update(true);
        var global = service.Update(false);
        service.Stop();

        // Assert (this test runner isn't a game, nor is anything it can see in focus)
        perMonitor.Should().NotBeNull();
        global.Should().NotBeNull();
        service.Current.Should().Be(GameDetectionResult.None);
    }

    [Fact]
    public void I_can_read_whether_each_window_on_screen_may_be_see_through_without_failing()
    {
        // Act (layered windows drawn with per-pixel transparency can't have their opacity read)
        var styles = Window
            .GetAllVisible()
            .Select(w =>
                (
                    Styles: w.GetOverlayStyles(),
                    Attributes: w.TryGetLayeredAttributes(),
                    Bounds: w.TryGetFrameBounds()
                )
            )
            .ToArray();

        // Assert (only layered windows ever have attributes to read)
        styles.Should().NotBeEmpty();
        styles.Where(s => s.Attributes is not null).Should().OnlyContain(s => s.Styles.IsLayered);
    }

    // ---- Anti-cheat guardrails ----

    // Calls that anti-cheat watches for, or that read or change other processes: none of them
    // may appear anywhere in the app
    [Theory]
    [InlineData("ReadProcessMemory")]
    [InlineData("WriteProcessMemory")]
    [InlineData("VirtualAllocEx")]
    [InlineData("CreateRemoteThread")]
    [InlineData("EnumProcessModules")]
    [InlineData("Module32First")]
    [InlineData("Module32Next")]
    [InlineData("SetWindowsHookEx")]
    [InlineData("WH_KEYBOARD_LL")]
    [InlineData("WH_MOUSE_LL")]
    [InlineData("PROCESS_VM_READ")]
    [InlineData("PROCESS_QUERY_INFORMATION")]
    [InlineData("PROCESS_ALL_ACCESS")]
    [InlineData("TH32CS_SNAPMODULE")]
    [InlineData("DebugActiveProcess")]
    // Opening processes or threads by other means than limited information
    [InlineData("OpenThread")]
    [InlineData("NtOpenProcess")]
    [InlineData("ZwOpenProcess")]
    [InlineData("NtQueryInformationProcess")]
    [InlineData("ZwQueryInformationProcess")]
    [InlineData("NtReadVirtualMemory")]
    [InlineData("ZwReadVirtualMemory")]
    [InlineData("ZwQuerySystemInformation")]
    // Taking over others' handles, or input
    [InlineData("DuplicateHandle")]
    [InlineData("AttachThreadInput")]
    // .NET's ways to read another process's modules (which read its memory to do so)
    [InlineData(".MainModule")]
    [InlineData(".Modules")]
    public void I_never_get_other_processes_read_or_hooked(string forbidden)
    {
        // Arrange
        var sources = Directory
            .EnumerateFiles(RepositoryPath(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\"))
            .Where(f => !f.Contains(".Tests"));

        // Act
        var offenders = sources
            .Where(f => File.ReadAllText(f).Contains(forbidden, StringComparison.Ordinal))
            .ToArray();

        // Assert
        offenders.Should().BeEmpty();
    }

    [Fact]
    public void I_only_get_processes_opened_for_limited_information()
    {
        // Arrange
        var sources = Directory
            .EnumerateFiles(RepositoryPath(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\"))
            .Where(f => !f.Contains(".Tests"))
            .ToDictionary(f => f, File.ReadAllText);

        // Act
        var callers = sources
            .Where(s => Regex.IsMatch(s.Value, @"\bOpenProcess\s*\("))
            .Select(s => Path.GetFileName(s.Key))
            .Order()
            .ToArray();

        var processSource = sources
            .Single(s => s.Key.EndsWith(@"PlatformInterop\Process.cs"))
            .Value;

        // Assert (declared once, and called once, asking only for limited information)
        callers.Should().Equal("NativeMethods.Kernel32.cs", "Process.cs");
        processSource.Should().Contain("QueryLimitedInformation = 0x1000;");
        Regex
            .Matches(processSource, @"OpenProcess\(([^,]+),")
            .Select(m => m.Groups[1].Value.Trim())
            .Should()
            .Equal("QueryLimitedInformation");
    }

    [Fact]
    public void I_only_get_system_information_asked_for_to_name_a_process_by_its_ID()
    {
        // Arrange (other classes list every process's handles, or the kernel's modules)
        var sources = Directory
            .EnumerateFiles(RepositoryPath(), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(@"\obj\") && !f.Contains(@"\bin\"))
            .Where(f => !f.Contains(".Tests"))
            .ToDictionary(f => f, File.ReadAllText);

        // Act
        var callers = sources
            .Where(s => Regex.IsMatch(s.Value, @"\bNtQuerySystemInformation\s*\("))
            .Select(s => Path.GetFileName(s.Key))
            .Order()
            .ToArray();

        var snapshotSource = sources
            .Single(s => s.Key.EndsWith(@"PlatformInterop\ProcessSnapshot.cs"))
            .Value;

        // Assert (declared once, and called once, for SystemProcessIdInformation alone)
        callers.Should().Equal("NativeMethods.Kernel32.cs", "ProcessSnapshot.cs");
        snapshotSource.Should().Contain("const int systemProcessIdInformation = 88;");
        Regex
            .Matches(snapshotSource, @"NtQuerySystemInformation\(\s*([^,]+),")
            .Select(m => m.Groups[1].Value.Trim())
            .Should()
            .Equal("systemProcessIdInformation");
    }

    [Fact]
    public void I_only_get_processes_listed_in_a_snapshot_never_their_modules()
    {
        // Arrange
        var source = File.ReadAllText(
            Path.Combine(RepositoryPath(), "Afterglow.PlatformInterop", "ProcessSnapshot.cs")
        );

        // Act & assert
        source.Should().Contain("SnapProcess = 0x00000002;");
        Regex
            .Matches(source, @"CreateToolhelp32Snapshot\(([^,]+),")
            .Select(m => m.Groups[1].Value.Trim())
            .Should()
            .Equal("SnapProcess");
    }
}
