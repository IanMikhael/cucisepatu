(() => {
    'use strict';
    const get = id => document.getElementById(id);
    const form = get('posForm');
    if (!form) return;
    const money = value => 'Rp ' + new Intl.NumberFormat('id-ID', {
        maximumFractionDigits: 2
    }).format(value);
    const customerId = get('customerIdInput');
    const search = get('customerSearch');
    const results = get('searchResults');
    const dialog = get('customerDialog');
    const customerForm = get('customerForm');
    let requestNumber = 0;
    let searchTimer;
    let duplicate = null;
    let submitting = false;
    const qrisDialog = get('qrisDialog');
    let quotedQrisCents = null;

    const cards = Array.from(form.querySelectorAll('[data-service-id]')).map(card => ({
        card,
        id: card.dataset.serviceId,
        name: card.dataset.serviceName,
        // Work in integer cents for exact UI addition.
        priceCents: Math.round(Number(card.dataset.price) * 100),
        quantity: 0
    }));
    let totalCents = 0;

    function showError(message, target = get('posError')) {
        target.textContent = message;
        target.hidden = !message;
    }

    function element(tag, text, cls) {
        const node = document.createElement(tag);
        if (text !== undefined) node.textContent = text;
        if (cls) node.className = cls;
        return node;
    }

    function updateChange() {
        const amountText = get('amountReceived').value;
        const amount = Number(amountText);
        const valid = amountText !== '' && Number.isFinite(amount) && amount >= 0;
        const difference = valid ? Math.round(amount * 100) - totalCents : 0;
        get('changeAmount').textContent = money(Math.max(difference, 0) / 100);
    }

    function updateOrder() {
        const summary = get('summaryLines');
        summary.replaceChildren();
        const selected = cards.filter(item => item.quantity > 0);
        totalCents = selected.reduce((sum, item) => sum + item.priceCents * item.quantity, 0);
        if (!selected.length) {
            summary.append(element('span', 'Belum ada layanan dipilih.', 'pos-muted'));
        }
        for (const item of selected) {
            const row = element('div', undefined, 'pos-summary-row');
            row.append(element('span', item.name + ' × ' + item.quantity),
                element('strong', money(item.priceCents * item.quantity / 100)));
            summary.append(row);
        }
        get('itemsJsonInput').value = JSON.stringify(selected.map(item => ({
            serviceId: item.id, quantity: item.quantity
        })));
        get('totalPrice').textContent = money(totalCents / 100);
        updateChange();
    }

    cards.forEach(item => {
        const image = item.card.querySelector('img');
        const fallback = item.card.querySelector('.pos-image-placeholder');
        function imageFailed() {
            image.hidden = true;
            fallback.hidden = false;
        }
        if (image) {
            image.addEventListener('error', imageFailed);
            if (image.complete && image.naturalWidth === 0) imageFailed();
        }
        const minus = item.card.querySelector('[data-change="-1"]');
        const plus = item.card.querySelector('[data-change="1"]');
        function change(delta) {
            item.quantity = Math.max(0, Math.min(99, item.quantity + delta));
            item.card.classList.toggle('is-selected', item.quantity > 0);
            item.card.querySelector('.pos-count').textContent = String(item.quantity);
            minus.disabled = item.quantity === 0;
            plus.disabled = item.quantity === 99;
            get('qrisConfirmed').checked = false;
            showError('');
            updateOrder();
        }
        minus.addEventListener('click', () => change(-1));
        plus.addEventListener('click', () => change(1));
    });

    function selectMethod(method) {
        get('paymentMethodInput').value = method;
        for (const button of form.querySelectorAll('[data-method]')) {
            const selected = button.dataset.method === method;
            button.classList.toggle('is-selected', selected);
            button.setAttribute('aria-pressed', String(selected));
        }
        const cash = method === 'tunai';
        get('cashFields').hidden = !cash;
        get('amountReceived').disabled = !cash;
        get('qrisFields').hidden = cash;
        get('qrisConfirmed').disabled = cash;
        get('qrisConfirmed').checked = false;
        get('qrisQuotedCents').value = '';
        showError('');
        updateChange();
    }
    form.querySelectorAll('[data-method]').forEach(button => {
        button.addEventListener('click', () => selectMethod(button.dataset.method));
    });
    get('amountReceived').addEventListener('input', () => {
        showError('');
        updateChange();
    });

    function normalizeCustomer(raw) {
        return {
            id: raw.id ?? raw.Id,
            name: raw.fullName ?? raw.FullName ?? '',
            phone: raw.phone ?? raw.Phone ?? ''
        };
    }

    function selectCustomer(customer) {
        if (!customer.id) return;
        ++requestNumber;
        clearTimeout(searchTimer);
        customerId.value = String(customer.id);
        search.value = customer.phone;
        get('customerName').textContent = customer.name;
        get('customerPhone').textContent = customer.phone + ' · Pelanggan terdaftar';
        get('customerInitials').textContent = customer.name.split(/\s+/).filter(Boolean)
            .slice(0, 2).map(part => part[0]).join('').toUpperCase() || 'PL';
        get('selectedCustomer').hidden = false;
        results.hidden = true;
        results.replaceChildren();
        get('qrisConfirmed').checked = false;
        showError('');
    }

    function clearSelected() {
        customerId.value = '0';
        get('selectedCustomer').hidden = true;
    }
    get('clearCustomer').addEventListener('click', () => {
        clearSelected();
        search.value = '';
        search.focus();
        results.hidden = true;
    });

    search.addEventListener('input', () => {
        clearSelected();
        showError('');
        const q = search.value.trim();
        const number = ++requestNumber;
        clearTimeout(searchTimer);
        results.hidden = true;
        if (q.length < 2) return;
        searchTimer = setTimeout(async () => {
            try {
                const url = new URL(form.dataset.searchUrl, location.origin);
                url.searchParams.set('q', q);
                const response = await fetch(url);
                if (!response.ok) throw new Error('Search failed');
                const list = await response.json();
                if (number !== requestNumber) return;
                results.replaceChildren();
                if (!Array.isArray(list) || list.length === 0) {
                    results.append(element('div', 'Pelanggan tidak ditemukan.', 'pos-empty'));
                } else {
                    list.map(normalizeCustomer).forEach(customer => {
                        const button = element('button', customer.name + ' · ' + customer.phone, 'pos-result');
                        button.type = 'button';
                        button.addEventListener('click', () => selectCustomer(customer));
                        results.append(button);
                    });
                }
                results.hidden = false;
            } catch {
                if (number !== requestNumber) return;
                results.replaceChildren(element('div', 'Gagal mencari pelanggan. Coba lagi.', 'pos-error'));
                results.hidden = false;
            }
        }, 200);
    });

    function resetDuplicate() {
        duplicate = null;
        get('duplicateCustomer').hidden = true;
        get('duplicateCustomerActions').hidden = true;
        get('normalCustomerActions').hidden = false;
        get('emailGroup').hidden = false;
        get('newEmail').disabled = false;
        get('phoneHint').hidden = false;
        get('phoneField').classList.remove('is-invalid');
        get('newPhone').removeAttribute('aria-invalid');
        get('customerError').classList.remove('pos-duplicate-error');
        showError('', get('customerError'));
    }
    get('openCustomerDialog').addEventListener('click', () => {
        customerForm.reset();
        resetDuplicate();
        dialog.showModal();
        get('newName').focus();
    });
    get('closeCustomerDialog').addEventListener('click', () => dialog.close());
    get('cancelCustomer').addEventListener('click', () => dialog.close());
    get('newPhone').addEventListener('input', resetDuplicate);
    get('newName').addEventListener('input', resetDuplicate);
    get('editDuplicate').addEventListener('click', () => {
        resetDuplicate();
        get('newPhone').focus();
    });
    get('useDuplicate').addEventListener('click', () => {
        if (!duplicate) return;
        selectCustomer(duplicate);
        dialog.close();
    });

    customerForm.addEventListener('submit', async event => {
        event.preventDefault();
        const save = get('saveCustomer');
        if (save.disabled || duplicate) return;
        resetDuplicate();
        const data = new FormData(customerForm);
        const token = form.querySelector('input[name="__RequestVerificationToken"]').value;
        data.set('__RequestVerificationToken', token);
        save.disabled = true;
        try {
            const response = await fetch(form.dataset.registerUrl, { method:'POST', body:data });
            const body = await response.json();
            if (response.status === 409 && body.duplicate && body.existing) {
                duplicate = normalizeCustomer(body.existing);
                get('duplicateName').textContent = duplicate.name;
                const createdAt = body.existing.createdAt ?? body.existing.CreatedAt ?? '';
                get('duplicatePhone').textContent = duplicate.phone +
                    (createdAt ? ' · terdaftar sejak ' + createdAt : '');
                get('duplicateInitials').textContent = duplicate.name.split(/\s+/).filter(Boolean)
                    .slice(0, 2).map(part => part[0]).join('').toUpperCase() || 'PL';
                get('duplicateCustomer').hidden = false;
                get('duplicateCustomerActions').hidden = false;
                get('normalCustomerActions').hidden = true;
                get('emailGroup').hidden = true;
                get('newEmail').disabled = true;
                get('phoneHint').hidden = true;
                get('phoneField').classList.add('is-invalid');
                get('newPhone').setAttribute('aria-invalid', 'true');
                get('customerError').classList.add('pos-duplicate-error');
                showError('Nomor HP ini sudah terdaftar atas nama ' + duplicate.name + '.', get('customerError'));
                return;
            }
            if (!response.ok) {
                showError(body.message || 'Gagal mendaftarkan pelanggan.', get('customerError'));
                return;
            }
            selectCustomer(normalizeCustomer(body));
            dialog.close();
        } catch {
            showError('Gagal mendaftarkan pelanggan. Coba lagi.', get('customerError'));
        } finally {
            save.disabled = false;
        }
    });

    function openQrisDialog() {
        quotedQrisCents = totalCents;
        get('qrisQuotedCents').value = '';
        get('qrisConfirmed').checked = false;
        get('qrisCustomer').textContent = 'Transaksi baru · ' + get('customerName').textContent;
        get('qrisTotal').textContent = money(totalCents / 100);
        showError('', get('qrisModalError'));
        qrisDialog.showModal();
        get('closeQrisDialog').focus();
    }

    get('closeQrisDialog').addEventListener('click', () => qrisDialog.close());
    const qrisImage = get('qrisStoreImage');
    if (qrisImage) {
        const imageFailed = () => {
            qrisImage.hidden = true;
            get('qrisImageFallback').hidden = false;
        };
        qrisImage.addEventListener('error', imageFailed);
        if (qrisImage.complete && qrisImage.naturalWidth === 0) imageFailed();
    }

    function finishQris(isPaid) {
        if (submitting || !qrisDialog.open) return;
        updateOrder();
        if (get('paymentMethodInput').value !== 'qris_toko' ||
            customerId.value === '0' || !cards.some(item => item.quantity > 0) ||
            totalCents !== quotedQrisCents) {
            showError('Data transaksi berubah. Tutup modal dan periksa ulang transaksi.', get('qrisModalError'));
            return;
        }
        get('qrisConfirmed').checked = isPaid;
        get('qrisQuotedCents').value = isPaid ? String(quotedQrisCents) : '';
        qrisDialog.close();
        form.requestSubmit(get(isPaid ? 'savePaid' : 'saveUnpaid'));
        if (!submitting) {
            get('qrisConfirmed').checked = false;
            get('qrisQuotedCents').value = '';
        }
    }

    get('confirmQrisPaid').addEventListener('click', () => finishQris(true));
    get('confirmQrisUnpaid').addEventListener('click', () => finishQris(false));

    form.addEventListener('submit', event => {
        if (submitting) { event.preventDefault(); return; }
        const action = event.submitter?.value ?? 'lunas';
        const method = get('paymentMethodInput').value;
        get('paymentActionInput').value = action;
        let error = '';
        updateOrder();
        if (customerId.value === '0') error = 'Pilih pelanggan terlebih dahulu.';
        else if (!cards.some(item => item.quantity > 0)) error = 'Pilih minimal satu layanan.';
        else if (action === 'lunas' && method === 'tunai') {
            const value = get('amountReceived').value;
            const amount = Number(value);
            if (!value || !Number.isFinite(amount) || Math.round(amount * 100) < totalCents)
                error = 'Uang diterima harus minimal sebesar total transaksi.';
        } else if (action === 'lunas' && method === 'qris_toko' && !get('qrisConfirmed').checked) {
            event.preventDefault();
            showError('');
            if (!qrisDialog.open) openQrisDialog();
            return;
        }
        if (action !== 'lunas' || method !== 'qris_toko') {
            get('qrisConfirmed').checked = false;
            get('qrisQuotedCents').value = '';
        }
        if (error) {
            event.preventDefault();
            showError(error);
            if (customerId.value === '0') search.focus();
            else get('posError').scrollIntoView({ block:'nearest' });
            return;
        }
        // Submit buttons are left enabled until the native form includes the chosen value.
        // The submitting flag prevents secondary submit events during navigation.
        submitting = true;
        showError('');
    });

    window.addEventListener('pageshow', () => {
        submitting = false;
        get('qrisConfirmed').checked = false;
        get('qrisQuotedCents').value = '';
        if (qrisDialog.open) qrisDialog.close();
    });
    selectMethod('tunai');
    updateOrder();
})();
