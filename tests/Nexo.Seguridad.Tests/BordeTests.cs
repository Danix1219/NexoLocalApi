using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Nexo.Seguridad.Tests;

/// <summary>Autorizacion de todas las rutas publicadas, cabeceras de seguridad y direccion del cliente.</summary>
[Collection("seguridad")]
[Trait("Category", "Seguridad")]
public sealed class BordeTests(InfraDeSeguridad infra)
{
    /// <summary>
    /// Lo unico que puede usarse sin sesion. Una ruta nueva que no la exija hace fallar la prueba
    /// hasta que alguien la añada aqui a proposito.
    /// </summary>
    private static readonly string[] Publicas =
    [
        "GET /v1/discovery/categories",
        "GET /v1/discovery/feed",
        "GET /v1/discovery/map/nearby",
        "GET /v1/discovery/media/{}",
        "GET /v1/discovery/media/{}/thumb",
        "GET /v1/discovery/places/reverse",
        "GET /v1/discovery/places/search",
        "GET /v1/discovery/providers/{}",
        "GET /v1/discovery/providers/{}/works",
        "GET /v1/discovery/search/providers",
        "GET /v1/discovery/search/suggest",
        "GET /v1/engagement/providers/{}/reviews",
        "GET /v1/identity/profiles/{}",
        "POST /connect/token",
        "POST /v1/identity/accounts",
        "POST /v1/identity/email/verification",
        "POST /v1/identity/email/verification/confirm",
        "POST /v1/identity/password/forgot",
        "POST /v1/identity/password/reset"
    ];

    [Fact]
    public async Task TodaRutaDeNegocioExigeSesionSalvoLasPublicasDeclaradas()
    {
        var protegidas = new List<(string Metodo, string Plantilla)>();
        var abiertas = new List<string>();
        using (var host = new HostDeSeguridad(infra.CadenaMongo, infra.CadenaRedis))
        {
            _ = host.CreateClient();
            var rutas = host.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
            foreach (var ruta in rutas)
            {
                var plantilla = "/" + ruta.RoutePattern.RawText!.Trim('/');
                if (!plantilla.StartsWith("/v1/", StringComparison.Ordinal) && plantilla != "/connect/token") continue;
                var exige = ruta.Metadata.GetMetadata<IAuthorizeData>() is not null && ruta.Metadata.GetMetadata<IAllowAnonymous>() is null;
                foreach (var metodo in ruta.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
                    if (exige) protegidas.Add((metodo, plantilla));
                    else abiertas.Add($"{metodo} {System.Text.RegularExpressions.Regex.Replace(plantilla, @"\{[^}]*\}", "{}")}");
            }
        }

        Assert.Equal(Publicas.Order(StringComparer.Ordinal), abiertas.Distinct().Order(StringComparer.Ordinal));
        Assert.True(protegidas.Count >= 70, $"Solo se encontraron {protegidas.Count} rutas protegidas.");

        var fallos = new List<string>();
        // Un cliente nuevo cada pocas peticiones: cada uno tiene su propio cupo por minuto.
        foreach (var grupo in protegidas.Chunk(20))
        {
            using var host = new HostDeSeguridad(infra.CadenaMongo, infra.CadenaRedis);
            using var client = host.CreateClient();
            foreach (var (metodo, plantilla) in grupo)
            {
                var url = System.Text.RegularExpressions.Regex.Replace(plantilla, @"\{[^}]*\}", m =>
                    m.Value.Contains(":int", StringComparison.Ordinal) ? "1"
                    : m.Value.Contains("section", StringComparison.Ordinal) || m.Value.Contains("kind", StringComparison.Ordinal) ? "zone"
                    : Guid.NewGuid().ToString());
                using var request = new HttpRequestMessage(new HttpMethod(metodo), url);
                using var response = await client.SendAsync(request);
                if (response.StatusCode != HttpStatusCode.Unauthorized) fallos.Add($"{metodo} {plantilla} -> {(int)response.StatusCode}");
            }
        }

        Assert.True(fallos.Count == 0, "Rutas protegidas que no respondieron 401 sin sesion:\n" + string.Join("\n", fallos));
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/v1/discovery/categories")]
    [InlineData("/v1/identity/me")]
    [InlineData("/no-existe")]
    public async Task TodaRespuestaLlevaCabecerasDeSeguridad(string ruta)
    {
        using var host = new HostDeSeguridad(infra.CadenaMongo, infra.CadenaRedis);
        using var client = host.CreateClient();
        using var response = await client.GetAsync(ruta);
        string Valor(string nombre) => response.Headers.TryGetValues(nombre, out var valores) ? string.Join(",", valores) : "";
        Assert.Equal("max-age=31536000", Valor("Strict-Transport-Security"));
        Assert.Equal("DENY", Valor("X-Frame-Options"));
        Assert.Equal("no-referrer", Valor("Referrer-Policy"));
        Assert.Contains("nosniff", response.Headers.TryGetValues("X-Content-Type-Options", out var tipo)
            ? string.Join(",", tipo)
            : response.Content.Headers.TryGetValues("X-Content-Type-Options", out var contenido) ? string.Join(",", contenido) : "");
    }

    [Fact]
    public async Task LasImagenesTienenSuPropioCupo()
    {
        using var host = new HostDeSeguridad(infra.CadenaMongo, infra.CadenaRedis);
        using var client = host.CreateClient();
        var estados = new List<HttpStatusCode>();
        // Mas que el cupo publico por minuto, como una pantalla llena de miniaturas.
        for (var i = 0; i < 75; i++)
        {
            using var respuesta = await client.GetAsync($"/v1/discovery/media/{Guid.NewGuid()}/thumb");
            estados.Add(respuesta.StatusCode);
        }
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, estados);

        // Y no consumen el de las demas rutas publicas.
        using var categorias = await client.GetAsync("/v1/discovery/categories");
        Assert.NotEqual(HttpStatusCode.TooManyRequests, categorias.StatusCode);
    }

    [Theory]
    [InlineData(null, "private, max-age=300")]
    [InlineData("false", "private, max-age=300")]
    [InlineData("true", "public, max-age=300")]
    public void SoloConCdnLasImagenesAdmitenCacheCompartida(string? compartida, string esperada)
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["MediaStorage:SharedCache"] = compartida }).Build();
        Assert.Equal(esperada, Nexo.Discovery.Endpoints.MediaEndpoints.CacheDeImagen(configuracion));
    }

    [Theory]
    [InlineData(null, null, null, false)]
    [InlineData("nexolocal", null, null, true)]
    [InlineData(null, "true", null, true)]
    [InlineData("nexolocal", "false", null, false)]
    // La plataforma ya procesa las cabeceras: repetirlo permitiria falsificar la direccion.
    [InlineData("nexolocal", "true", "true", false)]
    public void LasCabecerasDelProxySoloSeCreenDetrasDeUnProxyConocido(string? sitio, string? opcion, string? plataforma, bool esperado)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["WEBSITE_SITE_NAME"] = sitio,
            ["ForwardedHeaders:Enabled"] = opcion,
            ["FORWARDEDHEADERS_ENABLED"] = plataforma
        }).Build();
        Assert.Equal(esperado, Nexo.Host.Edge.ShouldForwardHeaders(configuracion));
    }

    [Fact]
    public async Task DetrasDelProxySoloCuentaLaUltimaDireccion()
    {
        var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder();
        builder.WebHost.UseSetting(Microsoft.AspNetCore.Hosting.WebHostDefaults.ServerUrlsKey, "http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["ForwardedHeaders:Enabled"] = "true" });
        await using var app = builder.Build();
        Nexo.Host.Edge.UseProxyHeaders(app, app.Configuration);
        Microsoft.AspNetCore.Builder.RunExtensions.Run(app, context =>
            Microsoft.AspNetCore.Http.HttpResponseWritingExtensions.WriteAsync(context.Response, context.Connection.RemoteIpAddress!.ToString()));
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        // La primera la escribe quien quiere hacerse pasar por otro; la ultima la añade el proxy.
        request.Headers.Add("X-Forwarded-For", "203.0.113.66, 198.51.100.7:52344");
        using var response = await client.SendAsync(request);
        Assert.Equal("198.51.100.7", await response.Content.ReadAsStringAsync());
    }
}
