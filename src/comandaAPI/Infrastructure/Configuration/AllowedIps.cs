using System.Net;
using System.Net.Sockets;

namespace comandaAPI.Infrastructure.Configuration;

/// <summary>
/// Restricts the whole system, including the login page, to the addresses listed in the settings.
/// </summary>
public static class AllowedIps
{
    public const string SettingKey = "AllowedIps";

    /// <summary>Reads addresses and ranges separated by commas (e.g. "203.0.113.10, 198.51.100.0/24").</summary>
    public static bool TryParse(string? setting, out List<IPNetwork> networks)
    {
        networks = [];

        foreach (var entry in (setting ?? string.Empty).Split(
                     ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!TryParseEntry(entry, out var network))
                return false;

            networks.Add(network);
        }

        return networks.Count > 0;
    }

    /// <summary>
    /// Must be the first middleware, so nothing is served to a blocked address. Without the list there
    /// is no restriction, which <see cref="RequiredSettings"/> only accepts in Development.
    /// </summary>
    public static void UseAllowedIps(this WebApplication app)
    {
        if (!TryParse(app.Configuration[SettingKey], out var networks))
            return;

        app.Use((context, next) =>
        {
            var address = context.Connection.RemoteIpAddress;

            // Servers that listen on IPv6 report an IPv4 client as "::ffff:203.0.113.10".
            if (address is { IsIPv4MappedToIPv6: true })
                address = address.MapToIPv4();

            return address is not null && networks.Exists(network => network.Contains(address))
                ? next(context)
                : RejectAsync(context, address);
        });
    }

    private static bool TryParseEntry(string entry, out IPNetwork network)
    {
        network = default;

        var addressText = entry.Split('/')[0];
        if (!IPAddress.TryParse(addressText, out var address))
            return false;

        var isIPv4 = address.AddressFamily == AddressFamily.InterNetwork;

        // .NET reads the incomplete "203.0.113" as 203.0.0.113, which would block the right network.
        if (isIPv4 && address.ToString() != addressText)
            return false;

        // An IPv6 device changes its own address often, but keeps the /64 network of its connection.
        if (!entry.Contains('/'))
            entry += isIPv4 ? "/32" : "/64";

        return IPNetwork.TryParse(entry, out network);
    }

    // The address is shown so the administrator can add it to the list when the provider changes it.
    private static Task RejectAsync(HttpContext context, IPAddress? address)
    {
        var message = $"Acesso não permitido nesta rede. Seu IP: {address}. Fale com o administrador.";

        context.Response.StatusCode = StatusCodes.Status403Forbidden;

        // A page already open calls the API: the login screen reads "message" and the order screen, "Message".
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            return context.Response.WriteAsJsonAsync(
                new Dictionary<string, string> { ["message"] = message, ["Message"] = message });
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        return context.Response.WriteAsync(
            "<!DOCTYPE html><html lang=\"pt-BR\"><meta charset=\"UTF-8\">" +
            "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">" +
            $"<title>Acesso não permitido</title><p>{message}</p></html>");
    }
}
