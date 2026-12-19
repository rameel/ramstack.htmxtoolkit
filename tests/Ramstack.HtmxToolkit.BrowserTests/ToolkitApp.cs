using Meziantou.AspNetCore.Testing;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.TestHost;

using Ramstack.HtmxToolkit.Configuration;
using Ramstack.HtmxToolkit.Hosting;

namespace Ramstack.HtmxToolkit.BrowserTests;

/// <summary>
/// Represents an in-memory application whose pages run HTMX and the Toolkit script in a browser engine.
/// </summary>
internal sealed class ToolkitApp : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly WebAppBrowser _browser;

    private ToolkitApp(WebApplication app)
    {
        _app = app;
        _browser = WebAppBrowser.Create(app.GetTestServer());
    }

    /// <summary>
    /// Starts an application that uses the specified HTMX major version.
    /// </summary>
    /// <param name="version">The HTMX major version that the pages load.</param>
    /// <param name="configureAntiforgery">The delegate that configures antiforgery options.</param>
    /// <returns>
    /// The started application.
    /// </returns>
    public static async Task<ToolkitApp> StartAsync(HtmxTargetVersion version, Action<AntiforgeryOptions>? configureAntiforgery = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            // Razor Pages and static web assets are looked up by the application name,
            // which is the name of the test host by default.
            ApplicationName = typeof(ToolkitApp).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory
        });

        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.WebHost.UseStaticWebAssets();

        builder.Services.AddRazorPages();
        builder.Services.AddAntiforgery(options => configureAntiforgery?.Invoke(options));
        builder.Services.AddHtmxToolkit(options =>
        {
            switch (version)
            {
                case HtmxTargetVersion.V1:
                    options.UseHtmxV1();
                    break;
                case HtmxTargetVersion.V2:
                    options.UseHtmxV2();
                    break;
                case HtmxTargetVersion.V4:
                    options.UseHtmxV4();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(version));
            }
        });

        var app = builder.Build();
        app.UseStaticFiles();
        app.MapRazorPages();
        MapEndpoints(app);

        await app.StartAsync();
        return new ToolkitApp(app);
    }

    /// <summary>
    /// Opens the test page.
    /// </summary>
    /// <returns>
    /// The opened page.
    /// </returns>
    public Task<BrowserPage> OpenPageAsync() =>
        _browser.OpenAsync("/");

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _browser.DisposeAsync();
        await _app.DisposeAsync();
    }

    private static void MapEndpoints(WebApplication app)
    {
        app.MapPost("/antiforgery", async (HttpContext context, IAntiforgery antiforgery) =>
            Html(await antiforgery.IsRequestValidAsync(context) ? "valid" : "invalid"));

        app.MapPost("/token", (HttpContext context, IAntiforgery antiforgery) =>
            Html(context.Request.Headers[antiforgery.GetTokens(context).HeaderName!].ToString()));

        app.MapGet("/request-type", (HttpRequest request) =>
        {
            var type = request.IsHtmxFullRequest() ? "full" : request.IsHtmxPartialRequest() ? "partial" : "unspecified";
            return Html($"""<div id="selected">{type}</div>""");
        });

        app.MapGet("/events", (HttpResponse response) =>
        {
            response.Htmx(htmx => htmx
                .TriggerEvent("saved", new { id = 1 })
                .TriggerEvent("saved", new { id = 2 })
                .TriggerEvent("saved", "text"));

            return Html("done");
        });

        app.MapGet("/swap/{style}", (string style) =>
            Html(style.StartsWith("outer", StringComparison.Ordinal)
                ? """<div id="target" class="new"><b>new</b></div>"""
                : "<b>new</b>"));
    }

    private static IResult Html(string content) =>
        Results.Content(content, "text/html");
}
