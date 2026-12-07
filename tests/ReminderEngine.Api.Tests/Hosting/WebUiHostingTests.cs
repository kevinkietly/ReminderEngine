using System.Net;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Hosting;

/// <summary>
/// In Azure the API also serves the built React app from wwwroot. These tests use a stand-in wwwroot
/// with a synthetic index.html and one asset, so they need no Node build.
/// </summary>
[Collection(SqlServerTests.Name)]
public sealed class WebUiHostingTests : IAsyncLifetime
{
    private const string IndexHtml = "<!doctype html><title>Reminder Engine</title><div id=\"root\"></div>";
    private const string AssetJs = "console.log('synthetic asset');";

    private readonly string _webRoot = Directory.CreateTempSubdirectory("reminderengine-wwwroot-").FullName;
    private ApiFactory Factory { get; }
    private HttpClient _client = null!;

    public WebUiHostingTests(SqlServerFixture sqlServer)
    {
        Directory.CreateDirectory(Path.Combine(_webRoot, "assets"));
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), IndexHtml);
        File.WriteAllText(Path.Combine(_webRoot, "assets", "app-1a2b3c.js"), AssetJs);
        Factory = new ApiFactory(sqlServer, webRoot: _webRoot);
    }

    public async Task InitializeAsync()
    {
        await Factory.MigrateAsync();
        _client = Factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await Factory.DisposeAsync();
        Directory.Delete(_webRoot, recursive: true);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/rules")]
    [InlineData("/rules/new")]
    [InlineData("/sends")]
    public async Task PageRoutes_ServeIndexHtml_SoReactRouterCanHandleThem(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(IndexHtml, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task BuiltAssets_AreServedAsFiles()
    {
        var response = await _client.GetAsync("/assets/app-1a2b3c.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(AssetJs, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MissingAsset_Is404_NotTheIndexPage()
    {
        var response = await _client.GetAsync("/assets/missing.js");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/nope")]
    [InlineData("/api/rules/not-a-guid/extra")]
    public async Task UnknownApiPath_Is404ProblemJson_NotTheIndexPage(string path)
    {
        var response = await _client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ApiAndHealth_StillWork_AlongsideTheUi()
    {
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/rules")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health")).StatusCode);
    }
}
