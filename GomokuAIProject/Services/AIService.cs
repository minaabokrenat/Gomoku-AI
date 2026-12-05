using System;
using System.Collections.Generic;
using System.Linq;

namespace GomokuAIProject.Services
{
    public class AIService
    {
        private const int BoardSize = 15;
        private const string PlayerSymbol = "X";
        private const string AISymbol = "O";

        public (int Row, int Col)? GetMove(string[][] board, string difficulty)
        {
            if (IsBoardEmpty(board))
            {
                return (BoardSize / 2, BoardSize / 2);
            }

            difficulty = difficulty?.Trim() ?? "Easy";

            if (difficulty.Equals("Easy", StringComparison.OrdinalIgnoreCase))
            {
                return GetRandomMoveNearPlayedCells(board) ?? GetRandomMove(board);
            }

            if (difficulty.Equals("Medium", StringComparison.OrdinalIgnoreCase))
            {
                return GetMediumMove(board);
            }

            return GetHardMove(board);
        }

        public (int Row, int Col)? GetRandomMove(string[][] board)
        {
            var emptyCells = new List<(int Row, int Col)>();

            for (int row = 0; row < BoardSize; row++)
            {
                for (int col = 0; col < BoardSize; col++)
                {
                    if (string.IsNullOrWhiteSpace(board[row][col]))
                    {
                        emptyCells.Add((row, col));
                    }
                }
            }

            if (emptyCells.Count == 0)
            {
                return null;
            }

            int index = Random.Shared.Next(emptyCells.Count);
            return emptyCells[index];
        }

        private (int Row, int Col)? GetMediumMove(string[][] board)
        {
            var winningMove = FindWinningMove(board, AISymbol);
            if (winningMove != null)
            {
                return winningMove;
            }

            var blockingMove = FindWinningMove(board, PlayerSymbol);
            if (blockingMove != null)
            {
                return blockingMove;
            }

            return GetRandomMoveNearPlayedCells(board) ?? GetRandomMove(board);
        }
        private (int Row, int Col)? GetHardMove(string[][] board)
        {
            var winningMove = FindWinningMove(board, AISymbol);
            if (winningMove != null)
            {
                return winningMove;
            }

            var blockingMove = FindWinningMove(board, PlayerSymbol);
            if (blockingMove != null)
            {
                return blockingMove;
            }

            int bestScore = int.MinValue;
            (int Row, int Col)? bestMove = null;

            foreach (var move in GetCandidateMoves(board))
            {
                int row = move.Row;
                int col = move.Col;

                board[row][col] = AISymbol;

                int aiAttackScore = EvaluateMove(board, row, col, AISymbol) * 4;
                int aiBoardScore = EvaluateBoard(board, AISymbol) * 2;
                int playerBoardScore = EvaluateBoard(board, PlayerSymbol) * 3;

                var playerNextWinningMove = FindWinningMove(board, PlayerSymbol);
                int dangerPenalty = playerNextWinningMove != null ? 250000 : 0;

                int bestPlayerReplyScore = GetBestReplyScore(board, PlayerSymbol);

                int totalScore =
                    aiAttackScore +
                    aiBoardScore -
                    playerBoardScore -
                    dangerPenalty -
                    (bestPlayerReplyScore * 2) +
                    CenterBonus(row, col);

                board[row][col] = "";

                if (totalScore > bestScore)
                {
                    bestScore = totalScore;
                    bestMove = move;
                }
            }

            return bestMove ?? GetMediumMove(board);
        }

        private (int Row, int Col)? GetBestMoveByScore(string[][] board, int attackWeight, int defenseWeight)
        {
            int bestScore = int.MinValue;
            (int Row, int Col)? bestMove = null;

            foreach (var move in GetCandidateMoves(board))
            {
                int score =
                    EvaluateMove(board, move.Row, move.Col, AISymbol) * attackWeight +
                    EvaluateMove(board, move.Row, move.Col, PlayerSymbol) * defenseWeight +
                    CenterBonus(move.Row, move.Col);

                if (score > bestScore)
                {
                    bestScore = score;
                    bestMove = move;
                }
            }

            return bestMove ?? GetRandomMove(board);
        }

        private (int Row, int Col)? FindWinningMove(string[][] board, string symbol)
        {
            foreach (var move in GetCandidateMoves(board))
            {
                board[move.Row][move.Col] = symbol;

                bool wins = HasFiveInRow(board, symbol);

                board[move.Row][move.Col] = "";

                if (wins)
                {
                    return move;
                }
            }

            return null;
        }

        private int GetBestReplyScore(string[][] board, string symbol)
        {
            int bestScore = 0;

            foreach (var move in GetCandidateMoves(board))
            {
                int score = EvaluateMove(board, move.Row, move.Col, symbol);

                if (score > bestScore)
                {
                    bestScore = score;
                }
            }

            return bestScore;
        }

        private int EvaluateBoard(string[][] board, string symbol)
        {
            int score = 0;

            foreach (var move in GetCandidateMoves(board))
            {
                score += EvaluateMove(board, move.Row, move.Col, symbol);
            }

            return score;
        }

        private int EvaluateMove(string[][] board, int row, int col, string symbol)
        {
            int totalScore = 0;

            totalScore += EvaluateDirection(board, row, col, 0, 1, symbol);   // Horizontal
            totalScore += EvaluateDirection(board, row, col, 1, 0, symbol);   // Vertical
            totalScore += EvaluateDirection(board, row, col, 1, 1, symbol);   // Diagonal \
            totalScore += EvaluateDirection(board, row, col, 1, -1, symbol);  // Diagonal /

            return totalScore;
        }

        private int EvaluateDirection(string[][] board, int row, int col, int rowDirection, int colDirection, string symbol)
        {
            int count = 1;
            int openEnds = 0;

            count += CountSymbols(board, row, col, rowDirection, colDirection, symbol);
            count += CountSymbols(board, row, col, -rowDirection, -colDirection, symbol);

            if (IsOpenEnd(board, row, col, rowDirection, colDirection, symbol))
            {
                openEnds++;
            }

            if (IsOpenEnd(board, row, col, -rowDirection, -colDirection, symbol))
            {
                openEnds++;
            }

            if (count >= 5)
            {
                return 500000;
            }

            if (count == 4 && openEnds == 2)
            {
                return 100000;
            }

            if (count == 4 && openEnds == 1)
            {
                return 50000;
            }

            if (count == 3 && openEnds == 2)
            {
                return 15000;
            }

            if (count == 3 && openEnds == 1)
            {
                return 3000;
            }

            if (count == 2 && openEnds == 2)
            {
                return 800;
            }

            if (count == 2 && openEnds == 1)
            {
                return 200;
            }

            return 20;
        }

        private int CountSymbols(string[][] board, int row, int col, int rowDirection, int colDirection, string symbol)
        {
            int count = 0;

            int currentRow = row + rowDirection;
            int currentCol = col + colDirection;

            while (
                currentRow >= 0 &&
                currentRow < BoardSize &&
                currentCol >= 0 &&
                currentCol < BoardSize &&
                board[currentRow][currentCol] == symbol
            )
            {
                count++;
                currentRow += rowDirection;
                currentCol += colDirection;
            }

            return count;
        }

        private bool IsOpenEnd(string[][] board, int row, int col, int rowDirection, int colDirection, string symbol)
        {
            int currentRow = row + rowDirection;
            int currentCol = col + colDirection;

            while (
                currentRow >= 0 &&
                currentRow < BoardSize &&
                currentCol >= 0 &&
                currentCol < BoardSize &&
                board[currentRow][currentCol] == symbol
            )
            {
                currentRow += rowDirection;
                currentCol += colDirection;
            }

            if (
                currentRow < 0 ||
                currentRow >= BoardSize ||
                currentCol < 0 ||
                currentCol >= BoardSize
            )
            {
                return false;
            }

            return string.IsNullOrWhiteSpace(board[currentRow][currentCol]);
        }

        private List<(int Row, int Col)> GetCandidateMoves(string[][] board)
        {
            var candidates = new HashSet<(int Row, int Col)>();

            for (int row = 0; row < BoardSize; row++)
            {
                for (int col = 0; col < BoardSize; col++)
                {
                    if (!string.IsNullOrWhiteSpace(board[row][col]))
                    {
                        for (int rowOffset = -2; rowOffset <= 2; rowOffset++)
                        {
                            for (int colOffset = -2; colOffset <= 2; colOffset++)
                            {
                                int newRow = row + rowOffset;
                                int newCol = col + colOffset;

                                if (
                                    newRow >= 0 &&
                                    newRow < BoardSize &&
                                    newCol >= 0 &&
                                    newCol < BoardSize &&
                                    string.IsNullOrWhiteSpace(board[newRow][newCol])
                                )
                                {
                                    candidates.Add((newRow, newCol));
                                }
                            }
                        }
                    }
                }
            }

            if (candidates.Count == 0)
            {
                candidates.Add((BoardSize / 2, BoardSize / 2));
            }

            return candidates.ToList();
        }

        private (int Row, int Col)? GetRandomMoveNearPlayedCells(string[][] board)
        {
            var candidates = GetCandidateMoves(board);

            if (candidates.Count == 0)
            {
                return null;
            }

            int index = Random.Shared.Next(candidates.Count);
            return candidates[index];
        }

        private bool IsBoardEmpty(string[][] board)
        {
            for (int row = 0; row < BoardSize; row++)
            {
                for (int col = 0; col < BoardSize; col++)
                {
                    if (!string.IsNullOrWhiteSpace(board[row][col]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private int CenterBonus(int row, int col)
        {
            int center = BoardSize / 2;
            int distanceFromCenter = Math.Abs(row - center) + Math.Abs(col - center);

            return Math.Max(0, 20 - distanceFromCenter);
        }

        private bool HasFiveInRow(string[][] board, string symbol)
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