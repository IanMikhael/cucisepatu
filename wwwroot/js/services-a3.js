(() => {
    "use strict";
    const input = document.getElementById("a3-image-file");
    const preview = document.getElementById("a3-preview");
    const placeholder = document.getElementById("a3-no-image");
    const fileName = document.getElementById("a3-file-name");
    if (!input || !preview || !placeholder || !fileName) return;
    const originalSource = preview.getAttribute("src");
    let objectUrl;
    const resetPreview = () => {
        if (objectUrl) URL.revokeObjectURL(objectUrl);
        objectUrl = undefined;
        if (originalSource) {
            preview.src = originalSource;
            preview.hidden = false;
            placeholder.hidden = true;
        } else {
            preview.removeAttribute("src");
            preview.hidden = true;
            placeholder.hidden = false;
        }
    };
    input.addEventListener("change", () => {
        resetPreview();
        const file = input.files && input.files[0];
        fileName.hidden = !file;
        fileName.textContent = file ? file.name : "";
        if (!file || file.size > 2 * 1024 * 1024 || !/\.(jpe?g|png|webp)$/i.test(file.name)) return;
        objectUrl = URL.createObjectURL(file);
        preview.src = objectUrl;
        preview.hidden = false;
        placeholder.hidden = true;
    });
})();