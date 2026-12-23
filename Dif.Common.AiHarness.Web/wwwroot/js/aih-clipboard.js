// Copies a text to the clipboard. The caller announces the result; a refused copy rejects and the caller says so.
export async function writeText(text) {
    await navigator.clipboard.writeText(text);
}

// Selects the content of a field, so the member can copy it by hand when the clipboard is refused.
export function selectField(id) {
    const field = document.getElementById(id);
    if (field) {
        field.focus();
        field.select();
    }
}
