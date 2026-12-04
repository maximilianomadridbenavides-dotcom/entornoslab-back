using EntornosLab.Api;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
var builder=WebApplication.CreateBuilder(args);
var connection=builder.Configuration.GetConnectionString("EntornosLab") ?? throw new InvalidOperationException("Configure ConnectionStrings__EntornosLab fuera del repositorio.");
builder.Services.AddDbContext<EntornosDbContext>(o=>o.UseNpgsql(connection,x=>x.MigrationsHistoryTable("__ef_migrations","configuracion")));
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.AddComponent("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT"
        });
        return Task.CompletedTask;
    });
    options.AddOperationTransformer((operation, context, _) =>
    {
        if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any())
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = []
            });
        }
        return Task.CompletedTask;
    });
});
builder.Services.AddProblemDetails();
var tenant = builder.Configuration["Identidad:TenantId"];
var audience = builder.Configuration["Identidad:Audience"];
var entraTenant = Guid.Empty;
var useEntra = tenant is not null || audience is not null;
if (useEntra && (!Guid.TryParse(tenant, out entraTenant) || string.IsNullOrWhiteSpace(audience)))
    throw new InvalidOperationException("Configura Identidad:TenantId e Identidad:Audience.");

var supabaseUrl = builder.Configuration["SupabaseAuth:Url"];
var publishableKey = builder.Configuration["SupabaseAuth:PublishableKey"];
var useSupabase = supabaseUrl is not null || publishableKey is not null;
var useLocalTokens = builder.Environment.IsDevelopment() && !useEntra && !useSupabase;
var auth = builder.Services.AddAuthentication(useSupabase ? SupabaseAuth.Scheme : JwtBearerDefaults.AuthenticationScheme);
if (useSupabase)
{
    if (useEntra || !Uri.TryCreate(supabaseUrl, UriKind.Absolute, out var projectUrl) ||
        !(projectUrl.Scheme == "https" || (builder.Environment.IsDevelopment() && projectUrl.IsLoopback && projectUrl.Scheme == "http")) ||
        projectUrl.PathAndQuery != "/" || projectUrl.Fragment.Length != 0 || projectUrl.UserInfo.Length != 0 ||
        string.IsNullOrWhiteSpace(publishableKey) || !publishableKey.StartsWith("sb_publishable_", StringComparison.Ordinal))
        throw new InvalidOperationException("Configura SupabaseAuth:Url y una clave publicable del proyecto, como proveedor único.");

    var authUrl = new Uri(projectUrl, "/auth/v1/");
    builder.Services.AddSingleton(new SupabaseIssuer(authUrl.AbsoluteUri.TrimEnd('/')));
    builder.Services.AddHttpClient<SupabaseAuth>(client =>
    {
        client.BaseAddress = authUrl;
        client.Timeout = TimeSpan.FromSeconds(10);
        client.DefaultRequestHeaders.Add("apikey", publishableKey);
    }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
    auth.AddScheme<AuthenticationSchemeOptions, SupabaseAuthenticationHandler>(SupabaseAuth.Scheme, _ => { });
}
else
{
    auth.AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.IncludeErrorDetails = false;
        if (!useEntra)
            return;

        options.Authority = $"https://login.microsoftonline.com/{entraTenant:D}/v2.0";
        options.Audience = audience;
        options.TokenValidationParameters.ValidIssuers = [options.Authority];
        options.TokenValidationParameters.ValidAudiences = [audience!];
        options.TokenValidationParameters.IssuerValidator = (issuer, _, _) =>
            StringComparer.Ordinal.Equals(issuer, options.Authority) ? issuer :
            throw new Microsoft.IdentityModel.Tokens.SecurityTokenInvalidIssuerException();
    });
}
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("primer-acceso", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirst("sub")?.Value ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonimo",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ??
    (builder.Environment.IsDevelopment() ? ["http://localhost:5173", "http://127.0.0.1:5173"] : []);
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(origins).WithMethods("GET", "POST").WithHeaders("Authorization", "Accept", "Content-Type")));
var app=builder.Build();
if(args.Contains("--migrate")) { using var scope=app.Services.CreateScope(); await scope.ServiceProvider.GetRequiredService<EntornosDbContext>().Database.MigrateAsync(); return; }
if(args.Contains("--seed-demo")) { using var scope=app.Services.CreateScope(); await DemoSeed.Run(scope.ServiceProvider.GetRequiredService<EntornosDbContext>()); return; }
app.UseExceptionHandler();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapFrontendEndpoints(useLocalTokens, useEntra ? entraTenant : null, useSupabase);
var revision = builder.Configuration["RENDER_GIT_COMMIT"];
app.MapGet("/salud/viva", (HttpContext context) =>
{
    if (revision is { Length: 40 } && revision.All(Uri.IsHexDigit))
        context.Response.Headers["X-EntornosLab-Revision"] = revision;

    return Results.Ok(new { estado = "vivo" });
});
app.MapGet("/salud/lista",async(EntornosDbContext db)=>await db.Database.CanConnectAsync()?Results.Ok(new{estado="listo"}):Results.Problem(statusCode:503,title:"Persistencia no disponible"));
if(app.Environment.IsDevelopment()) { app.MapOpenApi(); app.MapGet("/api/v1/desarrollo/resumen",async(EntornosDbContext db)=>Results.Ok(new{usuarios=await db.Usuarios.CountAsync(),asignaturas=await db.Asignaturas.CountAsync(),ofertas=await db.Ofertas.CountAsync(),matriculas=await db.Matriculas.CountAsync(),plantillas=await db.Plantillas.CountAsync(),laboratorios=await db.Laboratorios.CountAsync(),solicitudes=await db.Solicitudes.CountAsync(),eventos=await db.Eventos.CountAsync()})); }
app.Run();
