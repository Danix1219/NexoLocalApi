namespace Nexo.Identity.Application.Features;

/// <summary>
/// Cuándo se borra una cuenta que pidió la baja.
///
/// Desde <see cref="InstantFrom"/> la baja es inmediata: al confirmar, la cuenta y sus datos se
/// eliminan en la misma petición y no hay plazo para arrepentirse. Las solicitudes anteriores ya
/// se habían prometido con 30 días para cancelar (el correo que recibieron lo decía), así que
/// conservan ese plazo.
/// </summary>
public sealed class AccountDeletionPolicy(DateTime instantFrom)
{
    /// <summary>Fecha desde la que una baja nueva es inmediata (UTC).</summary>
    public static readonly DateTime DefaultInstantFrom = new(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Plazo para cancelar que se prometió a las bajas anteriores al cambio.</summary>
    public static readonly TimeSpan LegacyGrace = TimeSpan.FromDays(30);

    public DateTime InstantFrom { get; } = DateTime.SpecifyKind(instantFrom, DateTimeKind.Utc);

    public bool IsInstant(DateTime requestedAt) => requestedAt >= InstantFrom;

    public TimeSpan GraceFor(DateTime requestedAt) => IsInstant(requestedAt) ? TimeSpan.Zero : LegacyGrace;

    public DateTime EffectiveAt(DateTime requestedAt) => requestedAt + GraceFor(requestedAt);

    /// <summary>La baja ya debe ejecutarse: venció su plazo, que en las inmediatas es cero.</summary>
    public bool IsDue(DateTime requestedAt, DateTime now) => EffectiveAt(requestedAt) <= now;

    /// <summary>Toma la fecha de la configuración (<c>Accounts:Deletion:InstantFrom</c>) o la predeterminada.</summary>
    public static AccountDeletionPolicy From(string? configured) =>
        new(DateTime.TryParse(configured, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
            out var value) ? value : DefaultInstantFrom);
}
