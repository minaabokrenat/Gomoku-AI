using GomokuAIProject.Models;
using GomokuAIProject.Services;
using Microsoft.AspNetCore.Mvc;

namespace GomokuAIProject.Controllers
{
    public class MovesController : Controller
    {
        private const int BoardSize = GameService.BoardSize;

        // Moves for the same game are processed one at a time, so two quick clicks cannot
        // both be accepted. Lock striping keeps memory bounded (single server instance).
        private static readonly SemaphoreSlim[] GameLocks =
            Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

        private readonly AIService _aiService;
        private readonly WinCheckerService _winCheckerService;
        private readonly GameService _gameService;

        public MovesController(
            AIService aiService,
            WinCheckerService winCheckerService,
            GameService gameService)
        {
            _aiService = aiService;
            _winCheckerService = winCheckerService;
            _gameService = gameService;
        }

        [HttpPost]
        public async Task<IActionResult> MakeMove([FromBody] MoveRequest? request)
        {
            if (request == null || !ModelState.IsValid)
            {
                return BadRequest(new { message = "Invalid request." });
            }

            if (request.Row < 0 || request.Row >= BoardSize || request.Col < 0 || request.Col >= BoardSize)
            {
                return BadRequest(new { message = "Invalid cell position." });
            }

            PlayerIdentity player = HttpContext.GetPlayerIdentity();
            Game? game;

            if (request.GameId is null or 0)
            {
                // The game record is created with the player's first move, so opening
                // the board page or pressing "New Game" does not leave empty games behind.
                string? difficulty = GameService.NormalizeDifficulty(request.Difficulty);

                if (difficulty == null)
                {
                    return BadRequest(new { message = "Invalid difficulty." });
                }

                game = await _gameService.CreateGameAsync(difficulty, player.UserId);

                if (game.UserId != player.UserId)
                {
                    HttpContext.AddGuestGameId(game.Id);
                }
            }
            else
            {
                game = await _gameService.GetOwnedGameAsync(request.GameId.Value, player);

                if (game == null)
                {
                    return NotFound(new { message = "Game not found." });
                }
            }

            SemaphoreSlim gameLock = GameLocks[game.Id % GameLocks.Length];
            await gameLock.WaitAsync();

            try
            {
                return await PlayTurnAsync(game.Id, request.Row, request.Col);
            }
            finally
            {
                gameLock.Release();
            }
        }

        private async Task<IActionResult> PlayTurnAsync(int gameId, int row, int col)
        {
            // Re-read the game inside the lock so the status is current.
            Game? game = await _gameService.GetOwnedGameAsync(gameId, HttpContext.GetPlayerIdentity());

            if (game == null)
            {
                return NotFound(new { message = "Game not found." });
            }

            // The server is the source of truth: the board is rebuilt from the saved moves.
            string[][] board = await _gameService.GetBoardAsync(game.Id);

            if (game.Status != GameService.ActiveStatus)
            {
                return Conflict(new
                {
                    gameId = game.Id,
                    board,
                    gameOver = true,
                    winner = game.Winner,
                    message = "This game is already over. Please start a new game."
                });
            }

            if (!string.IsNullOrWhiteSpace(board[row][col]))
            {
                return Json(new
                {
                    gameId = game.Id,
                    board,
                    gameOver = false,
                    winner = "None",
                    message = "This cell is already used."
                });
            }

            board[row][col] = "X";
            await _gameService.SaveMoveAsync(game.Id, row, col, "X");

            int totalMovesAfterPlayer = CountMoves(board);

            if (_winCheckerService.HasWinner(board, "X"))
            {
                await _gameService.FinishGameAsync(game.Id, "Player", totalMovesAfterPlayer);

                return Json(new
                {
                    gameId = game.Id,
                    board,
                    gameOver = true,
                    winner = "Player",
                    message = "Player wins!"
                });
            }

            if (IsBoardFull(board))
            {
                await _gameService.FinishGameAsync(game.Id, "Draw", totalMovesAfterPlayer);

                return Json(new
                {
                    gameId = game.Id,
                    board,
                    gameOver = true,
                    winner = "Draw",
                    message = "Draw!"
                });
            }

            var aiMove = _aiService.GetMove(board, game.Difficulty);

            if (aiMove == null || !string.IsNullOrWhiteSpace(board[aiMove.Value.Row][aiMove.Value.Col]))
            {
                await _gameService.FinishGameAsync(game.Id, "Draw", totalMovesAfterPlayer);

                return Json(new
                {
                    gameId = game.Id,
                    board,
                    gameOver = true,
                    winner = "Draw",
                    message = "Draw!"
                });
            }

            board[aiMove.Value.Row][aiMove.Value.Col] = "O";
            await _gameService.SaveMoveAsync(game.Id, aiMove.Value.Row, aiMove.Value.Col, "O");

            int totalMovesAfterAI = CountMoves(board);

            if (_winCheckerService.HasWinner(board, "O"))
            {
                await _gameService.FinishGameAsync(game.Id, "AI", totalMovesAfterAI);

                return Json(new
                {
                    gameId = game.Id,
                    board,
                    gameOver = true,
                    winner = "AI",
                    message = $"AI placed O at row {aiMove.Value.Row}, column {aiMove.Value.Col}. AI wins!"
                });
            }

            if (IsBoardFull(board))
            {
                await _gameService.FinishGameAsync(game.Id, "Draw", totalMovesAfterAI);

                return Json(new
                {
                    gameId = game.Id,
                    board,
                    gameOver = true,
                    winner = "Draw",
                    message = "Draw!"
                });
            }

            return Json(new
            {
                gameId = game.Id,
                board,
                gameOver = false,
                winner = "None",
                message = $"AI placed O at row {aiMove.Value.Row}, column {aiMove.Value.Col}. Your turn."
            });
        }

        private bool IsBoardFull(string[][] board)
        {
            for (int row = 0; row < BoardSize; row++)
            {
                for (int col = 0; col < BoardSize; col++)
                {
                    if (string.IsNullOrWhiteSpace(board[row][col]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private int CountMoves(string[][] board)
        {
            int count = 0;

            for (int row = 0; row < BoardSize; row++)
            {
                for (int col = 0; col < BoardSize; col++)
                {
                    if (!string.IsNullOrWhiteSpace(board[row][col]))
                    {
                        count++;
                    }
                }
            }

            return count;
        }
    }

    /// <summary>
    /// A player's move. The board is not part of the request: the server rebuilds it
    /// from the moves saved in the database.
    /// </summary>
    public class MoveRequest
    {
        /// <summary>Existing game id, or null/0 to start a new game with this move.</summary>
        public int? GameId { get; set; }

        public int Row { get; set; }

        public int Col { get; set; }

        /// <summary>Only used when a new game is started.</summary>
        public string? Difficulty { get; set; }
    }
}
