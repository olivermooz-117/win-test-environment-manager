using TestEnvironment.Core.Services;
using Xunit;

namespace TestEnvironment.UnitTests;

public sealed class DiskFileSystemFilterTests
{
    [Theory]
    [InlineData("ext4", true)]
    [InlineData("xfs", true)]
    [InlineData("btrfs", true)]
    [InlineData("ntfs", true)]
    [InlineData("NTFS", true)]
    [InlineData("vfat", true)]
    [InlineData("exfat", true)]
    [InlineData("squashfs", false)]
    [InlineData("tmpfs", false)]
    [InlineData("proc", false)]
    [InlineData("sysfs", false)]
    [InlineData("devtmpfs", false)]
    [InlineData("cgroup2", false)]
    [InlineData("", false)]
    public void IsSupportedDiskFileSystem_ReturnsExpectedResult(
        string fileSystem,
        bool expected)
    {
        var result =
            SystemDiagnosticsService.IsSupportedDiskFileSystem(
                fileSystem);

        Assert.Equal(expected, result);
    }
}
