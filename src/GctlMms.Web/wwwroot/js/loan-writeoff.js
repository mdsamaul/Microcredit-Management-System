(function () {
    const fmt = v => '৳ ' + Number(v || 0).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const searchInput = document.getElementById('wo-search');
    const loanSel = document.getElementById('wo-loan');
    const searchStatus = document.getElementById('wo-search-status');
    const summaryBox = document.getElementById('wo-loan-summary');
    let searchTimer = null;
    let searchSeq = 0;

    function escapeHtml(s) {
        return String(s || '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
    }

    function renderSummary(l) {
        if (!summaryBox || !l) return;
        summaryBox.innerHTML = `
            <div class="d-flex justify-content-between"><span>Member / Branch:</span><strong>${escapeHtml(l.memberName)} (${escapeHtml(l.branchName)})</strong></div>
            <div class="d-flex justify-content-between"><span>Outstanding Principal:</span><strong>${fmt(l.outstandingPrincipal)}</strong></div>
            <div class="d-flex justify-content-between"><span>Outstanding Interest:</span><strong>${fmt(l.outstandingInterest)}</strong></div>
            <div class="d-flex justify-content-between border-top pt-1 mt-1"><span>Total Outstanding:</span><strong class="text-danger">${fmt(l.totalOutstanding)}</strong></div>`;
    }

    async function loadLoanSummary(loanId) {
        if (!loanId) return;
        try {
            const resp = await fetch(`/LoansMvc/LoanLifecycleSummaryJson?id=${encodeURIComponent(loanId)}`);
            if (!resp.ok) return;
            renderSummary(await resp.json());
        } catch {
            // ignore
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
})();
