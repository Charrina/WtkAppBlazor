window.ergebnisseNavigation = window.ergebnisseNavigation || {
    handleKey: function (event) {
        if (!event || !event.target) {
            return;
        }

        var target = event.target;
        var scope = target.dataset.navScope;
        if (!scope) {
            return;
        }

        var row = parseInt(target.dataset.navRow, 10);
        var col = parseInt(target.dataset.navCol, 10);
        if (Number.isNaN(row) || Number.isNaN(col)) {
            return;
        }

        var isEnter = event.key === "Enter";
        var isNumpadAdd = event.code === "NumpadAdd";
        var isTabRight = event.key === "Tab" && !event.shiftKey;
        var isNumpadSubtract = event.code === "NumpadSubtract";
        var isTabLeft = event.key === "Tab" && event.shiftKey;
        var isNumpadMultiply = event.code === "NumpadMultiply";

        var next = null;

        if (isEnter) {
            next = findSameCol(scope, row, col, 1);
        } else if (isNumpadAdd) {
            next = findSameCol(scope, row, col, -1);
        } else if (isTabRight || isNumpadSubtract) {
            next = findSameRow(scope, row, col, 1);
        } else if (isTabLeft || isNumpadMultiply) {
            next = findSameRow(scope, row, col, -1);
        }

        if (!next) {
            return;
        }

        event.preventDefault();
        next.focus();
        if (typeof next.select === "function") {
            next.select();
        }
    }
};

function getInputs(scope) {
    return Array.from(document.querySelectorAll('input[data-nav-scope="' + scope + '"]'));
}

function findSameCol(scope, row, col, direction) {
    var inputs = getInputs(scope);
    var byRowCol = new Map();

    for (var i = 0; i < inputs.length; i++) {
        var input = inputs[i];
        var r = parseInt(input.dataset.navRow, 10);
        var c = parseInt(input.dataset.navCol, 10);

        if (Number.isNaN(r) || Number.isNaN(c)) {
            continue;
        }

        byRowCol.set(r + ":" + c, input);
    }

    var probeRow = row + direction;
    while (probeRow >= 0 && probeRow <= 100000) {
        var key = probeRow + ":" + col;
        if (byRowCol.has(key)) {
            return byRowCol.get(key);
        }

        probeRow += direction;
        if (probeRow < 0) {
            break;
        }
    }

    return null;
}

function findSameRow(scope, row, col, direction) {
    var inputs = getInputs(scope)
        .filter(function (input) {
            var r = parseInt(input.dataset.navRow, 10);
            return !Number.isNaN(r) && r === row;
        })
        .map(function (input) {
            return {
                input: input,
                col: parseInt(input.dataset.navCol, 10)
            };
        })
        .filter(function (item) {
            return !Number.isNaN(item.col);
        })
        .sort(function (a, b) {
            return a.col - b.col;
        });

    if (direction > 0) {
        for (var i = 0; i < inputs.length; i++) {
            if (inputs[i].col > col) {
                return inputs[i].input;
            }
        }
        return null;
    }

    for (var j = inputs.length - 1; j >= 0; j--) {
        if (inputs[j].col < col) {
            return inputs[j].input;
        }
    }

    return null;
}
