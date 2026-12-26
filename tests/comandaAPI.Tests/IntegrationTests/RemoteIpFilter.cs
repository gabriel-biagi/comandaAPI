using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace comandaAPI.Tests.IntegrationTests;

/// <summary>The test server has no network, so the client address comes from a header that exists only in the tests.</summary>
public class RemoteIpFilter : IStartupFilter
{
    public const string Header = "X-Test-Remote-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            context.Connection.RemoteIpAddress =
                IPAddress.TryParse(context.Request.Headers[Header], out var address) ? address : IPAddress.Loopback;

            return nextMiddleware(context);
        });

        next(app);
    };
}
