(function () {
    'use strict';

    const cfg = window.__loanProductConfig || { canManage: false, currentPage: 1, pageSize: 10 };
    let currentPage = cfg.currentPage || 1;
    let searchTimer = null;

    const filterForm = document.getElementById('prd-filter-form');
    const searchInput = document.getElementById('prd-search-input');
    const statusFilter = document.getElementById('prd-status-filter');
    const resetBtn = document.getElementById('prd-reset-btn');
    const loadingBar = document.getElementById('prd-loading-bar');
    const tbody = document.getElementById('prd-table-body');
    const countBadge = document.getElementById('prd-count-badge');
    const pageInfo = document.getElementById('prd-page-info');
    const pageButtons = document.getElementById('prd-page-buttons');
    const alertHost = document.getElementById('prd-alert-host');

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

    async function loadProducts(page) {
        currentPage = page || 1;
        const params = new URLSearchParams({ page: String(currentPage), pageSize: String(cfg.pageSize || 10) });
        if (searchInput && searchInput.value.trim()) params.set('search', searchInput.value.trim());
        if (statusFilter && statusFilter.value !== '') params.set('isActive', statusFilter.value);

        if (loadingBar) loadingBar.classList.remove('d-none');
        try {
            const resp = await fetch(`/GroupsMvc/LoanProductsJson?${params.toString()}`, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (!resp.ok) throw new Error(`Failed to load loan products (HTTP ${resp.status}).`);
            const data = await resp.json();
            renderProducts(data);
        } catch (err) {
            showAlert('danger', err.message || 'Unable to load loan products.');
        } finally {
            if (loadingBar) loadingBar.classList.add('d-none');
        }
    }

    function freqUnit(freq) {
        if (freq === 0 || freq === 'Weekly') return 'weeks';
        if (freq === 2 || freq === 'Daily') return 'days';
        return 'months';
    }

    function imLabel(im) { return im === 0 ? 'Flat' : 'Declining'; }
    function rmLabel(rm) { return rm === 1 ? 'EqualPrincipal' : 'Emi'; }

    function renderProducts(data) {
        if (countBadge) countBadge.textContent = String(data.totalCount ?? 0);
        const items = data.items || [];

        if (tbody) {
            if (items.length === 0) {
                tbody.innerHTML = '<tr><td colspan="10" class="text-center text-muted py-4">No loan products match your filter.</td></tr>';
            } else {
                tbody.innerHTML = items.map(p => {
                    const pJson = escapeHtml(JSON.stringify({
                        id: p.id, code: p.code, name: p.nameEn, nameBn: p.nameBn,
                        min: p.minAmount, max: p.maxAmount, rate: p.defaultInterestRate,
                        im: p.defaultInterestMethod, rm: p.defaultRepaymentMethod, freq: p.defaultFrequency,
                        inst: p.defaultInstallments, fee: p.processingFeePercent, ins: p.insurancePercent, active: p.isActive,
                        grpEligible: p.isGroupLoanEligible, minGrp: p.minGroupSize, grpMax: p.groupMaxAmount,
                        grpGuar: p.requireGroupGuarantee, minSav: p.minSavingsPercent
                    }));
                    const bnSub = p.nameBn && p.nameBn !== p.nameEn ? `<div class="xsmall text-muted">${escapeHtml(p.nameBn)}</div>` : '';
                    const editBtn = cfg.canManage ? `<button type="button" class="btn btn-outline-navy btn-xs prd-edit-btn" data-prod="${pJson}">Edit</button>` : '';
                    return `
                        <tr>
                            <td><code>${escapeHtml(p.code)}</code></td>
                            <td><div class="fw-semibold">${escapeHtml(p.nameEn)}</div>${bnSub}</td>
                            <td class="small">\u09F3 ${Number(p.minAmount).toLocaleString()} &ndash; \u09F3 ${Number(p.maxAmount).toLocaleString()}</td>
                            <td>${p.defaultInterestRate}%</td>
                            <td class="xsmall">${imLabel(p.defaultInterestMethod)} / ${rmLabel(p.defaultRepaymentMethod)}</td>
                            <td class="small">${p.defaultInstallments} ${freqUnit(p.defaultFrequency)}</td>
                            <td class="small">${p.processingFeePercent}% / ${p.insurancePercent}%</td>
                            <td class="num-col">${fmtMoney(p.sampleFirstInstallment)}<div class="xsmall text-muted">on \u09F3 ${Number(p.minAmount).toLocaleString()}</div></td>
                            <td><span class="status-badge ${p.isActive ? 'badge-active' : 'badge-rejected'}">${p.isActive ? 'Active' : 'Inactive'}</span></td>
                            <td class="text-nowrap text-end">
                                <button type="button" class="btn btn-outline-primary btn-xs prd-view-btn" data-id="${escapeHtml(p.id)}">View</button>
                                ${editBtn}
                            </td>
                        </tr>`;
                }).join('');
            }
        }

        const page = data.page || 1;
        const totalPages = data.totalPages || 1;
        if (pageInfo) pageInfo.textContent = `Page ${page} of ${totalPages} (${data.totalCount ?? 0} total)`;
        if (pageButtons) {
            pageButtons.innerHTML = `
                <button type="button" class="btn btn-outline-secondary prd-page-btn" data-page="${page - 1}" ${page <= 1 ? 'disabled' : ''}><i class="fa-solid fa-chevron-left"></i> Prev</button>
                <button type="button" class="btn btn-outline-secondary prd-page-btn" data-page="${page + 1}" ${page >= totalPages ? 'disabled' : ''}>Next <i class="fa-solid fa-chevron-right"></i></button>`;
        }
    }

    async function updateServerPreview() {
        const P = +document.getElementById('pf-min').value || 0;
        const maxA = +document.getElementById('pf-max').value || 0;
        const rate = +document.getElementById('pf-rate').value || 0;
        const im = +document.getElementById('pf-im').value;
        const rm = +document.getElementById('pf-rm').value;
        const freq = +document.getElementById('pf-freq').value;
        const n = Math.max(1, +document.getElementById('pf-inst').value || 1);
        const prev = document.getElementById('pf-prev');
        if (!prev) return;
        if (P <= 0 || maxA < P) {
            prev.textContent = 'Max amount must be greater than or equal to min amount.';
            return;
        }
        try {
            const nextMonth = new Date();
            nextMonth.setMonth(nextMonth.getMonth() + 1);
            const firstDate = nextMonth.toISOString().slice(0, 10);
            const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';
            const headers = { 'Content-Type': 'application/json', 'X-Requested-With': 'XMLHttpRequest' };
            if (token) headers['RequestVerificationToken'] = token;

            const resp = await fetch('/LoansMvc/SimulateSchedule', {
                method: 'POST',
                headers,
                body: JSON.stringify({
                    principal: P,
                    annualInterestRate: rate,
                    installments: n,
                    interestMethod: im,
                    repaymentMethod: rm,
                    frequency: freq,
                    firstInstallmentDate: firstDate
                })
            });
            if (!resp.ok) {
                prev.textContent = 'Invalid schedule parameters.';
                return;
            }
            const res = await resp.json();
            prev.innerHTML = `Server Preview on ${fmtMoney(P)}: 1st installment <strong>${fmtMoney(res.firstInstallment)}</strong> &times; ${n} (${freqUnit(freq)}) &bull; Total interest ${fmtMoney(res.totalInterest)}`;
        } catch {
            prev.textContent = 'Preview unavailable.';
        }
    }

    function openProdModal(p) {
        document.getElementById('pf-title').textContent = p ? `Edit Loan Product (${p.code})` : 'New Loan Product';
        document.getElementById('pf-id').value = p ? p.id : '';
        const codeInput = document.getElementById('pf-code');
        codeInput.value = p ? (p.code || '') : '';
        codeInput.readOnly = Boolean(p);
        document.getElementById('pf-name').value = p ? p.name : '';
        document.getElementById('pf-name-bn').value = p ? (p.nameBn || '') : '';
        document.getElementById('pf-min').value = p ? p.min : 5000;
        document.getElementById('pf-max').value = p ? p.max : 50000;
        document.getElementById('pf-rate').value = p ? p.rate : 20;
        document.getElementById('pf-im').value = p ? String(p.im) : '1';
        document.getElementById('pf-rm').value = p ? String(p.rm) : '0';
        document.getElementById('pf-freq').value = p ? String(p.freq) : '1';
        document.getElementById('pf-inst').value = p ? p.inst : 12;
        document.getElementById('pf-fee').value = p ? p.fee : 1;
        document.getElementById('pf-ins').value = p ? p.ins : 0.5;
        document.getElementById('pf-active').value = p ? (p.active ? 'true' : 'false') : 'true';
        document.getElementById('pf-grp-elig').value = p ? (p.grpEligible !== false ? 'true' : 'false') : 'true';
        document.getElementById('pf-min-grp').value = p ? (p.minGrp ?? 2) : 2;
        document.getElementById('pf-grp-max').value = p && p.grpMax != null ? p.grpMax : '';
        document.getElementById('pf-grp-guar').value = p ? (p.grpGuar !== false ? 'true' : 'false') : 'true';
        document.getElementById('pf-min-sav').value = p ? (p.minSav ?? 0) : 0;
        updateServerPreview();
        bootstrap.Modal.getOrCreateInstance(document.getElementById('prdModal')).show();
    }

    async function openDetailsModal(id) {
        const modalEl = document.getElementById('prdDetailsModal');
        if (!modalEl) return;
        const loading = document.getElementById('pd-loading');
        const content = document.getElementById('pd-content');
        loading.classList.remove('d-none');
        content.classList.add('d-none');
        bootstrap.Modal.getOrCreateInstance(modalEl).show();

        try {
            const resp = await fetch(`/GroupsMvc/LoanProductDetails?id=${encodeURIComponent(id)}`);
            if (!resp.ok) throw new Error('Unable to load product details.');
            const d = await resp.json();
            document.getElementById('pd-code').textContent = d.code;
            document.getElementById('pd-name-en').textContent = d.nameEn;
            document.getElementById('pd-name-bn').textContent = d.nameBn || '-';
            document.getElementById('pd-range').textContent = `${fmtMoney(d.minAmount)} - ${fmtMoney(d.maxAmount)}`;
            document.getElementById('pd-rate').textContent = `${d.defaultInterestRate}% (${imLabel(d.defaultInterestMethod)})`;
            document.getElementById('pd-term').textContent = `${rmLabel(d.defaultRepaymentMethod)} / ${d.defaultInstallments} ${freqUnit(d.defaultFrequency)}`;
            document.getElementById('pd-fees').textContent = `${d.processingFeePercent}% / ${d.insurancePercent}%`;
            document.getElementById('pd-sample').textContent = fmtMoney(d.sampleFirstInstallment);
            document.getElementById('pd-refs').textContent = String(d.referencedLoanCount ?? 0);
            content.classList.remove('d-none');
        } catch (err) {
            showAlert('danger', err.message);
        } finally {
            loading.classList.add('d-none');
        }
    }

    document.querySelectorAll('.pf-in').forEach(i => i.addEventListener('input', updateServerPreview));
    document.getElementById('prd-add-btn')?.addEventListener('click', () => openProdModal(null));

    if (filterForm) filterForm.addEventListener('submit', e => { e.preventDefault(); loadProducts(1); });
    if (searchInput) searchInput.addEventListener('input', () => { clearTimeout(searchTimer); searchTimer = setTimeout(() => loadProducts(1), 250); });
    if (statusFilter) statusFilter.addEventListener('change', () => loadProducts(1));
    if (resetBtn) resetBtn.addEventListener('click', () => { if (searchInput) searchInput.value = ''; if (statusFilter) statusFilter.value = ''; loadProducts(1); });

    if (pageButtons) {
        pageButtons.addEventListener('click', e => {
            const btn = e.target.closest('.prd-page-btn');
            if (!btn || btn.disabled) return;
            loadProducts(parseInt(btn.dataset.page || '1', 10));
        });
    }

    if (tbody) {
        tbody.addEventListener('click', e => {
            const editBtn = e.target.closest('.prd-edit-btn');
            if (editBtn) { openProdModal(JSON.parse(editBtn.dataset.prod)); return; }
            const viewBtn = e.target.closest('.prd-view-btn');
            if (viewBtn) openDetailsModal(viewBtn.dataset.id);
        });
    }
})();
