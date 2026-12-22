// Copies a text to the clipboard. The caller announces the result; a refused copy rejects and the caller says so.
export async function writeText(text) {
    await navigator.clipboard.writeText(text);
}
