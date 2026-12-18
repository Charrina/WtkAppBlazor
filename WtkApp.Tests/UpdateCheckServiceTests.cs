using Microsoft.Extensions.Logging.Abstractions;
using WtkApp.Services;

namespace WtkApp.Tests;

public sealed class UpdateCheckServiceTests
{
	[Fact]
	public void DownloadUrl_PointsToGitHubPublishOutput()
	{
		var service = new UpdateCheckService(NullLogger<UpdateCheckService>.Instance);
		var expectedPlatform = OperatingSystem.IsWindows() ? "Windows" : "Linux";

		Assert.StartsWith("https://github.com/Charrina/WtkAppBlazor/tree/main/publish/", service.DownloadUrl);
		Assert.EndsWith(expectedPlatform + "/output", service.DownloadUrl);
	}

	[Fact]
	public void DownloadBase_And_RawBase_PointToGitHub()
	{
		Assert.Equal("https://github.com/Charrina/WtkAppBlazor/tree/main/publish/", UpdateCheckService.DownloadBase);
		Assert.Equal("https://raw.githubusercontent.com/Charrina/WtkAppBlazor/main/publish/", UpdateCheckService.RawBase);
	}
}
