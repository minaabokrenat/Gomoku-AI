document.addEventListener("DOMContentLoaded", function () {
    const cells = document.querySelectorAll(".cell");
    const status = document.getElementById("replayStatus");

    const previousMoveButton = document.getElementById("previousMoveBtn");
    const nextMoveButton = document.getElementById("nextMoveBtn");
    const restartReplayButton = document.getElementById("restartReplayBtn");
    const showFullGameButton = document.getElementById("showFullGameBtn");

    let currentMoveIndex = 0;

    renderReplay();

    nextMoveButton.addEventListener("click", function () {
        if (currentMoveIndex < replayMoves.length) {
            currentMoveIndex++;
            renderReplay();
        }
    });

    previousMoveButton.addEventListener("click", function () {
        if (currentMoveIndex > 0) {
            currentMoveIndex--;
            renderReplay();
        }
    });

    restartReplayButton.addEventListener("click", function () {
        currentMoveIndex = 0;
        renderReplay();
    });

    showFullGameButton.addEventListener("click", function () {
        currentMoveIndex = replayMoves.length;
        renderReplay();
    });

    function renderReplay() {
        clearBoard();

        for (let i = 0; i < currentMoveIndex; i++) {
            const move = replayMoves[i];
            const cell = document.querySelector(
                `[data-row="${move.row}"][data-col="${move.col}"]`
            );

            if (cell) {
                cell.textContent = move.symbol;

                if (move.symbol === "X") {
                    cell.classList.add("player");
                }

                if (move.symbol === "O") {
                    cell.classList.add("ai");
                }
            }
        }

        updateStatus();
    }

    function clearBoard() {
        cells.forEach(cell => {
            cell.textContent = "";
            cell.classList.remove("player");
            cell.classList.remove("ai");
        });
    }

    function updateStatus() {
        if (replayMoves.length === 0) {
            status.textContent = "No moves were saved for this game.";
            return;
        }

        if (currentMoveIndex === 0) {
            status.textContent = "Replay is at the beginning. Click Next Move.";
            return;
        }

        if (currentMoveIndex === replayMoves.length) {
            status.textContent = "Replay finished. Full game is displayed.";
            return;
        }

        const lastMove = replayMoves[currentMoveIndex - 1];

        status.textContent =
            `Move ${lastMove.moveNumber}: ${lastMove.symbol} at row ${lastMove.row}, column ${lastMove.col}`;
    }
});