namespace GomokuAIProject.Services
{
    public class WinCheckerService
    {
        private const int BoardSize = 15;

        public bool HasWinner(string[][] board, string symbol)
        {
            for (int row = 0; row < BoardSize; row++)
            {
                for (int col = 0; col < BoardSize; col++)
                {
                    if (board[row][col] == symbol)
                    {
                        if (
                            CheckDirection(board, row, col, 0, 1, symbol) ||
                            CheckDirection(board, row, col, 1, 0, symbol) ||
                            CheckDirection(board, row, col, 1, 1, symbol) ||
                            CheckDirection(board, row, col, 1, -1, symbol)
                        )
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private bool CheckDirection(string[][] board, int row, int col, int rowDirection, int colDirection, string symbol)
        {
            for (int i = 0; i < 5; i++)
            {
                int currentRow = row + i * rowDirection;
                int currentCol = col + i * colDirection;

                if (
                    currentRow < 0 ||
                    currentRow >= BoardSize ||
                    currentCol < 0 ||
                    currentCol >= BoardSize
                )
                {
                    return false;
                }

                if (board[currentRow][currentCol] != symbol)
                {
                    return false;
                }
            }

            return true;
        }
    }
}