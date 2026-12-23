using Application.Common.Behaviours;
using Application.Common.Interfaces;
using Domain.Models.ToolInfo;
using Infrastructure.Persistence;
using LanguageExt;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Черга дій компанії: свіжі дані після очікування й жодних половинчастих змін після збою.</summary>
[Collection(ApiCollection.Name)]
public class CompanyOperationTests(ApiFactory factory)
{
    private sealed record Probe : IRequest<Either<Exception, int>>, ICompanyOperation;

    private sealed class UnhandledProbeException : Exception;

    private async Task<string?> RunAsync(Exception? failure)
    {
        await TestDatabase.ReadyAsync();
        var title = $"probe-{Guid.NewGuid():N}";
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var behaviour = new CompanyOperationBehaviour<Probe, Either<Exception, int>>(
            db, scope.ServiceProvider.GetRequiredService<ICurrentTenant>());
        await behaviour.Handle(new Probe(), async _ =>
        {
            db.ToolStatuses.Add(ToolStatus.New(title));
            await db.SaveChangesAsync();
            return failure is null ? 1 : failure;
        }, default);

        using var check = factory.Services.CreateScope();
        var status = await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().ToolStatuses
            .FirstOrDefaultAsync(s => s.Title == title);
        if (status is not null)
            await check.ServiceProvider.GetRequiredService<ApplicationDbContext>().ToolStatuses
                .Where(s => s.Title == title).ExecuteDeleteAsync();
        return status?.Title;
    }

    [Fact]
    public async Task A_crash_in_the_middle_saves_nothing_and_a_refusal_keeps_its_record()
    {
        Assert.Null(await RunAsync(new UnhandledProbeException()));
        Assert.Null(await RunAsync(new InvalidOperationException("збій")));
        Assert.NotNull(await RunAsync(new Application.Common.Exceptions.RuleViolationException("відмова")));
        Assert.NotNull(await RunAsync(null));
    }

    [Fact]
    public async Task What_was_read_before_the_queue_is_read_again()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var read = await db.ToolStatuses.AsTracking().FirstAsync();
        var behaviour = new CompanyOperationBehaviour<Probe, Either<Exception, int>>(
            db, scope.ServiceProvider.GetRequiredService<ICurrentTenant>());

        await behaviour.Handle(new Probe(), _ =>
        {
            Assert.Equal(EntityState.Detached, db.Entry(read).State);
            return Task.FromResult<Either<Exception, int>>(1);
        }, default);
    }
}
