namespace GomokuAIProject.Models
{
    public class AISettings
    {
        public int Id { get; set; }

        public string Difficulty { get; set; } = string.Empty;

        public int SearchDepth { get; set; }

        public string Description { get; set; } = string.Empty;
    }
}