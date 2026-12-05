namespace GomokuAIProject.Models
{
    public class GameMove
    {
        public int Id { get; set; }

        public int GameId { get; set; }
        public Game? Game { get; set; }

        public int Row { get; set; }
        public int Col { get; set; }

        public string Symbol { get; set; } = string.Empty;

        public int MoveNumber { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}