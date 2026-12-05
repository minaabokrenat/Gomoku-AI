using GomokuAIProject.Services;

namespace GomokuAIProject.Tests.Unit
{
    public class AIServiceTests
    {
        private readonly AIService _ai = new();
        private readonly WinCheckerService _checker = new();

        public static TheoryData<string> AllDifficulties => new() { "Easy", "Medium", "Hard" };

        public static TheoryData<string> TacticalDifficulties => new() { "Medium", "Hard" };

        [Theory]
        [MemberData(nameof(AllDifficulties))]
        public void EmptyBoard_AiPlaysTheCenter(string difficulty)
        {
            Assert.Equal((7, 7), _ai.GetMove(BoardBuilder.Empty(), difficulty));
        }

        [Theory]
        [MemberData(nameof(TacticalDifficulties))]
        public void AiCompletesItsOwnFiveInARow(string difficulty)
        {
            string[][] board = BoardBuilder.With(
                (3, 10, "O"), (4, 10, "O"), (5, 10, "O"), (6, 10, "O"),
                (0, 0, "X"), (0, 2, "X"), (14, 14, "X"), (12, 2, "X"));

            var move = _ai.GetMove(board, difficulty);

            Assert.NotNull(move);
            board[move.Value.Row][move.Value.Col] = "O";
            Assert.True(_checker.HasWinner(board, "O"));
        }

        [Theory]
        [MemberData(nameof(TacticalDifficulties))]
        public void AiBlocksThePlayersWinningMove(string difficulty)
        {
            // X threatens to complete five at (7, 7); the other end (7, 2) is already blocked.
            string[][] board = BoardBuilder.With(
                (7, 2, "O"), (7, 3, "X"), (7, 4, "X"), (7, 5, "X"), (7, 6, "X"),
                (0, 14, "O"), (14, 0, "O"));

            Assert.Equal((7, 7), _ai.GetMove(board, difficulty));
        }

        [Theory]
        [MemberData(nameof(TacticalDifficulties))]
        public void AiPrefersWinningOverBlocking(string difficulty)
        {
            string[][] board = BoardBuilder.With(
                (2, 2, "O"), (2, 3, "O"), (2, 4, "O"), (2, 5, "O"),
                (9, 2, "X"), (9, 3, "X"), (9, 4, "X"), (9, 5, "X"));

            var move = _ai.GetMove(board, difficulty);

            Assert.NotNull(move);
            Assert.Equal(2, move.Value.Row);
            Assert.Contains(move.Value.Col, new[] { 1, 6 });
        }

        [Fact]
        public void HardAi_BlocksAnOpenThreeBeforeItBecomesAnOpenFour()
        {
            string[][] board = BoardBuilder.With(
                (7, 5, "X"), (7, 6, "X"), (7, 7, "X"),
                (6, 6, "O"), (8, 8, "O"));

            var move = _ai.GetMove(board, "Hard");

            Assert.NotNull(move);
            Assert.Contains(move.Value, new[] { (7, 4), (7, 8), (7, 3), (7, 9) });
        }

        [Fact]
        public void EasyAi_PlaysWithinTwoCellsOfExistingStones()
        {
            for (int i = 0; i < 200; i++)
            {
                string[][] board = BoardBuilder.With((7, 7, "X"));

                var move = _ai.GetMove(board, "Easy");

                Assert.NotNull(move);
                Assert.InRange(Math.Abs(move.Value.Row - 7), 0, 2);
                Assert.InRange(Math.Abs(move.Value.Col - 7), 0, 2);
                Assert.NotEqual((7, 7), move.Value);
            }
        }

        [Theory]
        [MemberData(nameof(AllDifficulties))]
        public void AiAlwaysChoosesAnEmptyCell_AndDoesNotChangeTheBoard(string difficulty)
        {
            var random = new Random(12345);

            for (int game = 0; game < 40; game++)
            {
                string[][] board = BoardBuilder.Empty();
                int stones = random.Next(1, 120);

                for (int i = 0; i < stones; i++)
                {
                    board[random.Next(15)][random.Next(15)] = i % 2 == 0 ? "X" : "O";
                }

                string[][] before = BoardBuilder.Copy(board);

                var move = _ai.GetMove(board, difficulty);

                Assert.NotNull(move);
                Assert.Equal("", before[move.Value.Row][move.Value.Col]);
                Assert.True(BoardBuilder.SameAs(before, board), "GetMove must leave the board unchanged.");
            }
        }
    }
}
