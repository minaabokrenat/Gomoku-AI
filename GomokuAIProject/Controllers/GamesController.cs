using GomokuAIProject.Services;
using Microsoft.AspNetCore.Mvc;

namespace GomokuAIProject.Controllers
{
    public class GamesController : Controller
    {
        private readonly GameService _gameService;

        public GamesController(GameService gameService)
        {
            _gameService = gameService;
        }

        public IActionResult Board(string difficulty = "Easy")
        {
            // No database record is created here: the game is saved with the first move.
            ViewBag.Difficulty = GameService.NormalizeDifficulty(difficulty) ?? "Easy";
            ViewBag.PlayerName = User.Identity?.IsAuthenticated == true
                ? User.Identity.Name
                : "Demo Player";

            return View();
        }

        public async Task<IActionResult> History()
        {
            var games = await _gameService.GetGameHistoryAsync(HttpContext.GetPlayerIdentity());

            return View(games);
        }

        public async Task<IActionResult> Replay(int id)
        {
            var game = await _gameService.GetGameReplayAsync(id, HttpContext.GetPlayerIdentity());

            if (game == null)
            {
                return NotFound();
            }

            return View(game);
        }
    }
}
