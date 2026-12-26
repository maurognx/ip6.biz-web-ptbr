using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using ip6.biz_web;
using ip6.biz_web.Components;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using IPNetwork = System.Net.IPNetwork;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents();

builder.Services.AddSingleton(services => new GeoIPWrapper(services.GetRequiredService<ILogger<GeoIPWrapper>>(),
                                                           "/var/lib/GeoIP", "GeoLite2-Country.mmdb",
                                                           "GeoLite2-ASN.mmdb"));

builder.Services.Configure<JsonOptions>(opts => opts.SerializerOptions.WriteIndented = true);

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
	app.UseExceptionHandler("/Error", createScopeForErrors: true);
	// The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
	app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.UseForwardedHeaders(new ForwardedHeadersOptions
{
	ForwardedHeaders = ForwardedHeaders.XForwardedFor,
	KnownIPNetworks =
	{
		new IPNetwork(IPAddress.Any, 0), new IPNetwork(IPAddress.IPv6Any, 0)
	}
});

app.MapStaticAssets();
app.MapRazorComponents<App>();

app.MapGet("/info", (
	           HttpContext context, [FromServices] GeoIPWrapper geoIp
           ) =>
           {
	           var remoteIp = context.Connection.RemoteIpAddress;
	           if (remoteIp == null) return Results.InternalServerError();
	           if (remoteIp.IsIPv4MappedToIPv6) remoteIp = remoteIp.MapToIPv4();

	           var addr = remoteIp.ToString();
	           var specialNetwork = GetSpecialNetworkLabel(remoteIp);
	           if (specialNetwork != null)
	           {
		           return Results.Ok(new
		           {
			           address = addr,
			           country = "_united-nations",
			           asn = specialNetwork
		           });
	           }

	           geoIp.Country.TryCountry(addr, out var country);
	           geoIp.Asn.TryAsn(addr, out var asn);

	           return Results.Ok(new
	           {
		           address = addr,
		           country = country?.Country.IsoCode ?? "_unknown",
		           asn = asn is { AutonomousSystemNumber: { } asnNr, AutonomousSystemOrganization: { } asnOrg }
			           ? $"AS{asnNr} {asnOrg}"
			           : "Nenhuma entrada GeoIP encontrada, você é novo por aqui?"
	           });
           });

app.MapGet("/hostname", async (HttpContext context) =>
{
	var remoteIp = context.Connection.RemoteIpAddress;
	if (remoteIp == null) return Results.InternalServerError();
	if (remoteIp.IsIPv4MappedToIPv6) remoteIp = remoteIp.MapToIPv4();

	var host = await GetHostnameAsync(remoteIp.ToString());

	return Results.Ok(new { host.status, host.response });
});

app.MapGet("/proto", (HttpContext context) =>
{
	var addr = context.Connection.RemoteIpAddress;
	return addr == null
		? Results.InternalServerError()
		: Results.Ok(new { protocol = addr.AddressFamily == AddressFamily.InterNetworkV6 ? "6" : "4" });
});

app.MapGet("/icmp", async (HttpContext context) =>
{
	var addr = context.Connection.RemoteIpAddress;
	if (addr == null) return Results.InternalServerError();
	var res = await new Ping().SendPingAsync(addr, 1000);
	return Results.Ok(new { status = res.Status is IPStatus.Success ? "OK" : "FAIL", rtt = $"{res.RoundtripTime} ms" });
});

app.MapGet("/plain", async (HttpContext context, [FromServices] GeoIPWrapper geoIp) =>
{
	var remoteIp = context.Connection.RemoteIpAddress;
	if (remoteIp == null) return Results.InternalServerError();
	if (remoteIp.IsIPv4MappedToIPv6) remoteIp = remoteIp.MapToIPv4();

	var addr = remoteIp.ToString();
	var host = await GetHostnameAsync(addr);
	var specialNetwork = GetSpecialNetworkLabel(remoteIp);

	if (specialNetwork != null)
	{
		return Results.Ok(new
		{
			address  = addr,
			hostname = host.response ?? host.status,
			asn      = specialNetwork
		});
	}

	geoIp.Asn.TryAsn(addr, out var asn);

	return Results.Ok(new
	{
		address  = addr,
		hostname = host.response ?? host.status,
		asn = asn is { AutonomousSystemNumber: { } asnNr, AutonomousSystemOrganization: { } asnOrg }
			? $"AS{asnNr} {asnOrg}"
			: "Nenhuma entrada GeoIP encontrada, você é novo por aqui?"
	});
});

app.Run();

return;

string? GetSpecialNetworkLabel(IPAddress ip)
{
	if (new IPNetwork(IPAddress.Parse("100.64.0.0"), 10).Contains(ip))
		return "CGNAT (RFC 6598)";

	ReadOnlySpan<IPNetwork> privateRanges =
	[
		new(IPAddress.Parse("10.0.0.0"), 8),
		new(IPAddress.Parse("172.16.0.0"), 12),
		new(IPAddress.Parse("192.168.0.0"), 16),
		new(IPAddress.Parse("127.0.0.0"), 8),
		new(IPAddress.Parse("169.254.0.0"), 16),
		new(IPAddress.IPv6Loopback, 128),
		new(IPAddress.Parse("fc00::"), 7),
		new(IPAddress.Parse("fe80::"), 10)
	];

	foreach (var range in privateRanges)
	{
		if (range.Contains(ip))
			return "Rede Interna";
	}

	return null;
}

async Task<(string? response, string status)> GetHostnameAsync(string address)
{
	try
	{
		var cts = new CancellationTokenSource();
		cts.CancelAfter(TimeSpan.FromSeconds(5));
		return ((await Dns.GetHostEntryAsync(address, cts.Token)).HostName, "ok");
	}
	catch (SocketException e) when (e.SocketErrorCode is SocketError.HostNotFound)
	{
		return (null, "none");
	}
	catch
	{
		return (null, "servfail");
	}
}
