namespace GomokuAIProject.Models
{
    public class PlayerStats
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User? User { get; set; }

        public int Wins { get; set; }
        public int Losses { get; set; }
        public int Draws { get; set; }
        public int TotalGames { get; set; }
    }
}