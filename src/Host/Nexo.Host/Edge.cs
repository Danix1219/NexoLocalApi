using Microsoft.AspNetCore.HttpOverrides;

namespace Nexo.Host;

/// <summary>Lo que toca el borde: la direccion real del cliente y las cabeceras de seguridad.</summary>
public static class Edge
{
    /// <summary>
    /// App Service termina TLS y reenvia a Kestrel: sin esto `RemoteIpAddress` es la del proxy y los
    /// limites por IP los comparten todas las personas sin sesion.
    ///
    /// Solo se activa en App Service (`WEBSITE_SITE_NAME`) o con `ForwardedHeaders:Enabled=true`, porque
    /// fuera de un proxy conocido cualquiera podria escribir `X-Forwarded-For`. Si la plataforma ya lo
    /// activo (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`) no se repite: una segunda pasada leeria la
    /// entrada que escribio el propio cliente.
    /// </summary>
    public static bool ShouldForwardHeaders(IConfiguration configuration)
    {
        if (string.Equals(configuration["FORWARDEDHEADERS_ENABLED"], "true", StringComparison.OrdinalIgnoreCase)) return false;
        return configuration.GetValue<bool?>("ForwardedHeaders:Enabled") ?? !string.IsNullOrWhiteSpace(configuration["WEBSITE_SITE_NAME"]);
    }

    public static IApplicationBuilder UseProxyHeaders(this IApplicationBuilder app, IConfiguration configuration)
    {
        if (!ShouldForwardHeaders(configuration)) return app;
        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            // Solo la ultima entrada, la que añade el proxy: lo anterior lo controla el cliente.
            ForwardLimit = 1
        };
        // App Service no publica una direccion fija de su proxy y es la unica entrada al proceso.
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        return app.UseForwardedHeaders(options);
    }

    /// <summary>Cabeceras en toda respuesta, tambien en errores y rechazos por limite.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        context.Response.OnStarting(static state =>
        {
            var headers = ((HttpContext)state).Response.Headers;
            headers.StrictTransportSecurity = "max-age=31536000";
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            return Task.CompletedTask;
        }, context);
        return next(context);
    });
}
