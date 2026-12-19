(function () {
    'use strict';

    const cfg = window.__collectionReceiptsConfig || { canVerify: false, canReverse: false, currentPage: 1, pageSize: 15 };
    let currentPage = cfg.currentPage || 1;
    let searchTimer = null;

    const searchInput = document.getElementById('cr-search');
    const branchFilter = document.getElementById('cr-branch');
    const officerFilter = document.getElementById('cr-officer');
    const methodFilter = document.getElementById('cr-method');
    const statusFilter = document.getElementById('cr-status');
    const fromInput = document.getElementById('cr-from');
    const toInput = document.getElementById('cr-to');
    const resetBtn = document.getElementById('cr-reset-btn');
    const filterForm = document.getElementById('cr-filter-form');
    const tbody = document.getElementById('cr-tbody');
    const countBadge = document.getElementById('cr-count-badge');
    const pageInfo = document.getElementById('cr-page-info');
    const pageButtons = document.getElementById('cr-page-buttons');
    const alertHost = document.getElementById('cr-alert-host');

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

    async function loadReceipts(page) {
        currentPage = page || 1;
        const params = new URLSearchParams({ page: String(currentPage), pageSize: String(cfg.pageSize || 15) });
        if (searchInput && searchInput.value.trim()) params.set('search', searchInput.value.trim());
        if (branchFilter && branchFilter.value) params.set('branchId', branchFilter.value);
        if (officerFilter && officerFilter.value) params.set('officer', officerFilter.value);
        if (methodFilter && methodFilter.value) params.set('paymentMethod', methodFilter.value);
        if (statusFilter && statusFilter.value !== '') params.set('status', statusFilter.value);
        if (fromInput && fromInput.value) params.set('fromDate', fromInput.value);
        if (toInput && toInput.value) params.set('toDate', toInput.value);

        try {
            const resp = await fetch(`/CollectionsMvc/ReceiptsJson?${params.toString()}`, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (!resp.ok) {
                const err = await resp.json().catch(() => ({}));
                throw new Error(err.message || `Failed to load receipts (HTTP ${resp.status}).`);
            }
            const data = await resp.json();
            renderReceipts(data);
        } catch (err) {
            showAlert('danger', err.message || 'Unable to load collection receipts.');
        }
    }

    function renderReceipts(data) {
        const items = data.items || [];
        if (countBadge) countBadge.textContent = String(data.totalCount ?? 0);
        const kpiP = document.getElementById('cr-kpi-prin');
        const kpiI = document.getElementById('cr-kpi-int');
        const kpiT = document.getElementById('cr-kpi-tot');
        if (kpiP) kpiP.textContent = fmtMoney(data.totalPrincipalCollected);
        if (kpiI) kpiI.textContent = fmtMoney(data.totalInterestCollected);
        if (kpiT) kpiT.textContent = fmtMoney(data.totalAmountCollected);

        if (tbody) {
            if (items.length === 0) {
                tbody.innerHTML = '<tr><td colspan="9" class="text-center text-muted py-4">No collection receipts match your filter.</td></tr>';
            } else {
                tbody.innerHTML = items.map(c => {
                    const isRev = c.status === 'Reversed';
                    const refSub = c.referenceNo ? `<div class="xsmall text-muted">Ref: ${escapeHtml(c.referenceNo)}</div>` : '';
                    const verifyCell = c.cashierVerified
                        ? `<span class="text-success small"><i class="fa-solid fa-check-double me-1"></i>${escapeHtml(c.verifiedBy || 'Verified')}</span>`
                        : '<span class="status-badge bg-warning-subtle text-warning">&bull; Pending</span>';
                    const statusBadge = !isRev
                        ? '<span class="status-badge bg-success-subtle text-success">&bull; Posted</span>'
                        : `<span class="status-badge bg-danger-subtle text-danger" title="${escapeHtml(c.reversalReason || '')}">&bull; ${escapeHtml(c.status)}</span>`;
                    const revBtn = (!isRev && cfg.canReverse)
                        ? `<button type="button" class="btn btn-outline-danger cr-rev-btn" title="Reverse Receipt" data-id="${escapeHtml(c.id)}" data-rcp="${escapeHtml(c.receiptNo)}" data-amt="${escapeHtml(fmtMoney(c.totalPaid))}"><i class="fa-solid fa-rotate-left"></i></button>`
                        : '';

                    return `
                        <tr class="${isRev ? 'table-secondary text-muted' : ''}">
                            <td><code>${escapeHtml(c.receiptNo)}</code>${refSub}</td>
                            <td>${escapeHtml(c.collectionDate)}</td>
                            <td class="small"><strong>${escapeHtml(c.memberName)}</strong><div class="xsmall text-muted">${escapeHtml(c.loanCode)} (${escapeHtml(c.memberCode)})</div></td>
                            <td class="num-col">${fmtMoney(c.principalPaid)}</td>
                            <td class="num-col">${fmtMoney(c.interestPaid)}</td>
                            <td class="num-col fw-bold text-success">${fmtMoney(c.totalPaid)}</td>
                            <td>${verifyCell}</td>
                            <td>${statusBadge}</td>
                            <td><div class="btn-group btn-group-sm"><button type="button" class="btn btn-outline-navy cr-print-btn" title="Print Receipt" data-id="${escapeHtml(c.id)}"><i class="fa-solid fa-print"></i></button>${revBtn}</div></td>
                        </tr>`;
                }).join('');
            }
        }

        const page = data.page || 1;
        const totalPages = data.totalPages || 1;
        if (pageInfo) pageInfo.textContent = `Page ${page} of ${totalPages} (${data.totalCount ?? 0} total)`;
        if (pageButtons) {
            pageButtons.innerHTML = `
                <button type="button" class="btn btn-outline-secondary cr-page-btn" data-page="${page - 1}" ${page <= 1 ? 'disabled' : ''}>&laquo; Prev</button>
                <button type="button" class="btn btn-outline-secondary cr-page-btn" data-page="${page + 1}" ${page >= totalPages ? 'disabled' : ''}>Next &raquo;</button>`;
        }
    }

    async function printReceiptById(id) {
        try {
            const resp = await fetch(`/CollectionsMvc/ReceiptDetails?id=${encodeURIComponent(id)}`);
            if (!resp.ok) throw new Error('Unable to load receipt details.');
            const c = await resp.json();
            const copyHtml = (copyTitle) => `
                <div style="border:1px solid #cbd5e1;border-radius:8px;padding:16px;margin-bottom:18px;font-family:sans-serif;">
                    <div style="display:flex;justify-content:space-between;border-bottom:1px dashed #cbd5e1;padding-bottom:8px;margin-bottom:10px;">
                        <div>
                            <strong style="font-size:15px;">GCTL Microcredit Management System</strong><br/>
                            <small style="color:#64748b;">Branch: ${escapeHtml(c.branchName || '-')} &bull; ${copyTitle}</small>
                        </div>
                        <div style="text-align:right;">
                            <strong>${escapeHtml(c.receiptNo)}</strong> (${escapeHtml(c.status)})<br/>
                            <small>Date: ${escapeHtml(c.collectionDate)}</small>
                        </div>
                    </div>
                    <table style="width:100%;font-size:13px;border-collapse:collapse;">
                        <tr><td>Member: <strong>${escapeHtml(c.memberName)} (${escapeHtml(c.memberCode)})</strong></td><td style="text-align:right;">Loan: <strong>${escapeHtml(c.loanCode)}</strong></td></tr>
                        <tr><td>Method: ${escapeHtml(c.paymentMethod)}${c.referenceNo ? ` (Ref: ${escapeHtml(c.referenceNo)})` : ''}</td><td style="text-align:right;">Collected By: ${escapeHtml(c.collectorName)}</td></tr>
                    </table>
                    <hr style="border:none;border-top:1px solid #e2e8f0;margin:10px 0;" />
                    <table style="width:100%;font-size:13px;">
                        <tr><td>Principal Collected</td><td style="text-align:right;">${fmtMoney(c.principalPaid)}</td></tr>
                        <tr><td>Interest Collected</td><td style="text-align:right;">${fmtMoney(c.interestPaid)}</td></tr>
                        <tr><td>Penalty Collected</td><td style="text-align:right;">${fmtMoney(c.penaltyPaid)}</td></tr>
                        <tr style="font-weight:bold;font-size:14px;"><td>Total Collected</td><td style="text-align:right;">${fmtMoney(c.totalPaid)}</td></tr>
                        <tr><td>Remaining Loan Balance</td><td style="text-align:right;">${fmtMoney(c.remainingLoanBalance)}</td></tr>
                    </table>
                </div>`;
            const w = window.open('', '_blank', 'width=800,height=700');
            if (!w) return;
            w.document.write(`<html><head><title>${escapeHtml(c.receiptNo)}</title></head><body style="padding:20px;">${copyHtml('Customer Copy')}${copyHtml('Office Copy')}<script>window.print();<\/script></body></html>`);
            w.document.close();
        } catch (err) {
            showAlert('danger', err.message || 'Unable to print receipt.');
        }
    }

    if (tbody) {
        tbody.addEventListener('click', e => {
            const printBtn = e.target.closest('.cr-print-btn');
            if (printBtn) { printReceiptById(printBtn.dataset.id); return; }
            const revBtn = e.target.closest('.cr-rev-btn');
            if (revBtn) {
                document.getElementById('rev-id').value = revBtn.dataset.id;
                document.getElementById('rev-rcp').textContent = revBtn.dataset.rcp;
                document.getElementById('rev-amt').textContent = revBtn.dataset.amt;
                const modalEl = document.getElementById('reverseReceiptModal');
                if (modalEl && window.bootstrap) new bootstrap.Modal(modalEl).show();
            }
        });
    }

    if (filterForm) filterForm.addEventListener('submit', e => { e.preventDefault(); loadReceipts(1); });
    if (searchInput) searchInput.addEventListener('input', () => { clearTimeout(searchTimer); searchTimer = setTimeout(() => loadReceipts(1), 250); });
    [branchFilter, officerFilter, methodFilter, statusFilter, fromInput, toInput].forEach(el => el?.addEventListener('change', () => loadReceipts(1)));
    if (resetBtn) resetBtn.addEventListener('click', () => {
        if (searchInput) searchInput.value = '';
        if (branchFilter) branchFilter.value = '';
        if (officerFilter) officerFilter.value = '';
        if (methodFilter) methodFilter.value = '';
        if (statusFilter) statusFilter.value = '';
        if (fromInput) fromInput.value = '';
        if (toInput) toInput.value = '';
        loadReceipts(1);
    });

    if (pageButtons) {
        pageButtons.addEventListener('click', e => {
            const btn = e.target.closest('.cr-page-btn');
            if (!btn || btn.disabled) return;
            loadReceipts(parseInt(btn.dataset.page || '1', 10));
        });
    }
})();
