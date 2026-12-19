(function () {
    const fmt = v => '৳ ' + Number(v || 0).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const searchInput = document.getElementById('rs-search');
    const loanSel = document.getElementById('rs-loan');
    const searchStatus = document.getElementById('rs-search-status');
    const oldTbody = document.getElementById('rs-old-tbody');
    const newTbody = document.getElementById('rs-new-tbody');
    const previewErr = document.getElementById('rs-preview-error');
    const previewTotals = document.getElementById('rs-preview-totals');
    const summaryBox = document.getElementById('rs-loan-summary');
    let searchTimer = null;
    let searchSeq = 0;

    function getAntiForgeryToken() {
        return document.querySelector('#rs-form input[name="__RequestVerificationToken"]')?.value || '';
    }

    function escapeHtml(s) {
        return String(s || '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
    }

    function renderSummary(l) {
        if (!summaryBox || !l) return;
        summaryBox.innerHTML = `
            <div class="d-flex justify-content-between"><span>Member / Branch:</span><strong>${escapeHtml(l.memberName)} (${escapeHtml(l.branchName)})</strong></div>
            <div class="d-flex justify-content-between"><span>Current Terms:</span><strong>${escapeHtml(l.frequency)} &times; ${l.installmentCount} (${l.remainingInstallments} left)</strong></div>
            <div class="d-flex justify-content-between"><span>Outstanding Principal:</span><strong>${fmt(l.outstandingPrincipal)}</strong></div>
            <div class="d-flex justify-content-between"><span>Outstanding Interest:</span><strong>${fmt(l.outstandingInterest)}</strong></div>
            <div class="d-flex justify-content-between"><span>Overdue Amount:</span><strong class="text-danger">${fmt(l.overdueAmount)}</strong></div>`;

        if (oldTbody) {
            const rows = l.existingSchedule || [];
            oldTbody.innerHTML = rows.length
                ? rows.map(r => `<tr><td>${r.installmentNo}</td><td class="small">${escapeHtml(r.dueDate)}</td><td class="num-col">${fmt(r.totalDue)}</td><td class="small">${escapeHtml(r.status)}</td></tr>`).join('')
                : '<tr><td colspan="4" class="text-center text-muted py-3">No schedule items.</td></tr>';
        }
    }

    async function loadLoanSummary(loanId) {
        if (!loanId) return;
        try {
            const resp = await fetch(`/LoansMvc/LoanLifecycleSummaryJson?id=${encodeURIComponent(loanId)}`);
            if (!resp.ok) return;
            const data = await resp.json();
            renderSummary(data);
        } catch {
            // ignore transient error
        }
    }

    async function searchLoans(q) {
        if (!loanSel) return;
        const seq = ++searchSeq;
        if (searchStatus) searchStatus.textContent = 'Searching active loans...';
        try {
            const resp = await fetch(`/LoansMvc/SearchEligibleLoansJson?search=${encodeURIComponent(q || '')}`);
            if (seq !== searchSeq) return;
            if (!resp.ok) throw new Error('Search failed');
            const list = await resp.json();
            if (seq !== searchSeq) return;
            loanSel.innerHTML = '';
            if (!list.length) {
                const opt = document.createElement('option');
                opt.value = '';
                opt.textContent = 'No matching active loans';
                loanSel.appendChild(opt);
                if (searchStatus) searchStatus.textContent = 'No matching active loans.';
                return;
            }
            list.forEach(l => {
                const opt = document.createElement('option');
                opt.value = l.loanId;
                opt.textContent = `${l.loanCode} \u2014 ${l.memberName} (${l.memberCode}, Out: ${fmt(l.totalOutstanding)})`;
                loanSel.appendChild(opt);
            });
            if (searchStatus) searchStatus.textContent = `Showing ${list.length} active loan(s).`;
            renderSummary(list[0]);
        } catch {
            if (seq === searchSeq && searchStatus) searchStatus.textContent = 'Unable to search loans.';
        }
    }

    searchInput?.addEventListener('input', function () {
        clearTimeout(searchTimer);
        const val = (this.value || '').trim();
        searchTimer = setTimeout(() => searchLoans(val), 220);
    });

    loanSel?.addEventListener('change', function () {
        loadLoanSummary(this.value);
    });

    document.getElementById('rs-preview-btn')?.addEventListener('click', async () => {
        if (!loanSel?.value) return;
        previewErr?.classList.add('d-none');
        try {
            const payload = {
                loanId: loanSel.value,
                proposedFrequency: Number(document.getElementById('rs-freq').value),
                proposedInstallmentCount: Number(document.getElementById('rs-count').value),
                proposedFirstInstallmentDate: document.getElementById('rs-first-date').value
            };
            const resp = await fetch('/LoansMvc/PreviewReschedule', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'RequestVerificationToken': getAntiForgeryToken()
                },
                body: JSON.stringify(payload)
            });
            const data = await resp.json();
            if (!resp.ok) {
                if (previewErr) {
                    previewErr.textContent = data.message || 'Unable to generate schedule preview.';
                    previewErr.classList.remove('d-none');
                }
                return;
            }
            if (data.loanSummary) renderSummary(data.loanSummary);
            const rows = data.proposedSchedule || [];
            if (newTbody) {
                newTbody.innerHTML = rows.length
                    ? rows.map(r => `<tr><td>${r.installmentNo}</td><td class="small">${escapeHtml(r.dueDate)}</td><td class="num-col">${fmt(r.principalDue)}</td><td class="num-col">${fmt(r.interestDue)}</td><td class="num-col fw-semibold">${fmt(r.totalDue)}</td></tr>`).join('')
                    : '<tr><td colspan="5" class="text-center text-muted py-3">No rows generated.</td></tr>';
            }
            if (previewTotals) {
                previewTotals.textContent = `Proposed: P ${fmt(data.proposedPrincipalTotal)} + I ${fmt(data.proposedInterestTotal)} = ${fmt(data.proposedTotalPayable)}`;
            }
        } catch {
            if (previewErr) {
                previewErr.textContent = 'Network error while generating preview.';
                previewErr.classList.remove('d-none');
            }
        }
    });
})();
