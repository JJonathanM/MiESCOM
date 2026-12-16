namespace MiESCOM.Clubes.Api.Tareas;

/// <summary>Lo que el sistema hace solo. Revisa al arrancar y cada 10 minutos.</summary>
public sealed class TareasAutomaticas(IServiceScopeFactory scopes, ILogger<TareasAutomaticas> logger) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(10);

    /// <summary>Cada tarea devuelve cuántos registros cambió.</summary>
    private static readonly (string Resultado, Func<IServiceProvider, CancellationToken, Task<int>> Ejecutar)[] Tareas =
    [
        ("solicitudes cerradas porque el alumno no se presentó a la entrevista", CierreDeCitas.EjecutarAsync),
        ("listas sin guardar cerradas con falta para todos", CierreDeListas.EjecutarAsync),
        ("alumnos con su estatus actualizado", ActualizacionDeEstatus.EjecutarAsync),
    ];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Intervalo);
        do
        {
            foreach (var (resultado, ejecutar) in Tareas)
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var cambios = await ejecutar(scope.ServiceProvider, stoppingToken);
                    if (cambios > 0)
                    {
                        logger.LogInformation("Automático: {Cambios} {Resultado}.", cambios, resultado);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "Falló la revisión de {Resultado}; se reintenta en {Intervalo}.", resultado, Intervalo);
                }
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
