using System.ComponentModel.DataAnnotations;

namespace GomokuAIProject.Models
{
    public class Game
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User? User { get; set; }

        public DateTime StartedAt { get; set; } = DateTime.Now;
        public DateTime? FinishedAt { get; set; }

        public string Status { get; set; } = "Active";
   
        public string Winner { get; set; } = "None";

        public string Difficulty { get; set; } = "Easy";

        public ICollection<GameMove> Moves { get; set; } = new List<GameMove>();

        public GameResult? GameResult { get; set; }
    }
}