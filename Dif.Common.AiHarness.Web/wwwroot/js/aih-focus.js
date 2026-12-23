// Focus management of the package dialogs and the assistant panel. trap() moves the focus into the container, keeps Tab cycling inside it and
// remembers the opener (the element with the id passed, else the element focused at that moment). release() ends the trap and gives the focus back.
const stack = [];

const focusableSelector = [
    "button:not([disabled])",
    "[href]",
    "input:not([disabled])",
    "select:not([disabled])",
    "textarea:not([disabled])",
    "[tabindex]:not([tabindex='-1'])",
].join(", ");

function focusables(root) {
    return Array.from(root.querySelectorAll(focusableSelector)).filter((item) => !item.closest("[hidden]"));
}

export function trap(container, returnFocusId) {
    const opener = (returnFocusId && document.getElementById(returnFocusId)) || document.activeElement;
    const entry = { container, opener, onKeyDown: null };

    entry.onKeyDown = (event) => {
        if (event.key !== "Tab") {
            return;
        }

        const items = focusables(container);
        if (items.length === 0) {
            event.preventDefault();
            container.focus();
            return;
        }

        const first = items[0];
        const last = items[items.length - 1];
        const outside = !container.contains(document.activeElement);
        if (event.shiftKey && (document.activeElement === first || outside)) {
            event.preventDefault();
            last.focus();
        } else if (!event.shiftKey && (document.activeElement === last || outside)) {
            event.preventDefault();
            first.focus();
        }
    };

    container.addEventListener("keydown", entry.onKeyDown);
    stack.push(entry);

    const initial = container.querySelector("[data-autofocus]") || focusables(container)[0] || container;
    initial.focus();
}

export function release() {
    const entry = stack.pop();
    if (!entry) {
        return;
    }

    entry.container.removeEventListener("keydown", entry.onKeyDown);
    const target = entry.opener;
    if (target && typeof target.focus === "function" && document.contains(target)) {
        target.focus();
    }
}

// Gives the focus to an element after a render (the heading of a step, the button that opened it, a field in error). The fallback is used when the
// element is no longer in the page. keepScroll leaves the page where the member reads it.
export function focusId(id, fallbackId, keepScroll) {
    const target = document.getElementById(id) || (fallbackId ? document.getElementById(fallbackId) : null);
    if (target) {
        target.focus({ preventScroll: keepScroll === true });
    }
}

// A bar that sticks to the bottom of the window has just appeared: the control in use is scrolled out from under it. The focus does not move.
export function keepFocusAbove(barId) {
    const bar = document.getElementById(barId);
    const active = document.activeElement;
    if (!bar || !active || active === document.body || bar.contains(active)) {
        return;
    }

    const hidden = active.getBoundingClientRect().bottom + 28 - bar.getBoundingClientRect().top;
    if (hidden > 0) {
        window.scrollBy(0, hidden);
    }
}
