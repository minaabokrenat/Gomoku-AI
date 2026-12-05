using GomokuAIProject.Models;
using GomokuAIProject.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GomokuAIProject.Controllers
{
    public class StatisticsController : Controller
    {
        private readonly GameService _gameService;

        public StatisticsController(GameService gameService)
        {
            _gameService = gameService;
        }

        public async Task<IActionResult> Index()
        {
            // Statistics cover only the current player's own games.
            IQueryable<Game> games = _gameService.QueryOwnedGames(HttpContext.GetPlayerIdentity());

            int totalGames = await games.CountAsync();
            int playerWins = await games.CountAsync(g => g.Winner == "Player");
            int aiWins = await games.CountAsync(g => g.Winner == "AI");
            int draws = await games.CountAsync(g => g.Winner == "Draw");
            int activeGames = await games.CountAsync(g => g.Status == "Active");
            int totalMoves = await games.SelectMany(g => g.Moves).CountAsync();

            double playerWinRate = 0;

            int finishedGames = playerWins + aiWins + draws;

            if (finishedGames > 0)
            {
                playerWinRate = (double)playerWins / finishedGames * 100;
            }

            List<Game> lastGames = await games
                .Include(g => g.Moves)
                .OrderByDescending(g => g.StartedAt)
                .Take(5)
                .ToListAsync();

            ViewBag.TotalGames = totalGames;
            ViewBag.PlayerWins = playerWins;
            ViewBag.AIWins = aiWins;
            ViewBag.Draws = draws;
            ViewBag.ActiveGames = activeGames;
            ViewBag.TotalMoves = totalMoves;
            ViewBag.PlayerWinRate = playerWinRate;

            return View(lastGames);
        }
    }
}
