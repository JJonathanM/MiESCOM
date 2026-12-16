namespace MiESCOM.Clubes.Api.Endpoints;

/// <summary>Errores con el mensaje que el frontend muestra al usuario (campo "detail").</summary>
public static class Respuestas
{
    public static IResult Invalido(string detalle) =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: detalle);

    public static IResult NoExiste(string detalle) =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, detail: detalle);

    public static IResult Conflicto(string detalle) =>
        Results.Problem(statusCode: StatusCodes.Status409Conflict, detail: detalle);
}
