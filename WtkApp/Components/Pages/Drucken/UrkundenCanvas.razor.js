const listenersByCanvas = new WeakMap();
const canvasWidth = 794;
const canvasHeight = 1123;

export function initialize(canvas, dotNet) {
    let drag = null;

    function getPosition(event) {
        const bounds = canvas.getBoundingClientRect();
        const x = drag.startX + ((event.clientX - drag.pointerX) * canvasWidth / bounds.width);
        const y = drag.startY + ((event.clientY - drag.pointerY) * canvasHeight / bounds.height);

        return {
            x: Math.max(0, Math.min(canvasWidth, x)),
            y: Math.max(0, Math.min(canvasHeight, y))
        };
    }

    function onPointerDown(event) {
        const field = event.target.closest(".canvas-field");
        if (!field || event.button !== 0) {
            return;
        }

        drag = {
            field,
            pointerId: event.pointerId,
            pointerX: event.clientX,
            pointerY: event.clientY,
            startX: Number(field.dataset.fieldX),
            startY: Number(field.dataset.fieldY),
            moved: false
        };

        canvas.setPointerCapture(event.pointerId);
        canvas.classList.add("is-dragging");
        field.classList.add("is-dragging");
        event.preventDefault();
    }

    function onPointerMove(event) {
        if (!drag || event.pointerId !== drag.pointerId) {
            return;
        }

        const deltaX = event.clientX - drag.pointerX;
        const deltaY = event.clientY - drag.pointerY;
        if (!drag.moved && Math.hypot(deltaX, deltaY) < 3) {
            return;
        }

        drag.moved = true;
        const position = getPosition(event);
        drag.field.style.setProperty("--drag-x", String(position.x - drag.startX));
        drag.field.style.setProperty("--drag-y", String(position.y - drag.startY));
    }

    async function onPointerUp(event) {
        if (!drag || event.pointerId !== drag.pointerId) {
            return;
        }

        const completedDrag = drag;
        const position = getPosition(event);
        try {
            await dotNet.invokeMethodAsync(
                "CompleteCanvasDrag",
                completedDrag.field.dataset.fieldId,
                position.x,
                position.y,
                completedDrag.moved);
        } finally {
            completedDrag.field.style.removeProperty("--drag-x");
            completedDrag.field.style.removeProperty("--drag-y");
            completedDrag.field.classList.remove("is-dragging");
            canvas.classList.remove("is-dragging");
            drag = null;
        }
    }

    canvas.addEventListener("pointerdown", onPointerDown);
    canvas.addEventListener("pointermove", onPointerMove);
    canvas.addEventListener("pointerup", onPointerUp);
    canvas.addEventListener("pointercancel", onPointerUp);
    listenersByCanvas.set(canvas, { onPointerDown, onPointerMove, onPointerUp });
}

export function dispose(canvas) {
    const listeners = listenersByCanvas.get(canvas);
    if (!listeners) {
        return;
    }

    canvas.removeEventListener("pointerdown", listeners.onPointerDown);
    canvas.removeEventListener("pointermove", listeners.onPointerMove);
    canvas.removeEventListener("pointerup", listeners.onPointerUp);
    canvas.removeEventListener("pointercancel", listeners.onPointerUp);
    listenersByCanvas.delete(canvas);
}
