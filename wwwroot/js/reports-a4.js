(() => {
    "use strict";
    const get = id => document.getElementById(id);
    const dialog = get("rp-export-dialog");
    const form = get("rp-export-form");
    const download = get("rp-download");
    if (!dialog || !form || !download) return;
    const boxes = Array.from(form.querySelectorAll('input[name="sections"]'));
    const formats = Array.from(form.querySelectorAll('input[name="format"]'));
    const preview = Array.from(dialog.querySelectorAll("[data-report-section]"));
    const error = get("rp-selection-error");
    const signature = get("rp-preview-signature");
    function sync() {
        const selected = new Set(boxes.filter(x => x.checked).map(x => x.value));
        preview.forEach(x => { x.hidden = !selected.has(x.dataset.reportSection); });
        if (signature) signature.hidden = !Array.from(selected).some(x => x !== "orders");
        const format = formats.find(x => x.checked)?.value || "pdf";
        download.textContent = format === "xlsx" ? "Unduh Excel" : "Unduh PDF";
        download.disabled = selected.size === 0;
        if (error) error.hidden = selected.size !== 0;
    }
    get("rp-open-export")?.addEventListener("click", () => { sync(); dialog.showModal(); });
    [get("rp-close-export"), get("rp-cancel-export")].forEach(x => x?.addEventListener("click", () => dialog.close()));
    form.addEventListener("change", sync);
    form.addEventListener("submit", event => {
        if (!boxes.some(x => x.checked)) { event.preventDefault(); sync(); }
    });
    sync();
})();
