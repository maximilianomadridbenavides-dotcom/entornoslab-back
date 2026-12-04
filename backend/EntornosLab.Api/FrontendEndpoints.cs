using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace EntornosLab.Api;

internal static class FrontendEndpoints
{
    private const int MaxResults = 100;

    internal static void MapFrontendEndpoints(this WebApplication app, bool localTokens, Guid? tenant, bool useSupabase)
    {
        var api = app.MapGroup("/api/v1").RequireAuthorization();
        api.AddEndpointFilter(async (context, next) =>
        {
            var session = context.HttpContext.Features.Get<SupabaseSession>();
            var subject = session is not null ? $"supabase:{session.UserId:D}" :
                GetLocalSubject(context.HttpContext.User, localTokens, tenant);
            if (subject is null)
                return TypedResults.Forbid();

            var db = context.HttpContext.RequestServices.GetRequiredService<EntornosDbContext>();
            var user = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(
                item => item.Activo && item.SubjectSso == subject, context.HttpContext.RequestAborted);
            if (user is null)
                return TypedResults.Forbid();

            if (session is not null && user.ContrasenaCambiadaEn is DateTime updated &&
                session.AuthenticatedAt <= new DateTimeOffset(updated).ToUnixTimeSeconds())
                return TypedResults.Problem(statusCode: 401, title: "Vuelve a iniciar sesión.");

            context.HttpContext.Features.Set(user);
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });

        api.MapGet("/me", (HttpContext context) =>
        {
            var user = Actor(context);
            return TypedResults.Ok(new IdentityView(user.Id, user.Nombre, user.Rol, user.RequiereCambioContrasena));
        }).WithName("miIdentidad").Produces(401).Produces(403);

        if (useSupabase)
            api.MapPost("/acceso/primer-acceso/contrasena", ChangeInitialPassword)
                .WithName("cambiarContrasenaInicial").RequireRateLimiting("primer-acceso")
                .ProducesProblem(400).Produces(401).Produces(403).ProducesProblem(409)
                .Produces(429).ProducesProblem(503);

        var business = api.MapGroup("");
        business.AddEndpointFilter(async (context, next) =>
        {
            if (Actor(context.HttpContext).RequiereCambioContrasena)
                return TypedResults.Problem(statusCode: 403, title: "Cambia la contraseña temporal.",
                    extensions: new Dictionary<string, object?> { ["codigo"] = "contrasena_temporal_pendiente" });

            return await next(context);
        });
        business.MapGet("/mis-cursos", StudentCourses).WithName("misCursos").Produces(401).Produces(403);
        business.MapGet("/ofertas", TeacherOffers).WithName("ofertasListar").Produces(401).Produces(403);
        business.MapGet("/laboratorios/{laboratorioId:guid}", LabStatus).WithName("laboratorioConsultar")
            .Produces(401).Produces(403);
        business.MapGet("/solicitudes/{solicitudId:guid}", RequestStatus).WithName("solicitudConsultar")
            .Produces(401).Produces(403);
    }

    private static string? GetLocalSubject(ClaimsPrincipal user, bool localTokens, Guid? tenant)
    {
        if (localTokens)
            return user.FindFirstValue("sub");

        if (tenant is null ||
            !Guid.TryParse(user.FindFirstValue("tid"), out var tokenTenant) || tokenTenant != tenant ||
            !Guid.TryParse(user.FindFirstValue("oid"), out var objectId) ||
            !(user.FindFirstValue("scp")?.Split(' ').Contains("access_as_user", StringComparer.Ordinal) ?? false))
            return null;

        return $"entra:{tokenTenant:D}:{objectId:D}";
    }

    private static Usuario Actor(HttpContext context) => context.Features.Get<Usuario>()!;

    private static async Task<Results<NoContent, ForbidHttpResult, ProblemHttpResult>> ChangeInitialPassword(
        ChangePasswordBody body, HttpContext context, EntornosDbContext db, SupabaseAuth auth, CancellationToken ct)
    {
        var user = Actor(context);
        var session = context.Features.Get<SupabaseSession>();
        if (!user.RequiereCambioContrasena)
            return TypedResults.Problem(statusCode: 409, title: "El cambio inicial ya se completó.");
        if (session is null || !session.WithPassword)
            return TypedResults.Forbid();
        if (string.IsNullOrWhiteSpace(body.ContrasenaActual) || string.IsNullOrWhiteSpace(body.ContrasenaNueva) ||
            body.ContrasenaActual.Length > 1024 || body.ContrasenaNueva.Length > 1024 ||
            body.ContrasenaActual == body.ContrasenaNueva)
            return TypedResults.Problem(statusCode: 400, title: "Introduce una contraseña nueva y distinta.");

        // Serializa intentos para el mismo usuario, incluso en dos instancias de la API.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({user.Id.ToString("D")}, 0))", ct);
        var pending = db.Usuarios.Where(item => item.Id == user.Id && item.SubjectSso == user.SubjectSso &&
            item.Activo && item.RequiereCambioContrasena);
        if (!await pending.AnyAsync(ct))
            return TypedResults.Problem(statusCode: 409, title: "El usuario requiere una nueva verificación.");
        try
        {
            if (!await auth.ChangePasswordAsync(session.Token, session.UserId, body.ContrasenaActual, body.ContrasenaNueva, ct))
                return TypedResults.Problem(statusCode: 400, title: "El proveedor rechazó el cambio de contraseña.");
        }
        catch (Exception error) when (error is HttpRequestException ||
            (error is OperationCanceledException && !ct.IsCancellationRequested))
        {
            return TypedResults.Problem(statusCode: 503, title: "El proveedor de identidad no confirmó el cambio.");
        }

        var changedAt = DateTime.UtcNow;
        var updated = await pending.ExecuteUpdateAsync(setters => setters
            .SetProperty(item => item.RequiereCambioContrasena, false)
            .SetProperty(item => item.ContrasenaCambiadaEn, changedAt), ct);
        if (updated != 1)
            return TypedResults.Problem(statusCode: 409, title: "El usuario requiere una nueva verificación.");

        await tx.CommitAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<List<CourseView>>, ForbidHttpResult>> StudentCourses(
        HttpContext context, EntornosDbContext db, CancellationToken ct)
    {
        var user = Actor(context);
        if (user.Rol != "Estudiante")
            return TypedResults.Forbid();

        var courses = await (
            from enrollment in db.Matriculas
            where enrollment.UsuarioId == user.Id && enrollment.Activa
            join offer in db.Ofertas on enrollment.OfertaId equals offer.Id
            join subject in db.Asignaturas on offer.AsignaturaId equals subject.Id
            orderby offer.Periodo descending, subject.Codigo, offer.Paralelo, offer.Id
            select new
            {
                offer.Id, Codigo = subject.Codigo, Asignatura = subject.Nombre,
                offer.Periodo, offer.Paralelo, offer.Estado,
                Template = db.Plantillas.Where(item => item.OfertaId == offer.Id)
                    .OrderByDescending(item => item.Revision)
                    .Select(item => new TemplateView(item.Id, item.Revision, item.Nivel, item.Herramientas, item.Fase))
                    .FirstOrDefault(),
                Lab = db.Laboratorios.Where(item => item.MatriculaId == enrollment.Id && item.FinalizadoEn == null)
                    .Select(item => new LabView(item.Id, item.OfertaId, item.Fase, item.ObservadoEn, item.UltimaActividad))
                    .FirstOrDefault()
            }).Take(MaxResults).ToListAsync(ct);

        return TypedResults.Ok(courses.Select(item => new CourseView(
            item.Id, item.Codigo, item.Asignatura, item.Periodo, item.Paralelo, item.Estado,
            item.Template?.Fase, item.Template, item.Lab)).ToList());
    }

    private static async Task<Results<Ok<List<OfferView>>, ForbidHttpResult>> TeacherOffers(
        HttpContext context, EntornosDbContext db, CancellationToken ct)
    {
        var user = Actor(context);
        if (user.Rol is not ("Docente" or "Administrador"))
            return TypedResults.Forbid();

        var offers = await (
            from offer in db.Ofertas
            where user.Rol == "Administrador" || offer.DocenteId == user.Id
            join subject in db.Asignaturas on offer.AsignaturaId equals subject.Id
            orderby offer.Periodo descending, subject.Codigo, offer.Paralelo, offer.Id
            select new OfferView(offer.Id, offer.AsignaturaId, offer.DocenteId, subject.Codigo, subject.Nombre,
                offer.Periodo, offer.Paralelo, offer.Cupo, offer.Estado,
                db.Matriculas.Count(item => item.OfertaId == offer.Id && item.Activa),
                db.Laboratorios.Count(item => item.OfertaId == offer.Id && item.FinalizadoEn == null),
                db.Plantillas.Where(item => item.OfertaId == offer.Id)
                    .OrderByDescending(item => item.Revision)
                    .Select(item => new TemplateView(item.Id, item.Revision, item.Nivel, item.Herramientas, item.Fase))
                    .FirstOrDefault())).Take(MaxResults).ToListAsync(ct);

        return TypedResults.Ok(offers);
    }

    private static async Task<Results<Ok<LabView>, NotFound>> LabStatus(
        Guid laboratorioId, HttpContext context, EntornosDbContext db, CancellationToken ct)
    {
        var user = Actor(context);
        var lab = await (
            from item in db.Laboratorios
            join enrollment in db.Matriculas on item.MatriculaId equals enrollment.Id
            where item.Id == laboratorioId && enrollment.Activa && enrollment.UsuarioId == user.Id
            select new LabView(item.Id, item.OfertaId, item.Fase, item.ObservadoEn, item.UltimaActividad))
            .SingleOrDefaultAsync(ct);
        return lab is null ? TypedResults.NotFound() : TypedResults.Ok(lab);
    }

    private static async Task<Results<Ok<RequestView>, NotFound>> RequestStatus(
        Guid solicitudId, HttpContext context, EntornosDbContext db, CancellationToken ct)
    {
        var actorId = Actor(context).Id;
        var request = await db.Solicitudes.Where(item => item.Id == solicitudId && item.ActorId == actorId)
            .Select(item => new RequestView(item.Id, item.Tipo, item.Estado)).SingleOrDefaultAsync(ct);
        return request is null ? TypedResults.NotFound() : TypedResults.Ok(request);
    }

    internal sealed record ChangePasswordBody(string? ContrasenaActual, string? ContrasenaNueva);
    internal sealed record IdentityView(Guid UsuarioId, string Nombre, string Rol, bool RequiereCambioContrasena);
    internal sealed record TemplateView(Guid Id, int Revision, int Nivel, string[] Herramientas, string Fase);
    internal sealed record CourseView(Guid OfertaId, string CodigoMateria, string Asignatura, string Periodo,
        string Paralelo, string EstadoOferta, string? FasePlantilla, TemplateView? Plantilla, LabView? Laboratorio);
    internal sealed record OfferView(Guid Id, Guid AsignaturaId, Guid DocenteId, string CodigoMateria,
        string Asignatura, string Periodo, string Paralelo, int Cupo, string Estado, int MatriculasActivas,
        int ReservasVigentes, TemplateView? Plantilla);
    internal sealed record LabView(Guid Id, Guid OfertaId, string Fase, DateTime? ObservadoEn, DateTime? UltimaActividad);
    internal sealed record RequestView(Guid Id, string Tipo, string Estado);
}
