using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RetroDeepInventory.Application.Updates;

namespace RetroDeepInventory.Online.Tests;

public class GitHubReleaseSourceTests
{
    [Fact]
    public async Task Reads_the_latest_version_without_sending_personal_data()
    {
        using var handler = new FakeHandler(HttpStatusCode.OK, """{"tag_name":"v1.2.3","html_url":"https://exemple.test/piege"}""");
        using var services = Create(handler);
        var source = services.GetRequiredService<IReleaseSource>();

        Assert.Equal("1.2.3", (await source.FindLatestAsync(TestContext.Current.CancellationToken))?.ToString());
        Assert.Equal("https://api.github.com/repos/grmic/RetroDeepInventory/releases/latest", handler.Request!.RequestUri!.AbsoluteUri);
        Assert.Equal("RetroDeepInventory", handler.Request.Headers.UserAgent.ToString());
        Assert.Equal("github.com", source.DownloadPage.Host);
    }

    [Fact]
    public async Task No_release_yet_is_not_an_error()
    {
        using var handler = new FakeHandler(HttpStatusCode.NotFound, "{}");
        using var services = Create(handler);
        Assert.Null(await services.GetRequiredService<IReleaseSource>().FindLatestAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "")]
    [InlineData(HttpStatusCode.OK, "pas du JSON")]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.OK, "{}")]
    [InlineData(HttpStatusCode.OK, """{"tag_name":"derniere"}""")]
    [InlineData(HttpStatusCode.OK, """{"tag_name":12}""")]
    public async Task An_unusable_answer_is_a_network_error(HttpStatusCode status, string body)
    {
        using var handler = new FakeHandler(status, body);
        using var services = Create(handler);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            services.GetRequiredService<IReleaseSource>().FindLatestAsync(TestContext.Current.CancellationToken));
    }

    private static ServiceProvider Create(HttpMessageHandler handler) =>
        new ServiceCollection().AddOnlineModule(handler).BuildServiceProvider();

    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
