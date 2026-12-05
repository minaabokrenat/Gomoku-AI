document.addEventListener("DOMContentLoaded", function () {
    const cells = document.querySelectorAll(".cell");
    const status = document.getElementById("status");
    const resetButton = document.getElementById("resetBtn");
    const gameIdInput = document.getElementById("gameId");
    const difficultyInput = document.getElementById("difficulty");

    const tokenInput = document.querySelector('input[name="__RequestVerificationToken"]');
    const antiforgeryToken = tokenInput ? tokenInput.value : "";

    // The game is created on the server with the first move; its id is kept here.
    let gameId = gameIdInput ? parseInt(gameIdInput.value) || 0 : 0;
    const difficulty = difficultyInput ? difficultyInput.value : "Easy";

    let gameOver = false;
    let waitingForServer = false;
    let board = createEmptyBoard();

    cells.forEach(cell => {
        cell.addEventListener("click", async function () {
            if (waitingForServer) {
                return;
            }

            if (gameOver) {
                status.textContent = "Game is over. Please start a new game.";
                return;
            }

            const row = parseInt(cell.dataset.row);
            const col = parseInt(cell.dataset.col);

            if (board[row][col] !== "") {
                status.textContent = "This cell is already used. Choose another cell.";
                return;
            }

            await sendMoveToServer(row, col);
        });
    });

    resetButton.addEventListener("click", function () {
        window.location.href = `/Games/Board?difficulty=${encodeURIComponent(difficulty)}`;
    });

    async function sendMoveToServer(row, col) {
        waitingForServer = true;

        try {
            // Only the move is sent: the server keeps the authoritative board.
            const response = await fetch("/Moves/MakeMove", {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": antiforgeryToken
                },
                body: JSON.stringify({
                    gameId: gameId || null,
                    row: row,
                    col: col,
                    difficulty: difficulty
                })
            });

            let data = null;

            try {
                data = await response.json();
            } catch {
                data = null;
            }

            if (!data) {
                status.textContent = "Server error. Please try again.";
                return;
            }

            if (data.gameId) {
                gameId = data.gameId;
            }

            if (data.board) {
                board = data.board;
                renderBoard();
            }

            if (typeof data.gameOver === "boolean") {
                gameOver = data.gameOver;
            }

            status.textContent = data.message || (response.ok ? "" : "Server error. Please try again.");
        } catch {
            status.textContent = "Network error. Please try again.";
        } finally {
            waitingForServer = false;
        }
    }

    function renderBoard() {
        cells.forEach(cell => {
            const row = parseInt(cell.dataset.row);
            const col = parseInt(cell.dataset.col);
            const value = board[row][col];

            cell.textContent = value;
            cell.classList.remove("player");
            cell.classList.remove("ai");

            if (value === "X") {
                cell.classList.add("player");
            }

            if (value === "O") {
                cell.classList.add("ai");
            }
        });
    }

    function createEmptyBoard() {
        const newBoard = [];

        for (let row = 0; row < 15; row++) {
            newBoard[row] = [];

            for (let col = 0; col < 15; col++) {
                newBoard[row][col] = "";
            }
        }

        return newBoard;
    }
});