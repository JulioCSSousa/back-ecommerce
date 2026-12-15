namespace EcommerceApi.Application.Services.Payment;

public static class SimulationSettings
{
    public static bool IsEnabled(IHostEnvironment environment, IConfiguration configuration)
    {
        return string.Equals(configuration["Payment:Provider"], "Simulation", StringComparison.OrdinalIgnoreCase)
            && (environment.IsDevelopment()
                || (environment.IsProduction()
                    && bool.TryParse(configuration["Payment:AllowSimulationInProduction"], out var allowed)
                    && allowed));
    }
}
