using Nexo.Identity.Application.Features;

namespace Nexo.Identity.Unit;

public sealed class AccountDeletionPolicyTests
{
    private static readonly DateTime Corte = new(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);
    private readonly AccountDeletionPolicy policy = new(Corte);

    [Fact]
    public void Una_baja_desde_el_corte_es_inmediata_y_vence_al_pedirla()
    {
        var pedida = Corte.AddHours(5);
        Assert.True(policy.IsInstant(pedida));
        Assert.Equal(TimeSpan.Zero, policy.GraceFor(pedida));
        Assert.Equal(pedida, policy.EffectiveAt(pedida));
        Assert.True(policy.IsDue(pedida, pedida));
    }

    [Fact]
    public void Una_baja_anterior_al_corte_conserva_30_dias()
    {
        var pedida = Corte.AddDays(-3);
        Assert.False(policy.IsInstant(pedida));
        Assert.Equal(pedida.AddDays(30), policy.EffectiveAt(pedida));
        Assert.False(policy.IsDue(pedida, pedida.AddDays(29)));
        Assert.True(policy.IsDue(pedida, pedida.AddDays(30)));
    }

    [Fact]
    public void El_instante_del_corte_ya_es_inmediato()
    {
        Assert.True(policy.IsInstant(Corte));
        Assert.False(policy.IsInstant(Corte.AddTicks(-1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no es una fecha")]
    public void Sin_configuracion_valida_se_usa_la_fecha_predeterminada(string? configurada) =>
        Assert.Equal(AccountDeletionPolicy.DefaultInstantFrom, AccountDeletionPolicy.From(configurada).InstantFrom);

    [Fact]
    public void La_fecha_configurada_se_interpreta_en_utc() =>
        Assert.Equal(new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc), AccountDeletionPolicy.From("2030-01-01").InstantFrom);
}
