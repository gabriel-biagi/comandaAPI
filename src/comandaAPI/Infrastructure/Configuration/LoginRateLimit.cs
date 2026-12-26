using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using comandaAPI.Models.DTOs.Response;

namespace comandaAPI.Infrastructure.Configuration;

/// <summary>
/// Limits the login attempts of each network. The account lockout only protects one user at a time:
/// without this limit, the same address could keep trying other users forever.
/// </summary>
public static class LoginRateLimit
{
    public const string PolicyName = "login";

    public static IServiceCollection AddLoginRateLimit(
        this IServiceCollection services,
        int maxAttempts,
        TimeSpan window)
    {
        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                GetNetwork(context.Connection.RemoteIpAddress),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = maxAttempts, Window = window }));

            options.OnRejected = async (rejected, cancellationToken) =>
            {
                var context = rejected.HttpContext;

                context.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger(typeof(LoginRateLimit))
                    .LogWarning(
                        "Login blocked by the attempt limit for IP {IpAddress}",
                        context.Connection.RemoteIpAddress);

                // .NET 10 reports the whole window as the remaining time, so the message says "até".
                await context.Response.WriteAsJsonAsync(
                    new LoginResponse
                    {
                        Success = false,
                        Message = "Muitas tentativas de login. " +
                                  $"Aguarde até {window.TotalMinutes:0} minutos e tente novamente."
                    },
                    cancellationToken);
            };
        });
    }

    // An IPv6 client usually owns a whole /64 network and could change its address at every attempt.
    private static string GetNetwork(IPAddress? address)
    {
        if (address is null)
            return string.Empty;

        // Must come first: every IPv4 address written as IPv6 is in the same /64 network.
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return address.ToString();

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes).ToString();
    }
}
