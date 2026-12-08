using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Reflection;
using Xunit;

namespace ToolSnap.IntegrationTests;

public class RoleAttributeTests
{
    /// <summary>Правила за ролями описані лише політиками, а не переліками в атрибутах.</summary>
    [Fact]
    public void No_endpoint_lists_roles_in_its_attribute()
    {
        var offenders = typeof(Program).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type))
            .SelectMany(type => type.GetMethods().Cast<MemberInfo>().Append(type))
            .Where(member => member.GetCustomAttributes<AuthorizeAttribute>()
                .Any(attribute => attribute.Roles is not null))
            .Select(member => $"{member.DeclaringType?.Name}.{member.Name}")
            .ToList();

        Assert.Empty(offenders);
    }
}
