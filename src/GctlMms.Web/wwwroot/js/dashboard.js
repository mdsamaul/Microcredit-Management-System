(function () {
    'use strict';

    const charts = {};
    const gridStyle = { color: '#eef2f9', drawBorder: false };

    function fmtMoney(val) {
        return '৳ ' + Number(val || 0).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    }

    function esc(s) {
        return String(s ?? '').replace(/[&<>"']/g, m => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[m]));
    }

    function initOrUpdateCharts(payload) {
        if (typeof Chart === 'undefined' || !payload) return;

        const mLabels = payload.monthLabels || (payload.monthlyTrends || []).map(m => m.label);
        const mCol = payload.monthCol || (payload.monthlyTrends || []).map(m => m.collected);
        const mDisb = payload.monthDisb || (payload.monthlyTrends || []).map(m => m.disbursed);
        const mSavDep = payload.monthSavDep || (payload.monthlyTrends || []).map(m => m.savingsDeposits);
        const mSavWith = payload.monthSavWith || (payload.monthlyTrends || []).map(m => m.savingsWithdrawals);

        const bLabels = payload.branchLabels || (payload.branchPerformance || []).map(b => b.branchName);
        const bDisb = payload.branchDisb || (payload.branchPerformance || []).map(b => b.disbursed);
        const bCol = payload.branchCol || (payload.branchPerformance || []).map(b => b.collections);
        const bSav = payload.branchSav || (payload.branchPerformance || []).map(b => b.savings);

        const upsert = (id, config) => {
            const el = document.getElementById(id);
            if (!el) return;
            if (charts[id]) {
                charts[id].data = config.data;
                charts[id].update();
            } else {
                charts[id] = new Chart(el, config);
            }
        };

        upsert('chart-monthly-col', {
            type: 'bar',
            data: {
                labels: mLabels,
                datasets: [{
                    label: 'Collected (৳)',
                    data: mCol,
                    backgroundColor: '#10b981',
                    hoverBackgroundColor: '#059669',
                    borderRadius: 8,
                    maxBarThickness: 36
                }]
            },
            options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } }, scales: { y: { grid: gridStyle }, x: { grid: { display: false } } } }
        });

        upsert('chart-loan-disb', {
            type: 'line',
            data: {
                labels: mLabels,
                datasets: [{
                    label: 'Disbursed (৳)',
                    data: mDisb,
                    borderColor: '#0d9488',
                    backgroundColor: 'rgba(13, 148, 136, 0.14)',
                    pointBackgroundColor: '#0f766e',
                    pointRadius: 4,
                    fill: true,
                    tension: 0.36
                }]
            },
            options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } }, scales: { y: { grid: gridStyle }, x: { grid: { display: false } } } }
        });

        upsert('chart-savings', {
            type: 'bar',
            data: {
                labels: mLabels,
                datasets: [
                    { label: 'Deposits (৳)', data: mSavDep, backgroundColor: '#0d9488', borderRadius: 6, maxBarThickness: 24 },
                    { label: 'Withdrawals (৳)', data: mSavWith, backgroundColor: '#f59e0b', borderRadius: 6, maxBarThickness: 24 }
                ]
            },
            options: { responsive: true, maintainAspectRatio: false, scales: { y: { grid: gridStyle }, x: { grid: { display: false } } } }
        });

        upsert('chart-branch-perf', {
            type: 'bar',
            data: {
                labels: bLabels,
                datasets: [
                    { label: 'Loan Portfolio (৳)', data: bDisb, backgroundColor: '#0d9488', borderRadius: 6, maxBarThickness: 24 },
                    { label: 'Collections (৳)', data: bCol, backgroundColor: '#10b981', borderRadius: 6, maxBarThickness: 24 },
                    { label: 'Savings Liability (৳)', data: bSav, backgroundColor: '#0ea5e9', borderRadius: 6, maxBarThickness: 24 }
                ]
            },
            options: { responsive: true, maintainAspectRatio: false, scales: { y: { grid: gridStyle }, x: { grid: { display: false } } } }
        });
    }

    function updateDomFromServer(dto) {
        if (!dto || !dto.summary) return;
        const s = dto.summary;

        const setText = (id, text) => { const el = document.getElementById(id); if (el) el.textContent = text; };
        setText('kpi-total-members', s.totalMembers);
        setText('kpi-active-members-sub', `${s.activeMembers} Active (${s.activeRatio}%) • ${s.totalGroups} Groups`);
        setText('kpi-active-loans', s.activeLoansCount);
        setText('kpi-awaiting-disb', `${s.approvedLoansCount} awaiting disbursement`);
        setText('kpi-total-disbursed', fmtMoney(s.totalDisbursed));
        setText('kpi-total-outstanding', fmtMoney(s.totalOutstanding));
        setText('kpi-today-col', fmtMoney(s.todayCollection));
        setText('kpi-today-col-sub', `${s.todayColCount} receipt(s) today • Mo: ${fmtMoney(s.monthlyCollection)}`);
        setText('kpi-today-sav', fmtMoney(s.todaySavings));
        setText('kpi-total-sav', fmtMoney(s.totalSavings));
        setText('kpi-par30-pct', `${s.par30Pct}%`);
        setText('kpi-par30-amt', `${fmtMoney(s.par30Amt)} principal at risk`);
        setText('kpi-total-overdue', fmtMoney(s.totalOverdue));
        setText('kpi-par1-pct', `PAR>1: ${s.par1Pct}% (${s.overdueInstallmentsCount} inst.)`);
        setText('kpi-pending-approvals', s.pendingApprovals);
        setText('kpi-pending-apps', `${s.pendingApps} loans in queue`);
        setText('kpi-cash-bal', fmtMoney(s.cashBalance));
        setText('kpi-bank-bal', `Bank (1020): ${fmtMoney(s.bankBalance)}`);
        setText('kpi-net-surplus', fmtMoney(s.netSurplus));
        setText('kpi-ledger-status', s.isTrialBalanced ? 'Ledger Balanced ✓' : 'Check Ledger');
        setText('dash-branch-badge', dto.activeBranchLabel || 'Head Office (All Branches)');

        const setCardState = (childId, isBad) => {
            const card = document.getElementById(childId)?.closest('.kpi-card');
            if (!card) return;
            card.classList.toggle('kpi-red', !!isBad);
            card.classList.toggle('kpi-green', !isBad);
        };
        setCardState('kpi-par30-pct', s.par30Amt > 0);
        setCardState('kpi-total-overdue', s.totalOverdue > 0);
        setCardState('kpi-net-surplus', s.netSurplus < 0);

        const txBody = document.getElementById('dash-recent-tx-body');
        if (txBody) {
            const list = dto.recentTransactions || [];
            txBody.innerHTML = list.length ? list.map(tx => `
                <tr>
                    <td>${esc(tx.date)}</td>
                    <td><code class="small">${esc(tx.ref)}</code></td>
                    <td><span class="badge ${tx.isInflow ? 'bg-success-subtle text-success' : 'bg-primary-subtle text-primary'}">${esc(tx.type)}</span></td>
                    <td class="fw-medium">${esc(tx.memberName)}</td>
                    <td class="small text-muted">${esc(tx.branchCode)}</td>
                    <td class="num-col fw-bold ${tx.isInflow ? 'text-success' : 'text-navy'}">${tx.isInflow ? '+' : '-'}${fmtMoney(tx.amount)}</td>
                </tr>`).join('') : '<tr><td colspan="6" class="text-center text-muted py-4">No transactions recorded for selected filters.</td></tr>';
        }

        const taskBody = document.getElementById('dash-pending-tasks-body');
        const taskCount = document.getElementById('dash-pending-count');
        if (taskCount) taskCount.textContent = (dto.pendingTasks || []).length;
        if (taskBody) {
            const tasks = dto.pendingTasks || [];
            taskBody.innerHTML = tasks.length ? tasks.map(tk => {
                const href = tk.routeTab
                    ? `/${encodeURIComponent(tk.controller)}/${encodeURIComponent(tk.action)}?tab=${encodeURIComponent(tk.routeTab)}`
                    : `/${encodeURIComponent(tk.controller)}/${encodeURIComponent(tk.action)}`;
                return `<div class="task-item">
                    <div class="d-flex gap-2 align-items-start min-w-0">
                        <i class="fa-solid ${esc(tk.iconClass)} mt-1"></i>
                        <div class="min-w-0">
                            <div class="small fw-semibold text-truncate">${esc(tk.title)}</div>
                            <div class="xsmall text-muted text-truncate">${esc(tk.meta)}</div>
                        </div>
                    </div>
                    <a href="${href}" class="btn btn-xs btn-outline-navy py-1 px-2 small flex-shrink-0">${esc(tk.buttonText)}</a>
                </div>`;
            }).join('') : '<div class="text-center text-muted py-4 small">No pending tasks for this branch.</div>';
        }

        initOrUpdateCharts(dto);
    }

    document.addEventListener('DOMContentLoaded', () => {
        if (window.__dashboardInitialData) {
            initOrUpdateCharts(window.__dashboardInitialData);
        }

        const rangeSel = document.getElementById('df-range');
        const customWrap = document.getElementById('df-custom-dates');
        const toggleCustom = () => {
            if (customWrap && rangeSel) {
                customWrap.classList.toggle('d-none', rangeSel.value !== 'custom');
            }
        };
        rangeSel?.addEventListener('change', () => {
            toggleCustom();
            if (rangeSel.value !== 'custom') reloadDashboard();
        });
        toggleCustom();

        const form = document.getElementById('dash-filter-form');
        const statusEl = document.getElementById('df-status-msg');

        async function reloadDashboard() {
            if (!form) return;
            const fd = new FormData(form);
            const rng = fd.get('dateRange');
            const fVal = fd.get('fromDate');
            const tVal = fd.get('toDate');
            if (rng === 'custom' && fVal && tVal && fVal > tVal) {
                if (statusEl) {
                    statusEl.textContent = 'From Date cannot be later than To Date.';
                    statusEl.className = 'small text-danger ms-2';
                }
                return;
            }
            const params = new URLSearchParams(fd);
            if (statusEl) {
                statusEl.textContent = 'Loading...';
                statusEl.className = 'small text-primary ms-2';
            }
            try {
                const res = await fetch(`/Dashboard/GetData?${params.toString()}`, { headers: { 'Accept': 'application/json' } });
                if (!res.ok) {
                    const errBody = await res.json().catch(() => null);
                    throw new Error(errBody?.error || `HTTP ${res.status}`);
                }
                const dto = await res.json();
                updateDomFromServer(dto);
                if (statusEl) statusEl.textContent = '';
            } catch (err) {
                if (statusEl) {
                    statusEl.textContent = err?.message || 'Failed to load dashboard data.';
                    statusEl.className = 'small text-danger ms-2';
                }
            }
        }

        form?.addEventListener('submit', ev => {
            ev.preventDefault();
            reloadDashboard();
        });

        ['df-branch', 'df-product', 'df-loan-status', 'df-from', 'df-to'].forEach(id => {
            document.getElementById(id)?.addEventListener('change', reloadDashboard);
        });
        document.getElementById('df-refresh')?.addEventListener('click', reloadDashboard);
    });
})();
