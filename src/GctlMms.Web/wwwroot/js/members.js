(function () {
    'use strict';

    const cfg = window.__memberConfig || { canEdit: false, canVerify: false, currentPage: 1, pageSize: 15, isBranchLocked: false };
    let currentPage = cfg.currentPage || 1;
    let searchTimer = null;

    const filterForm = document.getElementById('member-filter-form');
    const searchInput = document.getElementById('member-search-input');
    const branchFilter = document.getElementById('member-branch-filter');
    const samityFilter = document.getElementById('member-samity-filter');
    const statusFilter = document.getElementById('member-status-filter');
    const verifyFilter = document.getElementById('member-verify-filter');
    const resetBtn = document.getElementById('member-reset-btn');
    const loadingBar = document.getElementById('member-loading-bar');
    const tbody = document.getElementById('member-table-body');
    const totalBadge = document.getElementById('member-total-badge');
    const pageInfo = document.getElementById('member-page-info');
    const pageButtons = document.getElementById('member-page-buttons');
    const alertHost = document.getElementById('member-alert-host');
    const exportBtn = document.getElementById('member-export-btn');

    function escapeHtml(str) {
        if (str === null || str === undefined) return '';
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    function formatMoney(val) {
        const num = Number(val || 0);
        return '\u09F3 ' + num.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    }

    function getAntiForgeryToken() {
        const input = document.querySelector('#member-antiforgery-form input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function showAlert(type, message) {
        if (!alertHost) return;
        alertHost.innerHTML = `
            <div class="alert alert-${type} alert-dismissible fade show py-2 small" role="alert">
                ${escapeHtml(message)}
                <button type="button" class="btn-close" data-bs-dismiss="alert" aria-label="Close"></button>
            </div>`;
    }

    function buildFilterParams(page) {
        const params = new URLSearchParams({
            page: String(page || 1),
            pageSize: String(cfg.pageSize || 15)
        });
        if (searchInput && searchInput.value.trim()) params.set('search', searchInput.value.trim());
        if (branchFilter && branchFilter.value) params.set('branchId', branchFilter.value);
        if (samityFilter && samityFilter.value) params.set('samityId', samityFilter.value);
        if (statusFilter && statusFilter.value !== '') params.set('status', statusFilter.value);
        if (verifyFilter && verifyFilter.value !== '') params.set('verificationStatus', verifyFilter.value);
        return params;
    }

    async function loadMembers(page) {
        currentPage = page || 1;
        const params = buildFilterParams(currentPage);

        if (exportBtn) {
            exportBtn.href = `/MembersMvc/ExportCsv?${params.toString()}`;
        }

        if (loadingBar) loadingBar.classList.remove('d-none');

        try {
            const resp = await fetch(`/MembersMvc/ListJson?${params.toString()}`, {
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (!resp.ok) throw new Error(`Failed to load members (HTTP ${resp.status}).`);
            const data = await resp.json();
            renderMembers(data);
        } catch (err) {
            showAlert('danger', err.message || 'Unable to load members.');
        } finally {
            if (loadingBar) loadingBar.classList.add('d-none');
        }
    }

    function renderMembers(data) {
        if (totalBadge) totalBadge.textContent = String(data.totalCount ?? 0);

        const items = data.items || [];
        if (tbody) {
            if (items.length === 0) {
                tbody.innerHTML = '<tr><td colspan="8" class="text-center text-muted py-4">No records found.</td></tr>';
            } else {
                const token = getAntiForgeryToken();
                tbody.innerHTML = items.map(m => {
                    const parts = (m.fullName || '').trim().split(/\s+/).filter(Boolean).slice(0, 2);
                    const initials = parts.map(p => p[0].toUpperCase()).join('');
                    const avatar = m.photoBase64
                        ? `<img src="${escapeHtml(m.photoBase64)}" class="member-avatar-sm" alt="" />`
                        : `<div class="member-avatar-sm">${escapeHtml(initials)}</div>`;

                    const bnPart = m.fullNameBn ? ` <span class="text-muted small">(${escapeHtml(m.fullNameBn)})</span>` : '';
                    const samityPart = m.samityName ? ` &bull; <i class="fa-solid fa-people-group me-1"></i>${escapeHtml(m.samityName)}` : '';
                    const verifyBadge = `<span class="status-badge ${m.verificationStatus === 'Verified' ? 'badge-verified' : 'badge-pending'}">${escapeHtml(m.verificationStatus)}</span>`;
                    const statusBadge = `<span class="status-badge ${m.status === 'Active' ? 'badge-active' : 'badge-inactive'}">&bull; ${escapeHtml(m.status)}</span>`;

                    const editBtn = cfg.canEdit ? `
                        <button type="button" class="btn btn-outline-primary btn-edit-member" title="Edit Member"
                                data-id="${escapeHtml(m.id)}"
                                data-code="${escapeHtml(m.memberCode)}"
                                data-branch="${escapeHtml(m.branchId)}"
                                data-name="${escapeHtml(m.fullName)}"
                                data-name-bn="${escapeHtml(m.fullNameBn || '')}"
                                data-father="${escapeHtml(m.fatherOrSpouseName || '')}"
                                data-dob="${escapeHtml(m.dateOfBirth || '')}"
                                data-gender="${escapeHtml(m.gender || 'Female')}"
                                data-occupation="${escapeHtml(m.occupation || '')}"
                                data-income="${escapeHtml(m.monthlyIncome ?? 0)}"
                                data-phone="${escapeHtml(m.phone || '')}"
                                data-email="${escapeHtml(m.email || '')}"
                                data-present="${escapeHtml(m.presentAddress || '')}"
                                data-permanent="${escapeHtml(m.permanentAddress || '')}"
                                data-nid="${escapeHtml(m.nidNumber || '')}"
                                data-nid-verified="${m.nidVerified ? 'true' : 'false'}"
                                data-nominee-name="${escapeHtml(m.nomineeName || '')}"
                                data-nominee-relation="${escapeHtml(m.nomineeRelation || '')}"
                                data-nominee-phone="${escapeHtml(m.nomineePhone || '')}"
                                data-rowversion="${escapeHtml(m.rowVersionBase64 || '')}">
                            <i class="fa-solid fa-pen-to-square"></i>
                        </button>` : '';

                    const verifyBtn = (cfg.canVerify && m.verificationStatus !== 'Verified') ? `
                        <form action="/MembersMvc/VerifyKyc/${escapeHtml(m.id)}" method="post" class="d-inline">
                            <input type="hidden" name="__RequestVerificationToken" value="${escapeHtml(token)}" />
                            <button type="submit" class="btn btn-outline-success" title="Verify &amp; Activate">
                                <i class="fa-solid fa-check"></i>
                            </button>
                        </form>` : '';

                    return `
                        <tr>
                            <td>
                                <div class="d-flex align-items-center gap-2">
                                    ${avatar}
                                    <div>
                                        <div class="fw-semibold">${escapeHtml(m.fullName)}${bnPart}</div>
                                        <div class="xsmall text-muted"><code>${escapeHtml(m.memberCode)}</code> &bull; Joined ${escapeHtml(m.registrationDate)}${samityPart}</div>
                                    </div>
                                </div>
                            </td>
                            <td class="small">${escapeHtml(m.branchName)}</td>
                            <td class="small"><div>${escapeHtml(m.phone)}</div><div class="xsmall text-muted">NID: ${escapeHtml(m.nidNumber)}</div></td>
                            <td>${verifyBadge}</td>
                            <td>${statusBadge}</td>
                            <td class="num-col fw-semibold">${m.activeLoanCount ?? 0}</td>
                            <td class="num-col fw-semibold text-success">${escapeHtml(formatMoney(m.savingsBalance))}</td>
                            <td class="text-end">
                                <div class="btn-group btn-group-sm">
                                    <a href="/MembersMvc/Details/${encodeURIComponent(m.id)}" class="btn btn-outline-navy" title="View Profile">
                                        <i class="fa-solid fa-eye"></i>
                                    </a>
                                    ${editBtn}
                                    ${verifyBtn}
                                    <a href="/MembersMvc/Status" class="btn btn-outline-secondary" title="Status">
                                        <i class="fa-solid fa-toggle-on"></i>
                                    </a>
                                </div>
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
                <button type="button" class="btn btn-outline-secondary member-page-btn" data-page="${page - 1}" ${page <= 1 ? 'disabled' : ''}>
                    <i class="fa-solid fa-chevron-left"></i> Prev
                </button>
                <button type="button" class="btn btn-outline-secondary member-page-btn" data-page="${page + 1}" ${page >= totalPages ? 'disabled' : ''}>
                    Next <i class="fa-solid fa-chevron-right"></i>
                </button>`;
        }
    }

    function openEditModal(btn) {
        const modalEl = document.getElementById('editMemberModal');
        if (!modalEl) return;

        document.getElementById('em-id').value = btn.dataset.id || '';
        document.getElementById('em-code-badge').textContent = btn.dataset.code || '';
        document.getElementById('em-branch').value = btn.dataset.branch || '';
        document.getElementById('em-name').value = btn.dataset.name || '';
        document.getElementById('em-name-bn').value = btn.dataset.nameBn || '';
        document.getElementById('em-father').value = btn.dataset.father || '';
        document.getElementById('em-dob').value = btn.dataset.dob || '';
        document.getElementById('em-gender').value = btn.dataset.gender || 'Female';
        document.getElementById('em-occupation').value = btn.dataset.occupation || '';
        document.getElementById('em-income').value = btn.dataset.income || '0';
        document.getElementById('em-phone').value = btn.dataset.phone || '';
        document.getElementById('em-email').value = btn.dataset.email || '';
        document.getElementById('em-present').value = btn.dataset.present || '';
        document.getElementById('em-permanent').value = btn.dataset.permanent || '';
        document.getElementById('em-nid').value = btn.dataset.nid || '';
        document.getElementById('em-nid-verified').checked = btn.dataset.nidVerified === 'true';
        document.getElementById('em-nominee-name').value = btn.dataset.nomineeName || '';
        document.getElementById('em-nominee-relation').value = btn.dataset.nomineeRelation || '';
        document.getElementById('em-nominee-phone').value = btn.dataset.nomineePhone || '';
        const rvEl = document.getElementById('em-rowversion');
        if (rvEl) rvEl.value = btn.dataset.rowversion || '';
        const phEl = document.getElementById('em-photo-b64');
        if (phEl) phEl.value = '';
        const phIn = document.getElementById('em-photo-input');
        if (phIn) phIn.value = '';

        bootstrap.Modal.getOrCreateInstance(modalEl).show();
    }

    const emPhotoInput = document.getElementById('em-photo-input');
    if (emPhotoInput) {
        emPhotoInput.addEventListener('change', function (ev) {
            const f = ev.target.files && ev.target.files[0];
            const hidden = document.getElementById('em-photo-b64');
            if (!f) { if (hidden) hidden.value = ''; return; }
            const reader = new FileReader();
            reader.onload = function () { if (hidden) hidden.value = reader.result || ''; };
            reader.readAsDataURL(f);
        });
    }

    if (filterForm) {
        filterForm.addEventListener('submit', function (e) {
            e.preventDefault();
            loadMembers(1);
        });
    }

    if (searchInput) {
        searchInput.addEventListener('input', function () {
            window.clearTimeout(searchTimer);
            searchTimer = window.setTimeout(() => loadMembers(1), 250);
        });
    }

    [branchFilter, samityFilter, statusFilter, verifyFilter].forEach(el => {
        if (el) el.addEventListener('change', () => loadMembers(1));
    });

    if (resetBtn) {
        resetBtn.addEventListener('click', function () {
            if (searchInput) searchInput.value = '';
            if (branchFilter && !cfg.isBranchLocked) branchFilter.value = '';
            if (samityFilter) samityFilter.value = '';
            if (statusFilter) statusFilter.value = '';
            if (verifyFilter) verifyFilter.value = '';
            loadMembers(1);
        });
    }

    if (pageButtons) {
        pageButtons.addEventListener('click', function (e) {
            const btn = e.target.closest('.member-page-btn');
            if (!btn || btn.disabled) return;
            const targetPage = parseInt(btn.dataset.page || '1', 10);
            if (!Number.isNaN(targetPage) && targetPage >= 1) loadMembers(targetPage);
        });
    }

    if (tbody) {
        tbody.addEventListener('click', function (e) {
            const editBtn = e.target.closest('.btn-edit-member');
            if (editBtn) openEditModal(editBtn);
        });
    }
})();
