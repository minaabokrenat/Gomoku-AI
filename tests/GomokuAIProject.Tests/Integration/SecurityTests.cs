using System.Net;
using System.Text;
using GomokuAIProject.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GomokuAIProject.Tests.Integration
{
    public class SecurityTests : IClassFixture<GomokuWebApplicationFactory>
    {
        private readonly GomokuWebApplicationFactory _factory;

        public SecurityTests(GomokuWebApplicationFactory factory)
        {
            _factory = factory;
        }

        private async Task<(GameClient Client, int UserId)> SignedInPlayerAsync()
        {
            string email = $"player-{Guid.NewGuid():N}@example.com";
            GameClient client = _factory.CreateGameClient();
            await client.RegisterAsync("Test Player", email, "password123");
            await client.OpenBoardAsync();

            return (client, await _factory.GetUserIdAsync(email));
        }

        // ---------- Access control ----------

        [Fact]
        public async Task AUser_CannotPlayOrReplayAnotherUsersGame()
        {
            (_, int ownerId) = await SignedInPlayerAsync();
            (GameClient intruder, _) = await SignedInPlayerAsync();
            int gameId = await _factory.SeedGameAsync(ownerId, "Easy", (7, 7, "X"), (7, 8, "O"));

            MoveResult move = await intruder.MoveAsync(gameId, 0, 0);
            Assert.Equal(HttpStatusCode.NotFound, move.Status);

            HttpResponseMessage replay = await intruder.Http.GetAsync($"/Games/Replay/{gameId}");
            Assert.Equal(HttpStatusCode.NotFound, replay.StatusCode);

            Assert.Equal(2, await _factory.WithDbAsync(db => db.GameMoves.CountAsync(m => m.GameId == gameId)));
        }

        [Fact]
        public async Task AGuest_CannotAccessAnotherGuestsGame()
        {
            GameClient firstGuest = _factory.CreateGameClient();
            MoveResult started = await firstGuest.MoveAsync(null, 7, 7);

            GameClient otherGuest = _factory.CreateGameClient();

            MoveResult move = await otherGuest.MoveAsync(started.GameId, 0, 0);
            Assert.Equal(HttpStatusCode.NotFound, move.Status);

            HttpResponseMessage replay = await otherGuest.Http.GetAsync($"/Games/Replay/{started.GameId}");
            Assert.Equal(HttpStatusCode.NotFound, replay.StatusCode);

            string history = await otherGuest.Http.GetStringAsync("/Games/History");
            Assert.DoesNotContain($"/Games/Replay/{started.GameId}\"", history);
        }

        [Fact]
        public async Task UnknownGameId_Returns404()
        {
            GameClient client = _factory.CreateGameClient();

            MoveResult result = await client.MoveAsync(987654, 7, 7);

            Assert.Equal(HttpStatusCode.NotFound, result.Status);
        }

        // ---------- Malformed requests ----------

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("{\"gameId\":\"abc\",\"row\":1,\"col\":1}")]
        [InlineData("{\"row\":\"seven\",\"col\":7,\"difficulty\":\"Easy\"}")]
        [InlineData("[1,2,3]")]
        public async Task MalformedJson_Returns400(string json)
        {
            GameClient client = _factory.CreateGameClient();

            MoveResult result = await client.PostMoveRawAsync(json);

            Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        }

        [Theory]
        [InlineData(-1, 0)]
        [InlineData(0, -1)]
        [InlineData(15, 0)]
        [InlineData(0, 15)]
        [InlineData(int.MaxValue, int.MinValue)]
        public async Task OutOfRangeCells_Return400(int row, int col)
        {
            GameClient client = _factory.CreateGameClient();

            MoveResult result = await client.MoveAsync(null, row, col);

            Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        }

        [Theory]
        [InlineData("Impossible")]
        [InlineData("<script>alert(1)</script>")]
        [InlineData("")]
        public async Task InvalidDifficulty_ForANewGame_Returns400(string difficulty)
        {
            GameClient client = _factory.CreateGameClient();
            int before = await _factory.WithDbAsync(db => db.Games.CountAsync());

            MoveResult result = await client.MoveAsync(null, 7, 7, difficulty);

            Assert.Equal(HttpStatusCode.BadRequest, result.Status);
            Assert.Equal(before, await _factory.WithDbAsync(db => db.Games.CountAsync()));
        }

        [Fact]
        public async Task BoardPage_WithUnknownDifficulty_FallsBackToEasy()
        {
            GameClient client = _factory.CreateGameClient();

            string html = await client.OpenBoardAsync("<b>bad</b>");

            Assert.Contains("id=\"difficulty\" value=\"Easy\"", html);
            Assert.DoesNotContain("<b>bad</b>", html);
        }

        // ---------- CSRF ----------

        [Fact]
        public async Task MakeMove_WithoutAntiforgeryToken_IsRejected()
        {
            GameClient client = _factory.CreateGameClient();
            await client.OpenBoardAsync();
            int gamesBefore = await _factory.WithDbAsync(db => db.Games.CountAsync());

            MoveResult result = await client.PostMoveRawAsync("{\"row\":7,\"col\":7,\"difficulty\":\"Easy\"}", includeToken: false);

            Assert.Equal(HttpStatusCode.BadRequest, result.Status);
            Assert.Equal(gamesBefore, await _factory.WithDbAsync(db => db.Games.CountAsync()));
        }

        [Theory]
        [InlineData("/Account/Register")]
        [InlineData("/Account/Login")]
        [InlineData("/Account/Logout")]
        public async Task FormPosts_WithoutAntiforgeryToken_AreRejected(string url)
        {
            GameClient client = _factory.CreateGameClient();

            HttpResponseMessage response = await client.Http.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["FullName"] = "Csrf Victim",
                ["Email"] = "csrf@example.com",
                ["Password"] = "password123",
                ["ConfirmPassword"] = "password123"
            }));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.False(await _factory.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == "csrf@example.com")));
        }

        [Fact]
        public async Task Logout_IsNotAvailableThroughGet()
        {
            (GameClient client, _) = await SignedInPlayerAsync();

            HttpResponseMessage response = await client.Http.GetAsync("/Account/Logout");

            Assert.NotEqual(HttpStatusCode.Redirect, response.StatusCode);
            string board = await client.Http.GetStringAsync("/Games/Board");
            Assert.Contains("Hello, Test Player", board);
        }

        // ---------- Headers ----------

        [Fact]
        public async Task Responses_IncludeSecurityHeaders()
        {
            HttpResponseMessage response = await _factory.CreateGameClient().Http.GetAsync("/");

            Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").Single());
        }
    }
}
