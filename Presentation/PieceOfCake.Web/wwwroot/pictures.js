// Shrinks photos in the browser, before Dishes/PictureInputs.razor uploads them.
// Blazor can do that too, but it never answers when the browser can't open the file.

export function getFiles(input) {
    return [...input.files].map(file => ({ name: file.name, size: file.size }));
}

// So people can choose the same file again.
export function clear(input) {
    input.value = '';
}

// Returns a JPEG, or null when the browser can't open the file as a picture.
export async function shrink(input, index, longestSide) {
    const photo = new Image();
    photo.src = URL.createObjectURL(input.files[index]);
    try {
        await photo.decode();
    } catch {
        return null;
    } finally {
        URL.revokeObjectURL(photo.src);
    }

    // The browser has already turned the photo the right way up.
    const scale = Math.min(1, longestSide / Math.max(photo.naturalWidth, photo.naturalHeight));
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(photo.naturalWidth * scale));
    canvas.height = Math.max(1, Math.round(photo.naturalHeight * scale));

    const context = canvas.getContext('2d');
    context.imageSmoothingQuality = 'high';
    // JPEG has no transparent parts. Without this, they would become black.
    context.fillStyle = 'white';
    context.fillRect(0, 0, canvas.width, canvas.height);
    context.drawImage(photo, 0, 0, canvas.width, canvas.height);

    // The server makes the file smaller again, so this keeps a bit more quality.
    const jpeg = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.9));
    return jpeg && new Uint8Array(await jpeg.arrayBuffer());
}
