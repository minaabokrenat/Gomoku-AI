using GomokuAIProject.Data;
using GomokuAIProject.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GomokuAIProject.Tests.Infrastructure
{
    /// <summary>
    /// Hosts the real application in memory. The only substitution is the database:
    /// SQL Server is replaced by the EF Core in-memory provider.
    /// </summary>
    public class GomokuWebApplicationFactory : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = "GomokuTests-" + Guid.NewGuid();

        protected virtual int AuthAttemptsPerMinute => 1000;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("Security:AuthAttemptsPerMinute", AuthAttemptsPerMinute.ToString());

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_databaseName));
            });
        }

        public GameClient CreateGameClient()
        {
            return new GameClient(CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true
            }));
        }

        public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
        {
            using IServiceScope scope = Services.CreateScope();
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await action(db);
        }

        public Task<int> GetUserIdAsync(string email)
        {
            return WithDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        }

        /// <summary>Creates an active game for a user with the given stones already on the board.</summary>
        public Task<int> SeedGameAsync(int userId, string difficulty, params (int Row, int Col, string Symbol)[] moves)
        {
            return WithDbAsync(async db =>
            {
                var game = new Game { UserId = userId, Difficulty = difficulty, Status = "Active", Winner = "None" };
                db.Games.Add(game);
                await db.SaveChangesAsync();

                int moveNumber = 1;

                foreach (var move in moves)
                {
                    db.GameMoves.Add(new GameMove
                    {
                        GameId = game.Id,
                        Row = move.Row,
                        Col = move.Col,
                        Symbol = move.Symbol,
                        MoveNumber = moveNumber++
                    });
                }

                await db.SaveChangesAsync();

                return game.Id;
            });
        }
    }

    /// <summary>Same application, with a low login/registration rate limit.</summary>
    public class LowRateLimitWebApplicationFactory : GomokuWebApplicationFactory
    {
        public const int Limit = 3;

        protected override int AuthAttemptsPerMinute => Limit;
    }
}
