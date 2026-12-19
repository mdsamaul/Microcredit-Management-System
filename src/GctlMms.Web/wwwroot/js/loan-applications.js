(function () {
    'use strict';

    const cfg = window.__loanAppConfig || { canApply: false, canApprove: false, canDisburse: false, currentPage: 1, pageSize: 15, isBranchLocked: false };
    let currentPage = cfg.currentPage || 1;
    let searchTimer = null;

    const filterForm = document.getElementById('loan-filter-form');
    const searchInput = document.getElementById('loan-search-input');
    const fromInput = document.getElementById('loan-from-input');
    const toInput = document.getElementById('loan-to-input');
    const branchFilter = document.getElementById('loan-branch-filter');
    const productFilter = document.getElementById('loan-product-filter');
    const statusFilter = document.getElementById('loan-status-filter');
    const resetBtn = document.getElementById('loan-reset-btn');
    const loadingBar = document.getElementById('loan-loading-bar');
    const tbody = document.getElementById('loan-table-body');
    const totalBadge = document.getElementById('loan-total-badge');
    const pageInfo = document.getElementById('loan-page-info');
    const pageButtons = document.getElementById('loan-page-buttons');
    const alertHost = document.getElementById('loan-alert-host');

    function escapeHtml(str) {
        if (str === null || str === undefined) return '';
        return String(str).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/'/g, '&#39;');
    }

    function fmtMoney(v) {
        return '\u09F3 ' + Number(v || 0).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    }

    function getAntiForgeryToken() {
        const input = document.querySelector('#loan-antiforgery-form input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function showAlert(type, msg) {
        if (!alertHost) return;
        alertHost.innerHTML = `<div class="alert alert-${type} alert-dismissible fade show py-2 small">${escapeHtml(msg)}<button type="button" class="btn-close" data-bs-dismiss="alert"></button></div>`;
    }

    async function loadApplications(page) {
        currentPage = page || 1;
        const params = new URLSearchParams({ page: String(currentPage), pageSize: String(cfg.pageSize || 15) });
        if (searchInput && searchInput.value.trim()) params.set('search', searchInput.value.trim());
        if (fromInput && fromInput.value) params.set('fromDate', fromInput.value);
        if (toInput && toInput.value) params.set('toDate', toInput.value);
        if (branchFilter && branchFilter.value) params.set('branchId', branchFilter.value);
        if (productFilter && productFilter.value) params.set('loanProductId', productFilter.value);
        if (statusFilter && statusFilter.value !== '') params.set('status', statusFilter.value);

        if (loadingBar) loadingBar.classList.remove('d-none');
        try {
            const resp = await fetch(`/LoansMvc/ListJson?${params.toString()}`, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (!resp.ok) throw new Error(`Failed to load loan applications (HTTP ${resp.status}).`);
            const data = await resp.json();
            renderTable(data);
        } catch (err) {
            showAlert('danger', err.message || 'Unable to load loan applications.');
        } finally {
            if (loadingBar) loadingBar.classList.add('d-none');
        }
    }

    function renderTable(data) {
        if (totalBadge) totalBadge.textContent = String(data.totalCount ?? 0);
        const items = data.items || [];
        const token = getAntiForgeryToken();

        if (tbody) {
            if (items.length === 0) {
                tbody.innerHTML = '<tr><td colspan="9" class="text-center text-muted py-4">No loan applications match your filter.</td></tr>';
            } else {
                tbody.innerHTML = items.map(l => {
                    const amount = l.approvedAmount > 0 ? l.approvedAmount : l.requestedAmount;
                    let actions = `<button type="button" class="btn btn-outline-primary btn-sm loan-view-btn" data-id="${escapeHtml(l.id)}" title="Application Details"><i class="fa-solid fa-eye"></i></button>`;

                    if (cfg.canApply && (l.status === 'Pending' || l.status === 'Returned')) {
                        actions += ` <form action="/LoansMvc/Verify/${encodeURIComponent(l.id)}" method="post" class="d-inline"><input type="hidden" name="__RequestVerificationToken" value="${escapeHtml(token)}" /><input type="hidden" name="recommendedAmount" value="${l.requestedAmount}" /><button type="submit" class="btn btn-info btn-sm text-white">Verify</button></form>`;
                    }
                    if (cfg.canApprove && (l.status === 'Pending' || l.status === 'Verified')) {
                        actions += ` <form action="/LoansMvc/Approve/${encodeURIComponent(l.id)}" method="post" class="d-inline"><input type="hidden" name="__RequestVerificationToken" value="${escapeHtml(token)}" /><button type="submit" class="btn btn-primary btn-sm">Approve</button></form>`;
                    }
                    if (cfg.canDisburse && l.status === 'Approved') {
                        actions += ` <form action="/LoansMvc/Disburse/${encodeURIComponent(l.id)}" method="post" class="d-inline"><input type="hidden" name="__RequestVerificationToken" value="${escapeHtml(token)}" /><button type="submit" class="btn btn-success btn-sm">Disburse Now</button></form>`;
                    }
                    if (l.status === 'Active' || l.status === 'Closed') {
                        actions += ` <a href="/LoansMvc/Schedule/${encodeURIComponent(l.id)}" class="btn btn-outline-navy btn-sm">Schedule</a>`;
                        actions += ` <a href="/LoansMvc/Closing/${encodeURIComponent(l.id)}" class="btn btn-outline-secondary btn-sm">${l.status === 'Closed' ? 'Certificate' : 'Close Loan'}</a>`;
                    }

                    return `
                        <tr>
                            <td><code>${escapeHtml(l.loanCode)}</code></td>
                            <td><div class="fw-semibold">${escapeHtml(l.memberName)}</div><div class="xsmall text-muted">${escapeHtml(l.memberCode)}</div></td>
                            <td class="small">${escapeHtml(l.branchName)}</td>
                            <td class="small">${escapeHtml(l.productName)}</td>
                            <td class="num-col fw-semibold">${escapeHtml(fmtMoney(amount))}</td>
                            <td class="small">${l.annualInterestRate}% ${escapeHtml(l.interestMethod)} &bull; ${escapeHtml(l.repaymentMethod)} &bull; ${l.installmentCount} ${escapeHtml(l.frequency)}</td>
                            <td class="small">${escapeHtml(l.applicationDate)}</td>
                            <td><span class="badge bg-primary-subtle text-primary">${escapeHtml(l.status)}</span></td>
                            <td class="d-flex flex-wrap gap-1">${actions}</td>
                        </tr>`;
                }).join('');
            }
        }

        const page = data.page || 1;
        const totalPages = data.totalPages || 1;
        if (pageInfo) pageInfo.textContent = `Page ${page} of ${totalPages} (${data.totalCount ?? 0} total)`;
        if (pageButtons) {
            pageButtons.innerHTML = `
                <button type="button" class="btn btn-outline-secondary loan-page-btn" data-page="${page - 1}" ${page <= 1 ? 'disabled' : ''}><i class="fa-solid fa-chevron-left"></i> Prev</button>
                <button type="button" class="btn btn-outline-secondary loan-page-btn" data-page="${page + 1}" ${page >= totalPages ? 'disabled' : ''}>Next <i class="fa-solid fa-chevron-right"></i></button>`;
        }
    }

    async function openDetailsModal(id) {
        const modalEl = document.getElementById('loanDetailsModal');
        if (!modalEl) return;
        const loading = document.getElementById('ld-loading');
        const errEl = document.getElementById('ld-error');
        const content = document.getElementById('ld-content');

        loading.classList.remove('d-none');
        errEl.classList.add('d-none');
        content.classList.add('d-none');
        bootstrap.Modal.getOrCreateInstance(modalEl).show();

        try {
            const resp = await fetch(`/LoansMvc/Details?id=${encodeURIComponent(id)}`);
            if (!resp.ok) {
                const body = await resp.json().catch(() => ({}));
                throw new Error(body.message || `Failed to load details (HTTP ${resp.status}).`);
            }
            const d = await resp.json();
            document.getElementById('ld-code').textContent = d.loanCode;
            document.getElementById('ld-member').textContent = `${d.memberName} (${d.memberCode})`;
            document.getElementById('ld-branch').textContent = d.branchName;
            document.getElementById('ld-product').textContent = `${d.productName} (${d.productCode})`;
            document.getElementById('ld-req').textContent = fmtMoney(d.requestedAmount);
            document.getElementById('ld-rec').textContent = d.recommendedAmount ? fmtMoney(d.recommendedAmount) : '-';
            document.getElementById('ld-app').textContent = d.approvedAmount > 0 ? fmtMoney(d.approvedAmount) : '-';
            document.getElementById('ld-status').textContent = d.status;
            document.getElementById('ld-terms').textContent = `${d.annualInterestRate}% ${d.interestMethod} / ${d.repaymentMethod} / ${d.installmentCount} ${d.frequency}`;
            document.getElementById('ld-purpose').textContent = d.purpose;
            document.getElementById('ld-p-int').textContent = fmtMoney(d.previewTotalInterest);
            document.getElementById('ld-p-tot').textContent = fmtMoney(d.previewTotalPayable);
            document.getElementById('ld-p-first').textContent = fmtMoney(d.previewFirstInstallment);
            document.getElementById('ld-p-final').textContent = fmtMoney(d.previewFinalInstallment);

            const histBody = document.getElementById('ld-history-body');
            const hist = d.history || [];
            histBody.innerHTML = hist.length === 0
                ? '<tr><td colspan="5" class="text-center text-muted">No history records.</td></tr>'
                : hist.map(h => `
                    <tr>
                        <td><span class="badge bg-light text-dark border">${escapeHtml(h.stage)}</span></td>
                        <td>${escapeHtml(h.actorName)}</td>
                        <td class="small">${escapeHtml(h.actorRole)}</td>
                        <td class="num-col">${h.amount ? escapeHtml(fmtMoney(h.amount)) : '-'}</td>
                        <td class="small">${escapeHtml(h.remarks || '-')}</td>
                    </tr>`).join('');

            content.classList.remove('d-none');
        } catch (err) {
            errEl.textContent = err.message;
            errEl.classList.remove('d-none');
        } finally {
            loading.classList.add('d-none');
        }
    }

    if (filterForm) filterForm.addEventListener('submit', e => { e.preventDefault(); loadApplications(1); });
    if (searchInput) searchInput.addEventListener('input', () => { clearTimeout(searchTimer); searchTimer = setTimeout(() => loadApplications(1), 250); });
    [fromInput, toInput, branchFilter, productFilter, statusFilter].forEach(el => {
        if (el) el.addEventListener('change', () => loadApplications(1));
    });
    if (resetBtn) {
        resetBtn.addEventListener('click', () => {
            if (searchInput) searchInput.value = '';
            if (fromInput) fromInput.value = '';
            if (toInput) toInput.value = '';
            if (branchFilter && !cfg.isBranchLocked) branchFilter.value = '';
            if (productFilter) productFilter.value = '';
            if (statusFilter) statusFilter.value = '';
            loadApplications(1);
        });
    }
    if (pageButtons) {
        pageButtons.addEventListener('click', e => {
            const btn = e.target.closest('.loan-page-btn');
            if (!btn || btn.disabled) return;
            loadApplications(parseInt(btn.dataset.page || '1', 10));
        });
    }
    if (tbody) {
        tbody.addEventListener('click', e => {
            const viewBtn = e.target.closest('.loan-view-btn');
            if (viewBtn) openDetailsModal(viewBtn.dataset.id);
        });
    }
})();
