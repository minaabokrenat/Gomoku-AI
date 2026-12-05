namespace GomokuAIProject.Tests.Unit
{
    internal static class BoardBuilder
    {
        public const int Size = 15;

        public static string[][] Empty()
        {
            return Enumerable.Range(0, Size).Select(_ => Enumerable.Repeat("", Size).ToArray()).ToArray();
        }

        public static string[][] With(params (int Row, int Col, string Symbol)[] stones)
        {
            string[][] board = Empty();

            foreach (var (row, col, symbol) in stones)
            {
                board[row][col] = symbol;
            }

            return board;
        }

        public static string[][] Copy(string[][] board)
        {
            return board.Select(row => row.ToArray()).ToArray();
        }

        public static bool SameAs(string[][] a, string[][] b)
        {
            return a.Zip(b).All(pair => pair.First.SequenceEqual(pair.Second));
        }
    }
}
