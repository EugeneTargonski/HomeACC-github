using HomeACC.Models;
using HomeACC.Services;

namespace HomeACC.Endpoints;

public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/accounts")
            .WithTags("Accounts")
            .RequireAuthorization();

        group.MapGet("/", async (IAccountService service) =>
        {
            var accounts = await service.GetAccountsAsync();
            return Results.Ok(accounts);
        })
        .WithName("GetAccounts")
        .Produces<IEnumerable<Account>>(StatusCodes.Status200OK);

        group.MapGet("/{id:int}", async (int id, IAccountService service) =>
        {
            var account = await service.GetAccountByIdAsync(id);
            return account is not null ? Results.Ok(account) : Results.NotFound();
        })
        .WithName("GetAccountById")
        .Produces<Account>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/", async (Account account, IAccountService service) =>
        {
            var created = await service.CreateAccountAsync(account);
            return Results.Created($"/api/accounts/{created.Id}", created);
        })
        .WithName("CreateAccount")
        .Produces<Account>(StatusCodes.Status201Created);

        group.MapPut("/{id:int}", async (int id, Account account, IAccountService service) =>
        {
            var updated = await service.UpdateAccountAsync(id, account);
            return updated ? Results.NoContent() : Results.NotFound();
        })
        .WithName("UpdateAccount")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:int}", async (int id, IAccountService service) =>
        {
            var deleted = await service.DeleteAccountAsync(id);
            return deleted ? Results.NoContent() : Results.NotFound();
        })
        .WithName("DeleteAccount")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/{id:int}/balance", async (int id, IAccountService service) =>
        {
            var balance = await service.GetAccountBalanceAsync(id);
            return balance is not null ? Results.Ok(balance) : Results.NotFound();
        })
        .WithName("GetAccountBalance")
        .Produces<AccountBalance>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);
    }
}