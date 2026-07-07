const navigationHandlers = new Map();
const lastSearchInputByScope = new Map();

export function initErgebnisseNavigation(scope) {
    if (!scope || navigationHandlers.has(scope)) {
        return;
    }

    const handler = (event) => {
        if (!event || !event.target) {
            return;
        }

        const target = event.target;
        if (!(target instanceof HTMLInputElement)) {
            return;
        }

        if (target.dataset.searchScope === scope) {
            lastSearchInputByScope.set(scope, target);
        }

        if (target.dataset.navScope !== scope) {
            return;
        }

        const row = parseInt(target.dataset.navRow ?? "", 10);
        const col = parseInt(target.dataset.navCol ?? "", 10);
        if (Number.isNaN(row) || Number.isNaN(col)) {
            return;
        }

        const isEnter = event.key === "Enter";
        const isNumpadAdd = event.code === "NumpadAdd";
        const isTabRight = event.key === "Tab" && !event.shiftKey;
        const isNumpadSubtract = event.code === "NumpadSubtract";
        const isTabLeft = event.key === "Tab" && event.shiftKey;
        const isNumpadMultiply = event.code === "NumpadMultiply";
        const isNavigationKey = isEnter
            || isNumpadAdd
            || isTabRight
            || isNumpadSubtract
            || isTabLeft
            || isNumpadMultiply;

        if (!isNavigationKey) {
            return;
        }

        let next = null;

        if (isEnter) {
            next = findSameCol(scope, row, col, 1);
        } else if (isNumpadAdd) {
            next = findSameCol(scope, row, col, -1);
        } else if (isTabRight || isNumpadSubtract) {
            next = findSameRow(scope, row, col, 1);
        } else if (isTabLeft || isNumpadMultiply) {
            next = findSameRow(scope, row, col, -1);
        }

        event.preventDefault();

        if (!next) {
            focusLastSearch(scope);
            return;
        }

        next.focus();
        next.select();
    };

    document.addEventListener("keydown", handler, true);
    navigationHandlers.set(scope, handler);
}

export function disposeErgebnisseNavigation(scope) {
    const handler = navigationHandlers.get(scope);
    if (!handler) {
        return;
    }

    document.removeEventListener("keydown", handler, true);
    navigationHandlers.delete(scope);
    lastSearchInputByScope.delete(scope);
}

function getInputs(scope) {
    return Array.from(document.querySelectorAll(`input[data-nav-scope="${scope}"]`));
}

function findSameCol(scope, row, col, direction) {
    const inputs = getInputs(scope);
    const byRowCol = new Map();

    for (const input of inputs) {
        const r = parseInt(input.dataset.navRow ?? "", 10);
        const c = parseInt(input.dataset.navCol ?? "", 10);

        if (Number.isNaN(r) || Number.isNaN(c)) {
            continue;
        }

        byRowCol.set(`${r}:${c}`, input);
    }

    let probeRow = row + direction;
    while (probeRow >= 0 && probeRow <= 100000) {
        const key = `${probeRow}:${col}`;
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
    const inputs = getInputs(scope)
        .filter((input) => {
            const r = parseInt(input.dataset.navRow ?? "", 10);
            return !Number.isNaN(r) && r === row;
        })
        .map((input) => ({
            input,
            col: parseInt(input.dataset.navCol ?? "", 10)
        }))
        .filter((item) => !Number.isNaN(item.col))
        .sort((a, b) => a.col - b.col);

    if (direction > 0) {
        for (const item of inputs) {
            if (item.col > col) {
                return item.input;
            }
        }
        return null;
    }

    for (let i = inputs.length - 1; i >= 0; i--) {
        if (inputs[i].col < col) {
            return inputs[i].input;
        }
    }

    return null;
}

function focusLastSearch(scope) {
    const searchInput = getLastSearchInput(scope);
    if (!searchInput) {
        return;
    }

    searchInput.focus();
    searchInput.select();
}

function getLastSearchInput(scope) {
    const remembered = lastSearchInputByScope.get(scope);
    if (remembered && document.contains(remembered)) {
        return remembered;
    }

    const first = document.querySelector(`input[data-search-scope="${scope}"]`);
    return first instanceof HTMLInputElement ? first : null;
}
