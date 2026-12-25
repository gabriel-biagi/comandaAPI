using System.Net;
using System.Net.Http.Json;
using comandaAPI.Infrastructure.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace comandaAPI.Tests.IntegrationTests;

public class RegisterTests
{
    private const string EmployeeUsername = "funcionario1";
    private const string EmployeePassword = "Func#Local123";

    [Fact]
    public async Task Register_WhenCalledByAdmin_MustCreateUserWithEmployeeRole()
    {
        await using var factory = new ComandaApiFactory();
        var admin = await factory.CreateLoggedInClientAsync();

        var response = await RegisterEmployeeAsync(admin);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["Employee"], await GetRolesAsync(factory, EmployeeUsername));
    }

    [Fact]
    public async Task Register_WhenRoleAssignmentFails_MustNotKeepUser()
    {
        await using var factory = new ComandaApiFactory();
        var admin = await factory.CreateLoggedInClientAsync();
        await using var context = factory.CreateContext();
        await context.Roles.Where(r => r.Name == "Employee").ExecuteDeleteAsync();

        var response = await RegisterEmployeeAsync(admin);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.False(await context.Users.AnyAsync(u => u.UserName == EmployeeUsername));
    }

    [Fact]
    public async Task Register_WhenCalledByEmployee_MustReturnForbidden()
    {
        await using var factory = new ComandaApiFactory();
        var admin = await factory.CreateLoggedInClientAsync();
        (await RegisterEmployeeAsync(admin)).EnsureSuccessStatusCode();
        var employee = await factory.CreateLoggedInClientAsync(EmployeeUsername, EmployeePassword);

        var response = await RegisterEmployeeAsync(employee, "funcionario2");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static Task<HttpResponseMessage> RegisterEmployeeAsync(
        HttpClient client,
        string userName = EmployeeUsername) =>
        client.PostAsJsonAsync("/api/auth/register", new { userName, password = EmployeePassword });

    private static async Task<IList<string>> GetRolesAsync(ComandaApiFactory factory, string userName)
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByNameAsync(userName);

        Assert.NotNull(user);
        return await userManager.GetRolesAsync(user);
    }
}
