using System.Text;
using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Modules;
using Esf.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using QuestPDF.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// QuestPDF (geracao de relatorios): licenca comunitaria, uso gratuito por organizacoes sem fins lucrativos.
QuestPDF.Settings.License = LicenseType.Community;
QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable = false;

// ---------- configuracao ----------
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection(StorageOptions.SectionName));
builder.Services.Configure<SeedOptions>(builder.Configuration.GetSection(SeedOptions.SectionName));
builder.Services.Configure<NationalOptions>(builder.Configuration.GetSection(NationalOptions.SectionName));

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
// Sem chave propria a API nao sobe: com a de exemplo, qualquer um criaria um token de administrador.
if (JwtOptions.KeyProblem(jwtOptions.Key, builder.Environment.IsDevelopment()) is { } keyProblem)
    throw new InvalidOperationException(keyProblem);

// ---------- persistencia ----------
// O interceptador grava o historico de alteracoes (quem mudou o que) no mesmo SaveChanges da alteracao.
builder.Services.AddSingleton<AuditInterceptor>();
builder.Services.AddDbContext<EsfDbContext>((services, options) =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default"))
        .AddInterceptors(services.GetRequiredService<AuditInterceptor>()));

// ---------- servicos de aplicacao ----------
builder.Services.AddHttpContextAccessor();
// Quem esta logado; na fila em segundo plano, quem pediu a tarefa (CurrentUserOverride, preenchido pelo JobWorker).
builder.Services.AddScoped<CurrentUserOverride>();
builder.Services.AddScoped<ICurrentUser>(services =>
    services.GetRequiredService<CurrentUserOverride>().User
    ?? new CurrentUser(services.GetRequiredService<IHttpContextAccessor>()));
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddScoped<FileStorageService>();
// Arquivos: com uma conta do Azure Blob Storage configurada, o conteudo sai do banco e vai para la, por tras.
if (builder.Configuration.GetSection(StorageOptions.SectionName).Get<StorageOptions>()?.UsesBlobs == true)
    builder.Services.AddSingleton<IFileBlobs, AzureFileBlobs>();
builder.Services.AddHostedService<StoredFileWorker>();
builder.Services.AddScoped<AuthService>();
// "Entrar com Google": so com o aplicativo do Google configurado; sem ele, a tela mostra apenas e-mail e senha.
builder.Services.Configure<GoogleLoginOptions>(builder.Configuration.GetSection(GoogleLoginOptions.SectionName));
if (builder.Configuration.GetSection(GoogleLoginOptions.SectionName).Get<GoogleLoginOptions>()?.Enabled == true)
    builder.Services.AddSingleton<IGoogleIdentity, GoogleIdentity>();
builder.Services.AddScoped<AccessService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<ProjectService>();
builder.Services.AddScoped<ProgramService>();
builder.Services.AddScoped<ActivityService>();
builder.Services.AddScoped<ActivityCommentService>();
builder.Services.AddScoped<TagService>();
builder.Services.AddScoped<SectorService>();
builder.Services.AddScoped<VolunteerService>();
builder.Services.AddScoped<VolunteerStatusHistoryService>();
builder.Services.AddScoped<IndicatorService>();
builder.Services.AddScoped<ProjectFileService>();
builder.Services.AddScoped<ProjectUpdateService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<OrganizationService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<SignedDocumentService>();
builder.Services.AddScoped<MyTermService>();
builder.Services.AddScoped<ProjectHoursService>();
builder.Services.AddScoped<CertificateService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<SearchService>();
builder.Services.AddScoped<NationalService>();
builder.Services.AddScoped<NationalIndicatorService>();
builder.Services.AddScoped<FollowService>();

// Fila de tarefas longas, processada por tras dentro da propria API, uma de cada vez (IJobHandler).
builder.Services.AddSingleton<JobSignal>();
builder.Services.AddScoped<JobQueue>();
builder.Services.AddHostedService<JobWorker>();

// Rotinas de hora em hora para todos os nucleos: lembretes de prazo, avisos de tarefa atrasada e as dos modulos.
builder.Services.AddScoped<IHourlyRoutine, ReminderRoutine>();
builder.Services.AddHostedService<HourlyWorker>();

// ---------- modulos opcionais ----------
// Cada um registra tudo o que usa (servicos, politicas, limites, rotinas). O nucleo nao cita nenhum deles: quem
// confere e o ModuleBoundaryTests, que tambem lista os arquivos de cada modulo.
builder.Services.AddReportsModule();
builder.Services.AddSpreadsheetsModule();
builder.Services.AddPublicPageModule();
builder.Services.AddApplicationsModule();
builder.Services.AddDriveModule(builder.Configuration);
builder.Services.AddAiModule(builder.Configuration);

// ---------- autenticacao e autorizacao ----------
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
        options.Events = new JwtBearerEvents
        {
            // A assinatura e o prazo ja foram conferidos; aqui, no banco, se o acesso continua valendo e com que perfil.
            // Contexto proprio: o do pedido leria quem esta logado antes do login (CurrentUser le as claims ao ser criado).
            OnTokenValidated = async context =>
            {
                using var scope = context.HttpContext.RequestServices.CreateScope();
                var principal = await SessionValidation.ValidateAsync(
                    scope.ServiceProvider.GetRequiredService<EsfDbContext>(), context.Principal);
                if (principal is null) context.Fail("Sessao encerrada.");
                else context.Principal = principal;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(Policies.ManageProjects, policy =>
        policy.RequireRole(nameof(UserRole.Administrador), nameof(UserRole.Coordenador)));

    options.AddPolicy(Policies.AdminOnly, policy =>
        policy.RequireRole(nameof(UserRole.Administrador)));

    options.AddPolicy(Policies.National, policy =>
        policy.RequireClaim(CurrentUser.NationalClaim));
});

// Endereco real de quem acessa, atras do proxy (ver ClientAddress): vale para o limite de tentativas e para o
// registro da assinatura do termo.
builder.Services.Configure<ForwardedHeadersOptions>(options => ClientAddress.Configure(options, builder.Configuration));

// Links de acesso (rotas publicas): poucas tentativas por minuto de cada endereco.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, token) => new ValueTask(context.HttpContext.Response.WriteAsJsonAsync(
        new { message = "Muitas tentativas seguidas. Aguarde um minuto e tente de novo." }, token));
    options.AddPerAddress(AccessService.RateLimitPolicy, 20, TimeSpan.FromMinutes(1));
    // Paginas publicas: abertas por parceiros, financiadores e candidatos, com folga para recarregar.
    options.AddPerAddress(RateLimits.PublicPages, 60, TimeSpan.FromMinutes(1));
    // Login: o bloqueio por conta (AuthService) nao pega quem testa uma senha comum em muitos e-mails. Com folga para
    // varias pessoas entrando da mesma rede (sede, escola).
    options.AddPerAddress(AuthService.RateLimitPolicy, 20, TimeSpan.FromMinutes(1));
});

// ---------- API ----------
// Formato do JSON e documento OpenAPI: os mesmos do teste que gera os tipos do frontend (Common/ApiContract.cs).
builder.Services.AddEsfControllers();

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Erros de validacao no mesmo formato dos erros de negocio: { message, errors }.
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(entry => entry.Value is not null && entry.Value.Errors.Count > 0)
            .ToDictionary(
                entry => entry.Key,
                entry => entry.Value!.Errors.Select(error => error.ErrorMessage).ToArray());

        // As mensagens dos Dtos sao em portugues; as que o proprio ASP.NET gera (JSON em formato errado, campo
        // obrigatorio sem atributo) vem em ingles e nao vao para a tela.
        static bool FromFramework(string key, string message) =>
            key.StartsWith('$') || message.StartsWith("The ", StringComparison.Ordinal)
                                || message.Contains(" is not valid", StringComparison.Ordinal);

        var first = errors
            .SelectMany(pair => pair.Value.Select(message => (pair.Key, Message: message)))
            .Where(error => !FromFramework(error.Key, error.Message))
            .Select(error => error.Message)
            .FirstOrDefault() ?? "Algum campo veio num formato que não foi reconhecido. Confira os dados e tente de novo.";
        return new BadRequestObjectResult(new { message = first, errors });
    };
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (allowedOrigins.Length > 0)
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().WithExposedHeaders("Content-Disposition");
        else
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod().WithExposedHeaders("Content-Disposition");
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddEsfSwagger();

var app = builder.Build();

// ---------- pipeline ----------
// Primeiro de tudo: troca o endereco do proxy pelo de quem acessa.
app.UseForwardedHeaders();
app.UseMiddleware<ErrorHandlingMiddleware>();

// Documentacao das rotas (/swagger): so no desenvolvimento, ou com Swagger__Enabled=true. No servidor ela mostraria a
// qualquer pessoa o mapa de todas as rotas.
var swaggerEnabled = app.Configuration.GetValue("Swagger:Enabled", app.Environment.IsDevelopment());
if (swaggerEnabled)
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "ESF API v0");
        options.DocumentTitle = "ESF API";
    });
}

app.UseCors();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapAiModule();

// Arquivos enviados (fotos e documentos). Publicos como antes (as tags <img> nao mandam
// token) e com nome unico e imutavel, entao o navegador pode guardar em cache por muito tempo.
app.MapGet($"{Mapping.UploadsUrlPrefix}/{{name}}", async (string name, FileStorageService storage, HttpContext http) =>
    {
        var file = await storage.FindAsync(name);
        if (file is null) return Results.NotFound();

        http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.File(file.Value.Content, file.Value.ContentType);
    })
    .AllowAnonymous()
    .ExcludeFromDescription();

// O endereco raiz responde sempre (a hospedagem pode conferir a saude por ele).
app.MapGet("/", () => swaggerEnabled ? Results.Redirect("/swagger") : Results.Ok(new { status = "ok" }))
    .ExcludeFromDescription();
// Saude da plataforma, com o banco: 503 quando ele nao responde (deploy, vigia do GitHub Actions). Para saber so se o
// processo esta de pe, use o endereco raiz: reiniciar a API nao conserta o banco.
app.MapGet("/api/health", async (EsfDbContext db, HttpContext http) =>
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        var connected = false;
        try
        {
            connected = await db.Database.CanConnectAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            // Passou do prazo: conta como fora do ar.
        }
        return connected
            ? Results.Ok(new { status = "ok", at = DateTime.UtcNow })
            : Results.Json(new { message = "O banco de dados não respondeu." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    })
    .ExcludeFromDescription();

await PrepareDatabaseAsync(app);

app.Run();

// ---------- banco: migrations + dados iniciais ----------
static async Task PrepareDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var provider = scope.ServiceProvider;
    var logger = provider.GetRequiredService<ILogger<Program>>();
    var db = provider.GetRequiredService<EsfDbContext>();

    const int maxAttempts = 15;
    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            await db.Database.MigrateAsync();
            logger.LogInformation("Migrations aplicadas com sucesso.");
            break;
        }
        catch (Exception ex)
        {
            if (attempt == maxAttempts)
            {
                logger.LogError(ex, "Nao foi possivel conectar ao PostgreSQL apos {Attempts} tentativas.", maxAttempts);
                throw;
            }

            logger.LogWarning("PostgreSQL indisponivel (tentativa {Attempt}/{Max}). Nova tentativa em 3s.", attempt, maxAttempts);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }

    var seed = provider.GetRequiredService<IOptions<SeedOptions>>().Value;
    if (seed.Enabled)
        await DbSeeder.SeedAsync(db, seed.DemoPassword, logger);

    // Conta inicial da gestao nacional (variaveis Nacional__AdminEmail e Nacional__AdminPassword), se configurada.
    await NationalService.EnsureInitialAccountAsync(db,
        provider.GetRequiredService<IOptions<NationalOptions>>().Value, logger);

    // Arquivos de versoes anteriores (gravados em disco) que ainda existirem passam para o banco.
    try
    {
        var imported = await provider.GetRequiredService<FileStorageService>()
            .ImportLegacyFilesAsync(app.Environment.ContentRootPath);
        if (imported > 0) logger.LogInformation("{Count} arquivo(s) da pasta de uploads copiado(s) para o banco.", imported);
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Nao foi possivel copiar os arquivos antigos da pasta de uploads para o banco.");
    }
}
