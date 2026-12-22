// Assistant panel helpers: Enter sends the composer text and Shift+Enter adds a line (the .NET side decides what a send means), the panel width
// can be dragged or set with the arrow keys between 320 and 768 px, and the message log scrolls to its last message.
const minWidth = 320;
const maxWidth = 768;
const bindings = new WeakMap();

export function bindComposer(textarea, target) {
    if (!textarea) {
        return;
    }

    textarea.addEventListener("keydown", (event) => {
        if (event.key === "Enter" && !event.shiftKey && !event.isComposing) {
            event.preventDefault();
            target.invokeMethodAsync("SendFromKeyboardAsync");
        }
    });
}

export function bindResize(panel) {
    if (!panel || bindings.has(panel)) {
        return;
    }

    const handle = panel.querySelector("[data-aih-resize]");
    if (!handle) {
        return;
    }

    const controller = new AbortController();
    const options = { signal: controller.signal };
    let width = minWidth;
    let pointerId = null;
    let startX = 0;
    let startWidth = width;

    function setWidth(value) {
        width = Math.round(Math.max(minWidth, Math.min(maxWidth, value)));
        panel.style.setProperty("--aih-panel-width", `${width}px`);
        handle.setAttribute("aria-valuenow", String(width));
        handle.setAttribute("aria-valuetext", `${width} px`);
    }

    function finish() {
        const captured = pointerId;
        pointerId = null;
        panel.removeAttribute("data-resizing");
        if (captured !== null && handle.hasPointerCapture(captured)) {
            handle.releasePointerCapture(captured);
        }
    }

    handle.addEventListener("pointerdown", (event) => {
        if (event.button !== 0 || !event.isPrimary || pointerId !== null) {
            return;
        }

        event.preventDefault();
        handle.focus();
        pointerId = event.pointerId;
        startX = event.clientX;
        startWidth = width;
        panel.setAttribute("data-resizing", "");
        handle.setPointerCapture(pointerId);
    }, options);

    handle.addEventListener("pointermove", (event) => {
        if (event.pointerId === pointerId) {
            setWidth(startWidth + startX - event.clientX);
        }
    }, options);

    for (const name of ["pointerup", "pointercancel", "lostpointercapture"]) {
        handle.addEventListener(name, (event) => {
            if (event.pointerId === pointerId) {
                finish();
            }
        }, options);
    }

    handle.addEventListener("keydown", (event) => {
        const step = event.shiftKey ? 64 : 16;
        switch (event.key) {
            case "ArrowLeft": setWidth(width + step); break;
            case "ArrowRight": setWidth(width - step); break;
            case "Home": setWidth(minWidth); break;
            case "End": setWidth(maxWidth); break;
            default: return;
        }

        event.preventDefault();
        event.stopPropagation();
    }, options);

    setWidth(width);
    bindings.set(panel, () => {
        finish();
        controller.abort();
        bindings.delete(panel);
    });
}

export function unbindResize(panel) {
    bindings.get(panel)?.();
}

export function scrollToEnd(log) {
    if (log) {
        log.scrollTop = log.scrollHeight;
    }
}
