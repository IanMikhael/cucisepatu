(() => {
    'use strict';
    const get = id => document.getElementById(id);
    const statusForm = get('ak6-status-form');
    const statusSave = get('ak6-save-status');
    let savingStatus = false;
    if (statusForm && statusSave) {
        const initiallyDisabled = statusSave.disabled;
        statusForm.addEventListener('submit', event => {
            if (savingStatus || initiallyDisabled) {
                event.preventDefault();
                return;
            }
            savingStatus = true;
            statusSave.disabled = true;
        });
        window.addEventListener('pageshow', () => {
            savingStatus = false;
            statusSave.disabled = initiallyDisabled;
        });
    }

    const dialog = get('ak6-payment-dialog');
    const form = get('ak6-payment-form');
    if (!dialog || !form) return;
    const cash = get('ak6-received');
    const verified = get('ak6-qris-confirmed');
    const save = get('ak6-confirm-payment');
    const totalCents = Number(form.dataset.cents);
    const money = value => 'Rp ' + new Intl.NumberFormat('id-ID', {
        maximumFractionDigits: 2
    }).format(value);
    let submitting = false;

    function selectedMethod() {
        return form.querySelector('input[name="method"]:checked')?.value;
    }
    function showError(message) {
        const target = get('ak6-payment-error');
        target.textContent = message;
        target.hidden = !message;
    }
    function cashCents() {
        const value = Number(cash.value);
        if (!cash.value.trim() || !Number.isFinite(value) || value < 0) return null;
        const cents = Math.round(value * 100);
        return Number.isSafeInteger(cents) ? cents : null;
    }
    function updateChange() {
        const amount = cashCents();
        get('ak6-change').textContent = money(amount === null ? 0 : Math.max(0, amount - totalCents) / 100);
    }
    function updateMethod() {
        const isCash = selectedMethod() === 'tunai';
        get('ak6-cash-fields').hidden = !isCash;
        cash.disabled = !isCash;
        cash.required = isCash;
        get('ak6-qris-fields').hidden = isCash;
        verified.disabled = isCash;
        verified.required = !isCash;
        verified.checked = false;
        showError('');
        updateChange();
    }
    get('ak6-open-payment').addEventListener('click', () => {
        if (submitting || dialog.open) return;
        form.reset();
        updateMethod();
        dialog.showModal();
        cash.focus();
    });
    get('ak6-close-payment').addEventListener('click', () => dialog.close());
    get('ak6-cancel-payment').addEventListener('click', () => dialog.close());
    form.querySelectorAll('input[name="method"]').forEach(field =>
        field.addEventListener('change', updateMethod));
    cash.addEventListener('input', () => { showError(''); updateChange(); });
    verified.addEventListener('change', () => showError(''));

    const image = get('ak6-qris-image');
    if (image) {
        const fallback = () => {
            image.hidden = true;
            get('ak6-qris-fallback').hidden = false;
        };
        image.addEventListener('error', fallback);
        if (image.complete && image.naturalWidth === 0) fallback();
    }

    form.addEventListener('submit', event => {
        if (submitting) {
            event.preventDefault();
            return;
        }
        const method = selectedMethod();
        if (!Number.isSafeInteger(totalCents) || totalCents < 0 ||
            (method !== 'tunai' && method !== 'qris_toko')) {
            event.preventDefault();
            showError('Data pembayaran tidak valid.');
            return;
        }
        if (method === 'tunai') {
            const amount = cashCents();
            if (amount === null || amount < totalCents) {
                event.preventDefault();
                showError('Uang diterima harus minimal sebesar total transaksi.');
                cash.focus();
                return;
            }
        } else if (!verified.checked) {
            event.preventDefault();
            showError('Konfirmasi bahwa dana QRIS benar-benar sudah diterima toko.');
            return;
        }
        submitting = true;
        save.disabled = true;
        form.setAttribute('aria-busy', 'true');
    });
    window.addEventListener('pageshow', () => {
        submitting = false;
        save.disabled = false;
        form.removeAttribute('aria-busy');
        form.reset();
        updateMethod();
        if (dialog.open) dialog.close();
    });
    updateMethod();
})();
