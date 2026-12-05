using GomokuAIProject.Data;
using GomokuAIProject.Models;
using Microsoft.EntityFrameworkCore;

namespace GomokuAIProject.Services
{
    public class GameService
    {
        public const int BoardSize = 15;

        public const string DemoEmail = "demo@gomoku.local";

        public const string ActiveStatus = "Active";

        private static readonly string[] Difficulties = { "Easy", "Medium", "Hard" };

        private readonly AppDbContext _context;

        public GameService(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Returns the canonical difficulty name ("Easy", "Medium" or "Hard"),
        /// or null when the value is not a supported difficulty.
        /// </summary>
        public static string? NormalizeDifficulty(string? difficulty)
        {
            string value = difficulty?.Trim() ?? string.Empty;

            return Difficulties.FirstOrDefault(d => d.Equals(value, StringComparison.OrdinalIgnoreCase));
        }

        public async Task<User> GetOrCreateDemoUserAsync()
        {
            User? user = await _context.Users
                .FirstOrDefaultAsync(u => u.Email == DemoEmail);

            if (user != null)
            {
                return user;
            }

            user = new User
            {
                FullName = "Demo Player",
                Email = DemoEmail,
                // Not a valid password hash, so nobody can sign in as the demo player.
                PasswordHash = "DemoPasswordHash",
                CreatedAt = DateTime.Now
            };

            _context.Users.Add(user);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Another request created the demo player at the same moment.
                _context.Entry(user).State = EntityState.Detached;

                return await _context.Users.FirstAsync(u => u.Email == DemoEmail);
            }

            return user;
        }

        public async Task<Game> CreateGameAsync(string difficulty, int? userId = null)
        {
            User user;

            if (userId.HasValue)
            {
                User? existingUser = await _context.Users.FindAsync(userId.Value);

                if (existingUser != null)
                {
                    user = existingUser;
                }
                else
                {
                    user = await GetOrCreateDemoUserAsync();
                }
            }
            else
            {
                user = await GetOrCreateDemoUserAsync();
            }

            Game game = new Game
            {
                UserId = user.Id,
                Difficulty = difficulty,
                Status = ActiveStatus,
                Winner = "None",
                StartedAt = DateTime.Now
            };

            _context.Games.Add(game);
            await _context.SaveChangesAsync();

            return game;
        }

        /// <summary>
        /// Games the player may see: the signed-in user's games plus the games
        /// this browser session started as a guest.
        /// </summary>
        public IQueryable<Game> QueryOwnedGames(PlayerIdentity player)
        {
            int? userId = player.UserId;
            List<int> guestGameIds = player.GuestGameIds.ToList();

            return _context.Games.Where(g =>
                (userId != null && g.UserId == userId) || guestGameIds.Contains(g.Id));
        }

        public Task<Game?> GetOwnedGameAsync(int gameId, PlayerIdentity player)
        {
            return QueryOwnedGames(player).FirstOrDefaultAsync(g => g.Id == gameId);
        }

        /// <summary>Rebuilds the board from the moves stored in the database.</summary>
        public async Task<string[][]> GetBoardAsync(int gameId)
        {
            string[][] board = CreateEmptyBoard();

            var moves = await _context.GameMoves
                .Where(m => m.GameId == gameId)
                .Select(m => new { m.Row, m.Col, m.Symbol })
                .ToListAsync();

            foreach (var move in moves)
            {
                if (move.Row >= 0 && move.Row < BoardSize && move.Col >= 0 && move.Col < BoardSize)
                {
                    board[move.Row][move.Col] = move.Symbol;
                }
            }

            return board;
        }

        public static string[][] CreateEmptyBoard()
        {
            string[][] board = new string[BoardSize][];

            for (int row = 0; row < BoardSize; row++)
            {
                board[row] = Enumerable.Repeat(string.Empty, BoardSize).ToArray();
            }

            return board;
        }

        public async Task<int> GetNextMoveNumberAsync(int gameId)
        {
            int movesCount = await _context.GameMoves
                .CountAsync(m => m.GameId == gameId);

            return movesCount + 1;
        }

        public async Task SaveMoveAsync(int gameId, int row, int col, string symbol)
        {
            int moveNumber = await GetNextMoveNumberAsync(gameId);

            GameMove move = new GameMove
            {
                GameId = gameId,
                Row = row,
                Col = col,
                Symbol = symbol,
                MoveNumber = moveNumber,
                CreatedAt = DateTime.Now
            };

            _context.GameMoves.Add(move);
            await _context.SaveChangesAsync();
        }

        public async Task FinishGameAsync(int gameId, string winner, int totalMoves)
        {
            Game? game = await _context.Games.FindAsync(gameId);

            if (game == null || game.Status != ActiveStatus)
            {
                return;
            }

            game.Status = winner == "Draw" ? "Draw" : "Finished";
            game.Winner = winner;
            game.FinishedAt = DateTime.Now;

            bool hasResult = await _context.GameResults.AnyAsync(r => r.GameId == gameId);

            if (!hasResult)
            {
                GameResult result = new GameResult
                {
                    GameId = gameId,
                    Winner = winner,
                    TotalMoves = totalMoves,
                    FinishedAt = DateTime.Now
                };

                _context.GameResults.Add(result);
            }

            await _context.SaveChangesAsync();
        }

        public async Task<Game?> GetGameReplayAsync(int gameId, PlayerIdentity player)
        {
            Game? game = await QueryOwnedGames(player)
                .Include(g => g.Moves)
                .FirstOrDefaultAsync(g => g.Id == gameId);

            if (game == null)
            {
                return null;
            }

            game.Moves = game.Moves
                .OrderBy(m => m.MoveNumber)
                .ToList();

            return game;
        }

        public async Task<List<Game>> GetGameHistoryAsync(PlayerIdentity player)
        {
            return await QueryOwnedGames(player)
                .Include(g => g.Moves)
                .OrderByDescending(g => g.StartedAt)
                .ToListAsync();
        }
    }
}
