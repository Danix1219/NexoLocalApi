using System.Reflection;
using Microsoft.Extensions.Logging;
using Nexo.Common.Redis;
using StackExchange.Redis;

namespace Nexo.Common.Unit;

public sealed class SharedRateLimiterTests
{
    [Fact]
    public async Task Sin_Redis_se_permite_y_el_registro_no_lleva_la_direccion_ni_la_cuenta()
    {
        var registro = new Registro();
        var redis = DispatchProxy.Create<IConnectionMultiplexer, RedisCaido>();

        var permitido = await new SharedRateLimiter(redis, registro)
            .IsAllowedAsync("user:198.51.100.7", 1, TimeSpan.FromMinutes(1));

        Assert.True(permitido);
        var entrada = Assert.Single(registro.Entradas);
        Assert.DoesNotContain("198.51.100.7", entrada, StringComparison.Ordinal);
    }

    public class RedisCaido : DispatchProxy
    {
        // El mensaje de una excepcion de Redis puede incluir la clave: tampoco debe registrarse.
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new RedisException("caido rate:user:198.51.100.7");
    }

    private sealed class Registro : ILogger<SharedRateLimiter>
    {
        public List<string> Entradas { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entradas.Add(formatter(state, exception) + " " + exception);
    }
}
