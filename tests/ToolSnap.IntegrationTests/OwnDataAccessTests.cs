using System.Security.Claims;
using Api.Modules.Errors;
using Api.Security;
using Application.Entities.Users.Exceptions;
using Domain.Models.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Xunit;

namespace ToolSnap.IntegrationTests;

// Працівник не може читати чи змінювати чужі дані, підставивши інший userId.
public sealed class OwnDataAccessTests
{
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly Guid Other = Guid.NewGuid();

    private sealed record Body(Guid UserId);
    private sealed record Batch(IReadOnlyList<Body> Items);

    private static ClaimsPrincipal Principal(Guid id, string role) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, id.ToString()),
            new Claim(ClaimTypes.Role, role)
        ], "test"));

    private static async Task<(bool Executed, IActionResult? Result)> RunAsync(
        RequireSelfAttribute filter, ClaimsPrincipal user, Dictionary<string, object?> arguments)
    {
        var httpContext = new DefaultHttpContext { User = user };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ActionExecutingContext(actionContext, [], arguments, controller: new object());

        var executed = false;
        await filter.OnActionExecutionAsync(context, () =>
        {
            executed = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, [], new object()));
        });

        return (executed, context.Result);
    }

    [Fact]
    public async Task Worker_ReadsOwnRoute_ButNotSomeoneElses()
    {
        var filter = new RequireSelfAttribute { Route = "userId" };
        var worker = Principal(Me, "worker");

        var own = await RunAsync(filter, worker, new() { ["userId"] = Me });
        var foreign = await RunAsync(filter, worker, new() { ["userId"] = Other });

        Assert.True(own.Executed);
        Assert.False(foreign.Executed);
        Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<ObjectResult>(foreign.Result).StatusCode);
    }

    [Fact]
    public async Task Worker_CannotActOnBehalfOfAnotherUser_InBodyOrBatch()
    {
        var filter = new RequireSelfAttribute { Body = "UserId" };
        var worker = Principal(Me, "worker");

        var own = await RunAsync(filter, worker, new() { ["request"] = new Body(Me) });
        var foreign = await RunAsync(filter, worker, new() { ["request"] = new Body(Other) });
        var mixedBatch = await RunAsync(filter, worker,
            new() { ["request"] = new Batch([new Body(Me), new Body(Other)]) });

        Assert.True(own.Executed);
        Assert.False(foreign.Executed);
        Assert.False(mixedBatch.Executed);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("owner")]
    public async Task AdminAndOwner_MayActForAnyone(string role)
    {
        var filter = new RequireSelfAttribute { Route = "userId", Body = "UserId" };

        var result = await RunAsync(filter, Principal(Me, role),
            new() { ["userId"] = Other, ["request"] = new Body(Other) });

        Assert.True(result.Executed);
    }

    [Fact]
    public async Task TokenWithoutUserId_IsRejected()
    {
        var filter = new RequireSelfAttribute { Route = "userId" };
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());

        var result = await RunAsync(filter, anonymous, new() { ["userId"] = Me });

        Assert.False(result.Executed);
    }

    [Fact]
    public void CanActFor_ComparesWithTokenUser()
    {
        var worker = Principal(Me, "worker");

        Assert.True(worker.CanActFor(Me));
        Assert.False(worker.CanActFor(Other));
        Assert.False(worker.IsPrivileged());
        Assert.True(Principal(Me, "admin").CanActFor(Other));
    }

    // Невірний поточний пароль при зміні пароля — це 400, а не 500 з трасуванням.
    [Fact]
    public void WrongCurrentPassword_MapsTo400()
    {
        var result = new InvalidUserPasswordException(UserId.New()).ToObjectResult();

        Assert.Equal(StatusCodes.Status400BadRequest, result.StatusCode);
    }
}
