(function () {
    'use strict';

    const cfg = window.__branchConfig || { canEdit: false, currentPage: 1, pageSize: 10 };
    let currentPage = cfg.currentPage || 1;
    let searchTimer = null;

    const searchInput = document.getElementById('branch-search-input');
    const statusFilter = document.getElementById('branch-status-filter');
    const resetBtn = document.getElementById('branch-reset-btn');
    const filterForm = document.getElementById('branch-filter-form');
    const loadingBar = document.getElementById('branch-loading-bar');
    const tbody = document.getElementById('branch-table-body');
    const countBadge = document.getElementById('branch-count-badge');
    const pageInfo = document.getElementById('branch-page-info');
    const pageButtons = document.getElementById('branch-page-buttons');
    const alertHost = document.getElementById('branch-alert-host');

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

    function formatDate(dateStr) {
        if (!dateStr) return '-';
        const parts = String(dateStr).split('-');
        if (parts.length === 3) {
            return `${parts[2]}-${parts[1]}-${parts[0]}`;
        }
        return dateStr;
    }

    function showAlert(type, message) {
        if (!alertHost) return;
        alertHost.innerHTML = `
            <div class="alert alert-${type} alert-dismissible fade show py-2 small" role="alert">
                ${escapeHtml(message)}
                <button type="button" class="btn-close" data-bs-dismiss="alert" aria-label="Close"></button>
            </div>`;
    }

    function getAntiForgeryToken() {
        const input = document.querySelector('#branch-antiforgery-form input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    async function loadBranches(page) {
        currentPage = page || 1;
        const search = searchInput ? searchInput.value.trim() : '';
        const status = statusFilter ? statusFilter.value : '';

        const params = new URLSearchParams({
            page: String(currentPage),
            pageSize: String(cfg.pageSize || 10)
        });
        if (search) params.set('search', search);
        if (status) params.set('status', status);

        if (loadingBar) loadingBar.classList.remove('d-none');

        try {
            const resp = await fetch(`/BranchesMvc/ListJson?${params.toString()}`, {
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (!resp.ok) {
                throw new Error(`Failed to load branches (HTTP ${resp.status}).`);
            }
            const data = await resp.json();
            renderTable(data);
        } catch (err) {
            showAlert('danger', err.message || 'Unable to load branches.');
        } finally {
            if (loadingBar) loadingBar.classList.add('d-none');
        }
    }

    function renderTable(data) {
        if (countBadge) countBadge.textContent = String(data.totalCount ?? 0);

        const kpiTotal = document.getElementById('kpi-total-branches');
        const kpiActive = document.getElementById('kpi-active-branches');
        const kpiMembers = document.getElementById('kpi-total-members');
        const kpiPortfolio = document.getElementById('kpi-gross-portfolio');
        if (kpiTotal) kpiTotal.textContent = String(data.totalBranches ?? 0);
        if (kpiActive) kpiActive.textContent = String(data.activeBranches ?? 0);
        if (kpiMembers) kpiMembers.textContent = String(data.totalMembers ?? 0);
        if (kpiPortfolio) kpiPortfolio.textContent = formatMoney(data.grossPortfolio ?? 0);

        const items = data.items || [];
        if (tbody) {
            if (items.length === 0) {
                tbody.innerHTML = '<tr><td colspan="9" class="text-center text-muted py-4">No branches match your current filter.</td></tr>';
            } else {
                tbody.innerHTML = items.map(b => {
                    const statusBadge = b.isActive
                        ? '<span class="status-badge badge-active">Active</span>'
                        : '<span class="status-badge badge-inactive">Inactive</span>';

                    const editActions = cfg.canEdit ? `
                        <button type="button" class="btn btn-outline-secondary edit-branch-btn"
                                data-id="${escapeHtml(b.id)}"
                                data-code="${escapeHtml(b.branchCode)}"
                                data-name="${escapeHtml(b.nameEn)}"
                                data-namebn="${escapeHtml(b.nameBn)}"
                                data-manager="${escapeHtml(b.managerName)}"
                                data-phone="${escapeHtml(b.phone)}"
                                data-address="${escapeHtml(b.address)}"
                                data-active="${b.isActive ? 'true' : 'false'}"
                                title="Edit">
                            <i class="fa-solid fa-pen"></i>
                        </button>
                        <button type="button" class="btn ${b.isActive ? 'btn-outline-warning' : 'btn-outline-success'} toggle-branch-btn"
                                data-id="${escapeHtml(b.id)}"
                                data-code="${escapeHtml(b.branchCode)}"
                                data-name="${escapeHtml(b.nameEn)}"
                                data-next-active="${b.isActive ? 'false' : 'true'}"
                                title="${b.isActive ? 'Deactivate Branch' : 'Activate Branch'}">
                            <i class="fa-solid ${b.isActive ? 'fa-ban' : 'fa-check'}"></i>
                        </button>` : '';

                    return `
                        <tr>
                            <td>
                                <code>${escapeHtml(b.branchCode)}</code>
                                <span class="xsmall text-muted">(${escapeHtml(b.shortCode)})</span>
                            </td>
                            <td>
                                <div class="fw-semibold">${escapeHtml(b.nameEn)}</div>
                                <div class="xsmall text-muted">${escapeHtml(b.nameBn)} &bull; ${escapeHtml(b.address)}</div>
                            </td>
                            <td class="small">
                                <div>${escapeHtml(b.managerName)}</div>
                                <div class="xsmall text-muted">${b.phone ? escapeHtml(b.phone) : '-'}</div>
                            </td>
                            <td class="small">${escapeHtml(formatDate(b.openedDate))}</td>
                            <td class="num-col fw-semibold">${b.memberCount ?? 0}</td>
                            <td class="num-col fw-semibold text-navy">${escapeHtml(formatMoney(b.outstandingPortfolio))}</td>
                            <td class="num-col text-success">${escapeHtml(formatMoney(b.cashBalance))}</td>
                            <td>${statusBadge}</td>
                            <td>
                                <div class="btn-group btn-group-sm">
                                    <button type="button" class="btn btn-outline-primary view-branch-btn" data-id="${escapeHtml(b.id)}" title="Branch Details">
                                        <i class="fa-solid fa-eye"></i>
                                    </button>
                                    <a href="/MembersMvc/Index?branchId=${encodeURIComponent(b.id)}" class="btn btn-outline-navy" title="Filter Branch Members">
                                        <i class="fa-solid fa-filter"></i>
                                    </a>
                                    ${editActions}
                                </div>
                            </td>
                        </tr>`;
                }).join('');
            }
        }

        const page = data.page || 1;
        const totalPages = data.totalPages || 1;
        if (pageInfo) {
            pageInfo.textContent = `Page ${page} of ${totalPages} (${data.totalCount ?? 0} total)`;
        }
        if (pageButtons) {
            pageButtons.innerHTML = `
                <button type="button" class="btn btn-outline-secondary branch-page-btn" data-page="${page - 1}" ${page <= 1 ? 'disabled' : ''}>
                    <i class="fa-solid fa-chevron-left"></i> Prev
                </button>
                <button type="button" class="btn btn-outline-secondary branch-page-btn" data-page="${page + 1}" ${page >= totalPages ? 'disabled' : ''}>
                    Next <i class="fa-solid fa-chevron-right"></i>
                </button>`;
        }
    }

    async function openDetailsModal(branchId) {
        const modalEl = document.getElementById('branchDetailsModal');
        if (!modalEl) return;

        const loadingEl = document.getElementById('db-loading');
        const errorEl = document.getElementById('db-error');
        const contentEl = document.getElementById('db-content');

        if (loadingEl) loadingEl.classList.remove('d-none');
        if (errorEl) {
            errorEl.classList.add('d-none');
            errorEl.textContent = '';
        }
        if (contentEl) contentEl.classList.add('d-none');

        bootstrap.Modal.getOrCreateInstance(modalEl).show();

        try {
            const resp = await fetch(`/BranchesMvc/Details?id=${encodeURIComponent(branchId)}`, {
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (!resp.ok) {
                const errBody = await resp.json().catch(() => ({}));
                throw new Error(errBody.message || `Failed to load details (HTTP ${resp.status}).`);
            }
            const d = await resp.json();

            document.getElementById('db-code').textContent = d.branchCode || '';
            document.getElementById('db-name').textContent = d.nameEn || '';
            document.getElementById('db-namebn').textContent = d.nameBn || '';
            document.getElementById('db-shortcode').textContent = d.shortCode || '';
            document.getElementById('db-status').innerHTML = d.isActive
                ? '<span class="status-badge badge-active">Active</span>'
                : '<span class="status-badge badge-inactive">Inactive</span>';
            document.getElementById('db-manager').textContent = d.managerName || '-';
            document.getElementById('db-phone').textContent = d.phone || '-';
            document.getElementById('db-opened').textContent = formatDate(d.openedDate);
            document.getElementById('db-address').textContent = d.address || '-';
            document.getElementById('db-members').textContent = `${d.memberCount ?? 0} (${d.activeMemberCount ?? 0} active)`;
            document.getElementById('db-loans').textContent = String(d.activeLoanCount ?? 0);
            document.getElementById('db-savings-count').textContent = String(d.savingsAccountCount ?? 0);
            document.getElementById('db-cash').textContent = formatMoney(d.cashBalance ?? 0);

            const usersBody = document.getElementById('db-users-body');
            const users = d.assignedUsers || [];
            if (usersBody) {
                usersBody.innerHTML = users.length === 0
                    ? '<tr><td colspan="4" class="text-center text-muted">No users assigned to this branch.</td></tr>'
                    : users.map(u => `
                        <tr>
                            <td>${escapeHtml(u.fullName)}</td>
                            <td><code>${escapeHtml(u.userName)}</code></td>
                            <td>${escapeHtml(u.email || '-')}</td>
                            <td>${u.isActive ? '<span class="badge bg-success">Active</span>' : '<span class="badge bg-secondary">Inactive</span>'}</td>
                        </tr>`).join('');
            }

            if (contentEl) contentEl.classList.remove('d-none');
        } catch (err) {
            if (errorEl) {
                errorEl.textContent = err.message || 'Unable to load branch details.';
                errorEl.classList.remove('d-none');
            }
        } finally {
            if (loadingEl) loadingEl.classList.add('d-none');
        }
    }

    function openEditModal(btn) {
        const modalEl = document.getElementById('editBranchModal');
        if (!modalEl) return;

        document.getElementById('eb-id').value = btn.dataset.id || '';
        document.getElementById('eb-code').textContent = btn.dataset.code || '';
        document.getElementById('eb-name').value = btn.dataset.name || '';
        document.getElementById('eb-namebn').value = btn.dataset.namebn || '';
        document.getElementById('eb-manager').value = btn.dataset.manager || '';
        document.getElementById('eb-phone').value = btn.dataset.phone || '';
        document.getElementById('eb-address').value = btn.dataset.address || '';
        document.getElementById('eb-active').checked = btn.dataset.active === 'true';

        bootstrap.Modal.getOrCreateInstance(modalEl).show();
    }

    async function toggleBranchStatus(btn) {
        const id = btn.dataset.id;
        const code = btn.dataset.code || '';
        const name = btn.dataset.name || '';
        const nextActive = btn.dataset.nextActive === 'true';
        const verb = nextActive ? 'activate' : 'deactivate';

        if (!window.confirm(`Are you sure you want to ${verb} branch ${name} (${code})?`)) {
            return;
        }

        const formData = new URLSearchParams({
            id: id,
            isActive: String(nextActive)
        });

        try {
            const resp = await fetch('/BranchesMvc/ToggleStatus', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                    'RequestVerificationToken': getAntiForgeryToken(),
                    'X-Requested-With': 'XMLHttpRequest'
                },
                body: formData.toString()
            });

            const body = await resp.json().catch(() => ({}));
            if (!resp.ok) {
                showAlert('danger', body.message || `Failed to ${verb} branch.`);
                return;
            }

            showAlert('success', `Branch ${code} has been ${nextActive ? 'activated' : 'deactivated'}.`);
            await loadBranches(currentPage);
        } catch (err) {
            showAlert('danger', err.message || `Failed to ${verb} branch.`);
        }
    }

    if (filterForm) {
        filterForm.addEventListener('submit', function (e) {
            e.preventDefault();
            loadBranches(1);
        });
    }

    if (searchInput) {
        searchInput.addEventListener('input', function () {
            window.clearTimeout(searchTimer);
            searchTimer = window.setTimeout(() => loadBranches(1), 250);
        });
    }

    if (statusFilter) {
        statusFilter.addEventListener('change', function () {
            loadBranches(1);
        });
    }

    if (resetBtn) {
        resetBtn.addEventListener('click', function () {
            if (searchInput) searchInput.value = '';
            if (statusFilter) statusFilter.value = '';
            loadBranches(1);
        });
    }

    if (pageButtons) {
        pageButtons.addEventListener('click', function (e) {
            const btn = e.target.closest('.branch-page-btn');
            if (!btn || btn.disabled) return;
            const targetPage = parseInt(btn.dataset.page || '1', 10);
            if (!Number.isNaN(targetPage) && targetPage >= 1) {
                loadBranches(targetPage);
            }
        });
    }

    if (tbody) {
        tbody.addEventListener('click', function (e) {
            const viewBtn = e.target.closest('.view-branch-btn');
            if (viewBtn) {
                openDetailsModal(viewBtn.dataset.id);
                return;
            }

            const editBtn = e.target.closest('.edit-branch-btn');
            if (editBtn) {
                openEditModal(editBtn);
                return;
            }

            const toggleBtn = e.target.closest('.toggle-branch-btn');
            if (toggleBtn) {
                toggleBranchStatus(toggleBtn);
            }
        });
    }
})();
