using Meziantou.AspNetCore.Testing;

using Microsoft.AspNetCore.Antiforgery;

using Ramstack.HtmxToolkit.Configuration;

using static Meziantou.AspNetCore.Testing.Expectations;

namespace Ramstack.HtmxToolkit.BrowserTests;

[TestFixture(HtmxTargetVersion.V1)]
[TestFixture(HtmxTargetVersion.V2)]
[TestFixture(HtmxTargetVersion.V4)]
public class ToolkitScriptTests(HtmxTargetVersion version)
{
    [Test]
    public async Task Post_ToSameOrigin_SendsAntiforgeryTokenInHeader()
    {
        await RunAsync(async page =>
        {
            await ClickAsync(page, "Validate token");

            await Expect(page.Locator("#result")).ToHaveTextAsync("valid");
            await Expect(page.Locator("#token-header")).ToHaveTextAsync("present");
        });
    }

    [Test]
    public async Task Post_WithoutHeaderName_SendsAntiforgeryTokenInForm()
    {
        await RunAsync(async page =>
        {
            await ClickAsync(page, "Validate token");

            await Expect(page.Locator("#result")).ToHaveTextAsync("valid");
            await Expect(page.Locator("#token-header")).ToHaveTextAsync("absent");
        }, options => options.HeaderName = null);
    }

    [Test]
    public async Task Post_ToAnotherOrigin_DoesNotSendAntiforgeryToken()
    {
        await RunAsync(async page =>
        {
            await ClickAsync(page, "Post to another origin");

            await Expect(page.Locator("#token-header")).ToHaveTextAsync("absent");
        });
    }

    [Test]
    public async Task Post_AfterBoostedNavigation_SendsTokenOfNewPage()
    {
        await RunAsync(async page =>
        {
            if (version == HtmxTargetVersion.V4)
                Assert.Ignore("The script does not refresh the token after boosted navigation on HTMX 4.");

            var initialToken = page.Locator("#token").TextContent;

            await page.GetByRole("link", "Reload").ClickAsync();
            await Expect(page.Locator("html")).ToHaveAttributeAsync("data-settled");

            var currentToken = page.Locator("#token").TextContent;
            Assert.That(currentToken, Is.Not.EqualTo(initialToken));

            await ClickAsync(page, "Echo token");

            await Expect(page.Locator("#result")).ToHaveTextAsync(currentToken);
        });
    }

    [TestCase("Get fragment", "partial")]
    [TestCase("Get selection", "full")]
    public async Task Get_SendsRequestType(string button, string expected)
    {
        await RunAsync(async page =>
        {
            await ClickAsync(page, button);

            await Expect(page.Locator("#result")).ToHaveTextAsync(expected);
        });
    }

    [Test]
    public async Task RepeatedEvents_AreTriggeredInOrder()
    {
        await RunAsync(async page =>
        {
            await ClickAsync(page, "Trigger events");

            await Expect(page.Locator("#events")).ToHaveTextAsync("[1][2][text]");
        });
    }

    [TestCase("innerMorph", "old")]
    [TestCase("outerMorph", "new")]
    [TestCase("outerSync", "new")]
    public async Task Swap_ReplacesContent(string style, string expectedClass)
    {
        await RunAsync(async page =>
        {
            await ClickAsync(page, style);

            await Expect(page.Locator("#target > b")).ToHaveTextAsync("new");
            await Expect(page.Locator("#target > i")).ToHaveCountAsync(0);
            await Expect(page.Locator("#target")).ToHaveClassAsync(expectedClass);
        });
    }

    [Test]
    public async Task Swap_TextContent_DoesNotCreateElements()
    {
        await RunAsync(async page =>
        {
            await ClickAsync(page, "textContent");

            await Expect(page.Locator("#target")).ToContainTextAsync("new");
            await Expect(page.Locator("#target > *")).ToHaveCountAsync(0);
        });
    }

    private async Task RunAsync(Func<BrowserPage, Task> test, Action<AntiforgeryOptions>? configureAntiforgery = null)
    {
        await using var app = await ToolkitApp.StartAsync(version, configureAntiforgery);
        var page = await app.OpenPageAsync();

        await test(page);

        Assert.That(page.ScriptErrors, Is.Empty);
    }

    private static Task ClickAsync(BrowserPage page, string button) =>
        page.GetByRole("button", button).ClickAsync();
}
