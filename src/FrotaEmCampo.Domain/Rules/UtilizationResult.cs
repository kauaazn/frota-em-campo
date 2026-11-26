namespace FrotaEmCampo.Domain.Rules;

public record UtilizationResult(DateOnly Date, TimeSpan Operating, TimeSpan Idle, TimeSpan Off);
