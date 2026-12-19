(function () {
    'use strict';

    const cfg = window.__loanDisbConfig || { currentPage: 1, pageSize: 15 };
    let currentPage = cfg.currentPage || 1;
    let searchTimer = null;
    let curApp = 0;

    const searchInput = document.getElementById('ld-search');
    const branchFilter = document.getElementById('ld-branch');
    const methodFilter = document.getElementById('ld-method-filter');
    const fromInput = document.getElementById('ld-from');
    const toInput = document.getElementById('ld-to');
    const resetBtn = document.getElementById('ld-reset-btn');
    const filterForm = document.getElementById('ld-filter-form');
    const readyBody = document.getElementById('ld-ready-body');
    const historyBody = document.getElementById('ld-history-body');
    const readyCount = document.getElementById('ld-ready-count');
    const historyCount = document.getElementById('ld-history-count');
    const pageInfo = document.getElementById('ld-page-info');
    const pageButtons = document.getElementById('ld-page-buttons');
    const alertHost = document.getElementById('ld-alert-host');

    function escapeHtml(str) {
        if (str === null || str === undefined) return '';
        return String(str).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/'/g, '&#39;');
    }

    function fmtMoney(v) {
        return '\u09F3 ' + Number(v || 0).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    }

    function showAlert(type, msg) {
        if (!alertHost) return;
        alertHost.innerHTML = `<div class="alert alert-${type} alert-dismissible fade show py-2 small">${escapeHtml(msg)}<button type="button" class="btn-close" data-bs-dismiss="alert"></button></div>`;
    }

    function updateNet() {
        const fee = Math.max(0, Number(document.getElementById('ld-fee')?.value) || 0);
        const ded = Math.max(0, Number(document.getElementById('ld-ded')?.value) || 0);
        const net = Math.max(0, curApp - fee - ded);
        const netEl = document.getElementById('ld-net');
        if (netEl) netEl.textContent = fmtMoney(net);
    }

    async function loadDisbursements(page) {
        currentPage = page || 1;
        const params = new URLSearchParams({ page: String(currentPage), pageSize: String(cfg.pageSize || 15) });
        if (searchInput && searchInput.value.trim()) params.set('search', searchInput.value.trim());
        if (branchFilter && branchFilter.value) params.set('branchId', branchFilter.value);
        if (methodFilter && methodFilter.value) params.set('method', methodFilter.value);
        if (fromInput && fromInput.value) params.set('fromDate', fromInput.value);
        if (toInput && toInput.value) params.set('toDate', toInput.value);

        try {
            const resp = await fetch(`/LoansMvc/DisbursementJson?${params.toString()}`, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (!resp.ok) {
                const err = await resp.json().catch(() => ({}));
                throw new Error(err.message || `Failed to load disbursements (HTTP ${resp.status}).`);
            }
            const data = await resp.json();
            renderPage(data);
        } catch (err) {
            showAlert('danger', err.message || 'Unable to load disbursement data.');
        }
    }

    function renderPage(data) {
        const ready = data.readyLoans || [];
        const history = data.historyLoans || [];
        if (readyCount) readyCount.textContent = String(ready.length);
        if (historyCount) historyCount.textContent = String(data.totalHistoryCount ?? 0);

        if (readyBody) {
            if (ready.length === 0) {
                readyBody.innerHTML = '<tr><td colspan="7" class="text-center text-muted py-4">No approved loans awaiting disbursement.</td></tr>';
            } else {
                readyBody.innerHTML = ready.map(l => `
                    <tr>
                        <td><code>${escapeHtml(l.loanCode)}</code></td>
                        <td><div class="fw-semibold">${escapeHtml(l.memberName)}</div><div class="xsmall text-muted">${escapeHtml(l.branchName)}</div></td>
                        <td class="small">${escapeHtml(l.productName)}</td>
                        <td class="num-col fw-semibold">${fmtMoney(l.approvedAmount)}</td>
                        <td class="num-col small">${fmtMoney(l.estimatedProcessingFee)}</td>
                        <td class="small">${escapeHtml(l.approvedDate || '-')}</td>
                        <td class="text-end">
                            <button type="button" class="btn btn-success btn-sm fw-semibold disburse-btn"
                                    data-id="${escapeHtml(l.id)}"
                                    data-code="${escapeHtml(l.loanCode)}"
                                    data-member="${escapeHtml(l.memberName)} (${escapeHtml(l.memberCode)})"
                                    data-amt="${l.approvedAmount}"
                                    data-fee="${l.estimatedProcessingFee}">
                                <i class="fa-solid fa-hand-holding-dollar me-1"></i>Disburse Now
                            </button>
                        </td>
                    </tr>`).join('');
            }
        }

        if (historyBody) {
            if (history.length === 0) {
                historyBody.innerHTML = '<tr><td colspan="8" class="text-center text-muted py-4">No disbursements recorded yet.</td></tr>';
            } else {
                historyBody.innerHTML = history.map(l => `
                    <tr>
                        <td><code>${escapeHtml(l.loanCode)}</code></td>
                        <td class="small">${escapeHtml(l.disbursedDate || '-')}</td>
                        <td class="fw-semibold small">${escapeHtml(l.memberName)}</td>
                        <td><span class="badge bg-light text-dark border">${escapeHtml(l.disbursementMethod || 'Cash')}</span></td>
                        <td class="num-col">${fmtMoney(l.approvedAmount)}</td>
                        <td class="num-col text-muted">${fmtMoney(l.totalDeductions)}</td>
                        <td class="num-col fw-semibold text-success">${fmtMoney(l.netDisbursedAmount)}</td>
                        <td class="text-end">
                            <a href="/LoansMvc/Schedule/${encodeURIComponent(l.id)}" class="btn btn-outline-secondary btn-sm me-1" title="View Schedule"><i class="fa-solid fa-table-list"></i></a>
                            <a href="/LoansMvc/DisbursementReceipt/${encodeURIComponent(l.id)}" target="_blank" class="btn btn-outline-navy btn-sm"><i class="fa-solid fa-print me-1"></i>Receipt</a>
                        </td>
                    </tr>`).join('');
            }
        }

        const page = data.page || 1;
        const totalPages = data.totalPages || 1;
        if (pageInfo) pageInfo.textContent = `Page ${page} of ${totalPages} (${data.totalHistoryCount ?? 0} total)`;
        if (pageButtons) {
            pageButtons.innerHTML = `
                <button type="button" class="btn btn-outline-secondary ld-page-btn" data-page="${page - 1}" ${page <= 1 ? 'disabled' : ''}><i class="fa-solid fa-chevron-left"></i> Prev</button>
                <button type="button" class="btn btn-outline-secondary ld-page-btn" data-page="${page + 1}" ${page >= totalPages ? 'disabled' : ''}>Next <i class="fa-solid fa-chevron-right"></i></button>`;
        }
    }

    if (readyBody) {
        readyBody.addEventListener('click', e => {
            const btn = e.target.closest('.disburse-btn');
            if (!btn) return;
            curApp = Number(btn.dataset.amt) || 0;
            document.getElementById('ld-id').value = btn.dataset.id;
            document.getElementById('ld-code').textContent = btn.dataset.code;
            document.getElementById('ld-member').textContent = btn.dataset.member;
            document.getElementById('ld-app').textContent = fmtMoney(curApp);
            document.getElementById('ld-fee').value = btn.dataset.fee;
            document.getElementById('ld-ded').value = 0;
            const submitBtn = document.getElementById('ld-submit-btn');
            if (submitBtn) submitBtn.disabled = false;
            updateNet();
            bootstrap.Modal.getOrCreateInstance(document.getElementById('ldModal')).show();
        });
    }

    document.getElementById('ld-fee')?.addEventListener('input', updateNet);
    document.getElementById('ld-ded')?.addEventListener('input', updateNet);
    document.getElementById('ld-disburse-form')?.addEventListener('submit', () => {
        const submitBtn = document.getElementById('ld-submit-btn');
        if (submitBtn) submitBtn.disabled = true;
    });

    if (filterForm) filterForm.addEventListener('submit', e => { e.preventDefault(); loadDisbursements(1); });
    if (searchInput) searchInput.addEventListener('input', () => { clearTimeout(searchTimer); searchTimer = setTimeout(() => loadDisbursements(1), 250); });
    [branchFilter, methodFilter, fromInput, toInput].forEach(el => el?.addEventListener('change', () => loadDisbursements(1)));
    if (resetBtn) resetBtn.addEventListener('click', () => {
        if (searchInput) searchInput.value = '';
        if (branchFilter) branchFilter.value = '';
        if (methodFilter) methodFilter.value = '';
        if (fromInput) fromInput.value = '';
        if (toInput) toInput.value = '';
        loadDisbursements(1);
    });

    if (pageButtons) {
        pageButtons.addEventListener('click', e => {
            const btn = e.target.closest('.ld-page-btn');
            if (!btn || btn.disabled) return;
            loadDisbursements(parseInt(btn.dataset.page || '1', 10));
        });
    }
})();
