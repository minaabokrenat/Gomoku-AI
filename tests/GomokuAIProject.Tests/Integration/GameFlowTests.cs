using System.Net;
using GomokuAIProject.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GomokuAIProject.Tests.Integration
{
    public class GameFlowTests : IClassFixture<GomokuWebApplicationFactory>
    {
        private readonly GomokuWebApplicationFactory _factory;

        public GameFlowTests(GomokuWebApplicationFactory factory)
        {
            _factory = factory;
        }

        private async Task<(GameClient Client, int UserId)> SignedInPlayerAsync()
        {
            string email = $"player-{Guid.NewGuid():N}@example.com";
            GameClient client = _factory.CreateGameClient();

            HttpResponseMessage response = await client.RegisterAsync("Test Player", email, "password123");
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

            await client.OpenBoardAsync();

            return (client, await _factory.GetUserIdAsync(email));
        }

        [Fact]
        public async Task OpeningTheBoardPage_DoesNotCreateAGameRecord()
        {
            int before = await _factory.WithDbAsync(db => db.Games.CountAsync());

            GameClient client = _factory.CreateGameClient();
            await client.OpenBoardAsync("Hard");
            await client.OpenBoardAsync("Medium");
            await client.OpenBoardAsync("Easy");

            int after = await _factory.WithDbAsync(db => db.Games.CountAsync());
            Assert.Equal(before, after);
        }

        [Theory]
        [InlineData("Easy")]
        [InlineData("Medium")]
        [InlineData("Hard")]
        public async Task FirstMove_CreatesTheGame_AndTheAiReplies(string difficulty)
        {
            GameClient client = _factory.CreateGameClient();
            await client.OpenBoardAsync(difficulty);

            MoveResult result = await client.MoveAsync(null, 7, 7, difficulty);

            Assert.Equal(HttpStatusCode.OK, result.Status);
            Assert.False(result.GameOver);
            Assert.Equal("X", result.Board[7][7]);
            Assert.Equal(1, result.Count("X"));
            Assert.Equal(1, result.Count("O"));

            var game = await _factory.WithDbAsync(db => db.Games.Include(g => g.Moves).SingleAsync(g => g.Id == result.GameId));
            Assert.Equal(difficulty, game.Difficulty);
            Assert.Equal("Active", game.Status);
            Assert.Equal(new[] { 1, 2 }, game.Moves.OrderBy(m => m.MoveNumber).Select(m => m.MoveNumber));
        }

        [Fact]
        public async Task ConsecutiveMoves_ContinueTheSameGame()
        {
            GameClient client = _factory.CreateGameClient();
            MoveResult first = await client.MoveAsync(null, 7, 7, "Hard");

            (int row, int col) = Enumerable.Range(0, 15)
                .SelectMany(r => Enumerable.Range(0, 15).Select(c => (r, c)))
                .First(cell => first.Board[cell.r][cell.c] == "");

            MoveResult second = await client.MoveAsync(first.GameId, row, col);

            Assert.Equal(first.GameId, second.GameId);
            Assert.Equal(2, second.Count("X"));
            Assert.Equal(2, second.Count("O"));
        }

        [Fact]
        public async Task TheServerIgnoresABoardSentByTheClient()
        {
            GameClient client = _factory.CreateGameClient();

            // A tampered client claims four X stones next to the move it is about to play.
            string[][] fakeBoard = Enumerable.Range(0, 15).Select(_ => Enumerable.Repeat("", 15).ToArray()).ToArray();
            for (int col = 0; col < 4; col++) fakeBoard[0][col] = "X";

            MoveResult result = await client.MoveAsync(null, 0, 4, "Easy", new { board = fakeBoard });

            Assert.Equal(HttpStatusCode.OK, result.Status);
            Assert.False(result.GameOver);
            Assert.Equal(1, result.Count("X"));
            Assert.Equal(2, await _factory.WithDbAsync(db => db.GameMoves.CountAsync(m => m.GameId == result.GameId)));
        }

        [Fact]
        public async Task OccupiedCell_IsRejected_AndNothingIsSaved()
        {
            (GameClient client, int userId) = await SignedInPlayerAsync();
            int gameId = await _factory.SeedGameAsync(userId, "Easy", (7, 7, "X"), (7, 8, "O"));

            MoveResult result = await client.MoveAsync(gameId, 7, 8);

            Assert.Equal(HttpStatusCode.OK, result.Status);
            Assert.Equal("This cell is already used.", result.Message);
            Assert.Equal(2, await _factory.WithDbAsync(db => db.GameMoves.CountAsync(m => m.GameId == gameId)));
        }

        [Theory]
        [InlineData("Medium")]
        [InlineData("Hard")]
        public async Task AiBlocksAFourInARow(string difficulty)
        {
            (GameClient client, int userId) = await SignedInPlayerAsync();
            int gameId = await _factory.SeedGameAsync(userId, difficulty,
                (7, 4, "X"), (0, 0, "O"), (7, 5, "X"), (0, 14, "O"), (7, 6, "X"), (14, 0, "O"));

            MoveResult result = await client.MoveAsync(gameId, 7, 7);

            Assert.False(result.GameOver);
            Assert.True(result.Board[7][3] == "O" || result.Board[7][8] == "O", result.Message);
        }

        [Theory]
        [InlineData("Medium")]
        [InlineData("Hard")]
        public async Task AiTakesAnImmediateWin_AndTheGameIsRecorded(string difficulty)
        {
            (GameClient client, int userId) = await SignedInPlayerAsync();
            int gameId = await _factory.SeedGameAsync(userId, difficulty,
                (0, 0, "X"), (3, 10, "O"), (0, 2, "X"), (4, 10, "O"), (14, 14, "X"), (5, 10, "O"), (6, 10, "O"));

            MoveResult result = await client.MoveAsync(gameId, 12, 2);

            Assert.True(result.GameOver);
            Assert.Equal("AI", result.Winner);

            var game = await _factory.WithDbAsync(db => db.Games.Include(g => g.GameResult).SingleAsync(g => g.Id == gameId));
            Assert.Equal("Finished", game.Status);
            Assert.Equal("AI", game.Winner);
            Assert.NotNull(game.FinishedAt);
            Assert.Equal("AI", game.GameResult!.Winner);
            Assert.Equal(9, game.GameResult.TotalMoves);
        }

        [Fact]
        public async Task PlayerWin_FinishesTheGame_AndLaterMovesAreRejected()
        {
            (GameClient client, int userId) = await SignedInPlayerAsync();
            int gameId = await _factory.SeedGameAsync(userId, "Easy",
                (2, 0, "X"), (12, 0, "O"), (2, 1, "X"), (12, 1, "O"),
                (2, 2, "X"), (12, 2, "O"), (2, 3, "X"), (12, 3, "O"));

            MoveResult win = await client.MoveAsync(gameId, 2, 4);
            Assert.True(win.GameOver);
            Assert.Equal("Player", win.Winner);

            MoveResult afterWin = await client.MoveAsync(gameId, 5, 5);
            Assert.Equal(HttpStatusCode.Conflict, afterWin.Status);
            Assert.True(afterWin.GameOver);
            Assert.Equal("Player", afterWin.Winner);

            // A second winning attempt would previously create a duplicate GameResult.
            MoveResult again = await client.MoveAsync(gameId, 2, 5);
            Assert.Equal(HttpStatusCode.Conflict, again.Status);

            Assert.Equal(9, await _factory.WithDbAsync(db => db.GameMoves.CountAsync(m => m.GameId == gameId)));
            Assert.Equal(1, await _factory.WithDbAsync(db => db.GameResults.CountAsync(r => r.GameId == gameId)));
        }

        [Fact]
        public async Task SimultaneousMoves_OnTheSameGame_AreProcessedOneAtATime()
        {
            (GameClient client, int userId) = await SignedInPlayerAsync();
            int gameId = await _factory.SeedGameAsync(userId, "Hard", (7, 7, "X"), (6, 6, "O"));

            MoveResult[] results = await Task.WhenAll(
                Enumerable.Range(0, 6).Select(_ => client.MoveAsync(gameId, 8, 8)));

            Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.Status));

            var moves = await _factory.WithDbAsync(db => db.GameMoves.Where(m => m.GameId == gameId).ToListAsync());
            Assert.Single(moves, m => m.Row == 8 && m.Col == 8);
            Assert.Equal(4, moves.Count);
            Assert.Equal(moves.Count, moves.Select(m => m.MoveNumber).Distinct().Count());
        }

        [Fact]
        public async Task Replay_ShowsTheSavedMovesInOrder()
        {
            (GameClient client, int userId) = await SignedInPlayerAsync();
            int gameId = await _factory.SeedGameAsync(userId, "Easy", (7, 7, "X"), (7, 8, "O"), (8, 8, "X"));

            string html = await client.Http.GetStringAsync($"/Games/Replay/{gameId}");

            int first = html.IndexOf("\"row\":7,\"col\":7,\"symbol\":\"X\",\"moveNumber\":1", StringComparison.Ordinal);
            int second = html.IndexOf("\"row\":7,\"col\":8,\"symbol\":\"O\",\"moveNumber\":2", StringComparison.Ordinal);
            int third = html.IndexOf("\"row\":8,\"col\":8,\"symbol\":\"X\",\"moveNumber\":3", StringComparison.Ordinal);

            Assert.True(first >= 0 && second > first && third > second);
        }

        [Fact]
        public async Task HistoryAndStatistics_ShowOnlyThePlayersOwnGames()
        {
            (GameClient alice, int aliceId) = await SignedInPlayerAsync();
            (GameClient bob, int bobId) = await SignedInPlayerAsync();

            int aliceGame = await _factory.SeedGameAsync(aliceId, "Hard", (7, 7, "X"));
            int bobGame = await _factory.SeedGameAsync(bobId, "Easy", (7, 7, "X"));

            string history = await alice.Http.GetStringAsync("/Games/History");
            Assert.Contains($"/Games/Replay/{aliceGame}\"", history);
            Assert.DoesNotContain($"/Games/Replay/{bobGame}\"", history);

            string stats = await alice.Http.GetStringAsync("/Statistics");
            Assert.Matches(@"Total Games</h5>\s*<h2>1</h2>", stats);
            Assert.Matches(@"Total Moves</h5>\s*<h2>1</h2>", stats);
        }

        [Fact]
        public async Task GuestGames_AreVisibleToTheSameBrowserSession()
        {
            GameClient guest = _factory.CreateGameClient();
            MoveResult result = await guest.MoveAsync(null, 7, 7, "Medium");

            string history = await guest.Http.GetStringAsync("/Games/History");
            Assert.Contains($"/Games/Replay/{result.GameId}\"", history);

            HttpResponseMessage replay = await guest.Http.GetAsync($"/Games/Replay/{result.GameId}");
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        }
    }
}
