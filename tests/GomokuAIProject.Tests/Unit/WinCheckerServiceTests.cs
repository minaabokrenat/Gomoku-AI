using GomokuAIProject.Services;

namespace GomokuAIProject.Tests.Unit
{
    public class WinCheckerServiceTests
    {
        private readonly WinCheckerService _checker = new();

        [Theory]
        [InlineData(7, 3, 0, 1)]    // horizontal
        [InlineData(2, 9, 1, 0)]    // vertical
        [InlineData(4, 4, 1, 1)]    // diagonal \
        [InlineData(3, 11, 1, -1)]  // diagonal /
        [InlineData(0, 10, 0, 1)]   // touching the right edge
        [InlineData(10, 0, 1, 0)]   // touching the bottom edge
        [InlineData(10, 4, 1, -1)]  // ending in the bottom-left corner
        public void FiveInARow_InAnyDirection_IsAWin(int row, int col, int dRow, int dCol)
        {
            string[][] board = BoardBuilder.Empty();

            for (int i = 0; i < 5; i++)
            {
                board[row + i * dRow][col + i * dCol] = "X";
            }

            Assert.True(_checker.HasWinner(board, "X"));
            Assert.False(_checker.HasWinner(board, "O"));
        }

        [Fact]
        public void FourInARow_IsNotAWin()
        {
            string[][] board = BoardBuilder.With((7, 3, "X"), (7, 4, "X"), (7, 5, "X"), (7, 6, "X"));

            Assert.False(_checker.HasWinner(board, "X"));
        }

        [Fact]
        public void FiveSymbols_InterruptedByOpponent_IsNotAWin()
        {
            string[][] board = BoardBuilder.With(
                (7, 2, "X"), (7, 3, "X"), (7, 4, "O"), (7, 5, "X"), (7, 6, "X"), (7, 7, "X"));

            Assert.False(_checker.HasWinner(board, "X"));
        }

        [Fact]
        public void LineDoesNotWrapAroundTheBoardEdge()
        {
            // Three stones at the end of row 7 and two at the start of row 8 are not connected.
            string[][] board = BoardBuilder.With(
                (7, 12, "O"), (7, 13, "O"), (7, 14, "O"), (8, 0, "O"), (8, 1, "O"));

            Assert.False(_checker.HasWinner(board, "O"));
        }

        [Fact]
        public void EmptyBoard_HasNoWinner()
        {
            Assert.False(_checker.HasWinner(BoardBuilder.Empty(), "X"));
        }
    }
}
