using Esf.Api.Common;
using Esf.Api.Data;
using Esf.Api.Domain;
using Esf.Api.Domain.Entities;
using Esf.Api.Drive;
using Esf.Api.Dtos;
using Esf.Api.Modules;
using Esf.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Esf.Api.Tests;

/// <summary>
/// Os encaixes entre o nucleo e os modulos opcionais (Services/ModuleHooks.cs, JobHandlers.cs): com o modulo
/// registrado ele atende; sem ele, o nucleo segue funcionando.
/// </summary>
public class ModuleHooksTests
{
    /// <summary>Os servicos do nucleo que tem encaixe, com os modulos escolhidos, montados como no Program.cs.</summary>
    private static ServiceProvider Create(TwoNucleos f, Action<IServiceCollection>? modules = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<CurrentUserOverride>();
        services.AddScoped<ICurrentUser>(sp => sp.GetRequiredService<CurrentUserOverride>().User ?? TestUser.Anonymous);
        services.AddScoped(sp => new EsfDbContext(f.Options, sp.GetRequiredService<ICurrentUser>()));
        services.AddScoped<NotificationService>();
        services.AddScoped<ProjectService>();
        services.AddScoped<ProgramService>();
        services.AddScoped<UserService>();
        services.AddSingleton(Options.Create(new StorageOptions()));
        services.AddScoped<FileStorageService>();
        services.AddScoped<VolunteerService>();
        services.AddScoped<IHourlyRoutine, ReminderRoutine>();
        modules?.Invoke(services);
        return services.BuildServiceProvider();
    }

    private static readonly IConfiguration NoSettings = new ConfigurationBuilder().Build();

    [Fact]
    public async Task WithoutTheOptionalModulesTheCoreStillWorks()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var services = Create(f);
        using var scope = services.As(f.A.Admin);
        var provider = scope.ServiceProvider;

        Assert.Null((await provider.GetRequiredService<ProjectService>().GetDetailAsync(f.A.ProjectId)).DriveFolderUrl);
        Assert.Null((await provider.GetRequiredService<ProgramService>().GetAsync(f.A.ProgramId)).DriveFolderUrl);
        Assert.IsType<ReminderRoutine>(Assert.Single(provider.GetServices<IHourlyRoutine>()));
        Assert.NotNull(provider.GetRequiredService<UserService>());
    }

    [Fact]
    public async Task TheDriveModuleGivesTheFolderLinks()
    {
        var f = await TwoNucleos.CreateAsync();
        string folder;
        await using (var db = f.Context(f.A.Admin))
            folder = (await db.DriveItems.SingleAsync(i => i.EntityId == f.A.ProgramId)).DriveId!;

        await using var services = Create(f, s => s.AddDriveModule(NoSettings));
        using var scope = services.As(f.A.Admin);

        var program = await scope.ServiceProvider.GetRequiredService<ProgramService>().GetAsync(f.A.ProgramId);
        Assert.Equal(DriveNames.FolderUrl(folder), program.DriveFolderUrl);
    }

    [Fact]
    public async Task TheAiModuleRevokesTheKeysOfADeactivatedAccess()
    {
        var f = await TwoNucleos.CreateAsync();
        // Outro administrador desativa o acesso de quem tem a chave (ninguem desativa o proprio).
        var other = new TestUser { Id = Guid.NewGuid(), Role = UserRole.Administrador, OrganizationId = f.A.OrganizationId };

        await using var services = Create(f, s => s.AddAiModule(NoSettings));
        using (var scope = services.As(other))
            await scope.ServiceProvider.GetRequiredService<UserService>().UpdateAsync(f.A.AdminUserId,
                new UpdateUserRequest { Role = UserRole.Administrador, IsActive = false }, other.Id!.Value);

        await using var db = f.Context(f.A.Admin);
        var key = await db.AiAccessKeys.SingleAsync();
        Assert.NotNull(key.RevokedAt);
        Assert.Equal(other.Id, key.RevokedByUserId);
        // A do outro nucleo segue valendo.
        await using var dbB = f.Context(f.B.Admin);
        Assert.Null((await dbB.AiAccessKeys.SingleAsync()).RevokedAt);
    }

    /// <summary>O outro caminho que desativa um acesso: a ficha de quem saiu do nucleo.</summary>
    [Fact]
    public async Task LeavingTheNucleoAlsoRevokesTheKeys()
    {
        var f = await TwoNucleos.CreateAsync();
        var other = new TestUser { Id = Guid.NewGuid(), Role = UserRole.Administrador, OrganizationId = f.A.OrganizationId };
        await using var services = Create(f, s => s.AddAiModule(NoSettings));

        async Task<(bool IsActive, AiAccessKey Key)> LeaveAsync(bool deactivateAccess)
        {
            using (var scope = services.As(other))
                await scope.ServiceProvider.GetRequiredService<VolunteerService>().UpdateAsync(f.A.VolunteerId,
                    new UpdateVolunteerRequest
                    {
                        Name = "Voluntario a", Email = "voluntario.a@teste.org", Status = VolunteerStatus.ExMembro,
                        DeactivateAccess = deactivateAccess
                    });
            await using var db = f.Context(f.A.Admin);
            return ((await db.Users.SingleAsync(u => !u.IsServiceAccount)).IsActive, await db.AiAccessKeys.SingleAsync());
        }

        // Saiu, mas o acesso ficou: a chave segue valendo.
        var kept = await LeaveAsync(deactivateAccess: false);
        Assert.True(kept.IsActive);
        Assert.Null(kept.Key.RevokedAt);

        var left = await LeaveAsync(deactivateAccess: true);
        Assert.False(left.IsActive);
        Assert.NotNull(left.Key.RevokedAt);
        Assert.Equal(other.Id, left.Key.RevokedByUserId);
    }

    [Fact]
    public async Task EveryKindOfJobHasAHandler()
    {
        var f = await TwoNucleos.CreateAsync();
        await using var services = JobServices.Create(f.Options);
        using var scope = services.CreateScope();

        foreach (var kind in Enum.GetValues<BackgroundJobKind>())
            Assert.NotNull(scope.ServiceProvider.GetKeyedService<IJobHandler>(kind));
    }

    [Fact]
    public async Task AFailingHourlyRoutineDoesNotStopTheOthers()
    {
        var f = await TwoNucleos.CreateAsync();
        var ran = new Counter();
        await using var services = Create(f, s =>
        {
            s.AddSingleton(ran);
            s.AddScoped<IHourlyRoutine, FailingRoutine>();
            s.AddScoped<IHourlyRoutine, CountingRoutine>();
            s.AddApplicationsModule();
        });

        await new HourlyWorker(services.GetRequiredService<IServiceScopeFactory>(), NullLogger<HourlyWorker>.Instance).RunAllAsync();

        Assert.Equal(1, ran.Runs);
        // Ve todos os nucleos, e o que a rotina com erro deixou pela metade nao e gravado pela seguinte.
        Assert.Equal(2, ran.Organizations);
        await using var db = f.SystemContext();
        Assert.False(await db.Organizations.AnyAsync(o => o.Name == FailingRoutine.HalfDone));

        using var scope = services.CreateScope();
        Assert.Contains(scope.ServiceProvider.GetServices<IHourlyRoutine>(), r => r is ApplicationRetentionRoutine);
    }

    private sealed class Counter
    {
        public int Runs { get; set; }
        public int Organizations { get; set; }
    }

    private sealed class FailingRoutine : IHourlyRoutine
    {
        public const string HalfDone = "Pela metade";

        public async Task RunAsync(EsfDbContext db)
        {
            (await db.Organizations.FirstAsync()).Name = HalfDone;
            throw new InvalidOperationException("falha de teste");
        }
    }

    private sealed class CountingRoutine(Counter counter) : IHourlyRoutine
    {
        public async Task RunAsync(EsfDbContext db)
        {
            counter.Runs++;
            counter.Organizations = await db.Organizations.CountAsync();
            await db.SaveChangesAsync();
        }
    }
}
