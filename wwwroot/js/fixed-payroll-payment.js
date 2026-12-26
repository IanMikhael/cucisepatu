(() => {
    "use strict";
    const dialog = document.getElementById("fixed-payroll-payment");
    if (!dialog) return;
    const close = dialog.querySelector(".fixed-payment-close");
    if (typeof dialog.showModal === "function") {
        dialog.removeAttribute("open");
        dialog.showModal();
        dialog.addEventListener("cancel", (event) => {
            event.preventDefault();
            window.location.assign(close.href);
        });
    }
    const bank = dialog.querySelector("#fixed-bank-fields");
    const form = dialog.querySelector(".fixed-payment-form");
    if (!bank || !form) return;
    const dateBank = dialog.querySelector(".fixed-payment-date-bank");
    const methods = Array.from(form.querySelectorAll('input[name="Method"]'));
    function refreshMethod() {
        const transfer = methods.some((method) => method.checked && method.value === "transfer_bank");
        bank.hidden = !transfer;
        dateBank.style.gridTemplateColumns = transfer ? "" : "1fr";
        bank.querySelectorAll("input").forEach((input) => {
            input.disabled = !transfer;
            input.required = transfer;
        });
    }
    methods.forEach((method) => method.addEventListener("change", refreshMethod));
    refreshMethod();

    const proof = form.querySelector("#fixed-payment-proof");
    const proofLabel = form.querySelector("#fixed-proof-label");
    const defaultLabel = proofLabel.textContent;
    const maxBytes = 5 * 1024 * 1024;
    proof.addEventListener("change", () => {
        const file = proof.files?.[0];
        proof.setCustomValidity("");
        proofLabel.textContent = file ? file.name : defaultLabel;
        if (!file) return;
        if (!/\.(jpe?g|png|pdf)$/i.test(file.name))
            proof.setCustomValidity("Bukti harus JPG, PNG, atau PDF.");
        else if (file.size < 1 || file.size > maxBytes)
            proof.setCustomValidity("Ukuran bukti harus antara 1 byte dan 5 MB.");
        if (!proof.checkValidity()) proof.reportValidity();
    });
    form.addEventListener("submit", (event) => {
        const submit = form.querySelector('button[type="submit"]');
        if (submit.disabled) {
            event.preventDefault();
            return;
        }
        submit.disabled = true;
        submit.textContent = "Mencatat pembayaran…";
    });
})();
