namespace GomokuAIProject.Models
{
    public class GameResult
    {
        public int Id { get; set; }

        public int GameId { get; set; }
        public Game? Game { get; set; }

        public string Winner { get; set; } = string.Empty;

        public int TotalMoves { get; set; }

        public DateTime FinishedAt { get; set; } = DateTime.Now;
    }
}