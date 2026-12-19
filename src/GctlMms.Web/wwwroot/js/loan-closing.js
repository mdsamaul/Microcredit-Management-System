(function () {
    const fmt = v => '৳ ' + Number(v || 0).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const searchInput = document.getElementById('lc-search');
    const loanSel = document.getElementById('lc-loan');
    const typeSel = document.getElementById('lc-type');
    const modeSel = document.getElementById('lc-mode');
    const pctEl = document.getElementById('lc-rebate-pct');
    const penEl = document.getElementById('lc-penalty');
    const chgEl = document.getElementById('lc-charges');
    const partEl = document.getElementById('lc-partial-amt');
    const searchStatus = document.getElementById('lc-search-status');
    let searchTimer = null;
    let searchSeq = 0;
    let quoteSeq = 0;

    function syncControls() {
        const isPartial = typeSel?.value === 'true';
        if (partEl) {
            partEl.disabled = !isPartial;
            partEl.required = isPartial;
            if (!isPartial) partEl.value = '';
        }
        if (modeSel) {
            if (isPartial) {
                modeSel.value = 'false';
                modeSel.disabled = true;
            } else {
                modeSel.disabled = false;
            }
        }
        const isEarly = !isPartial && modeSel?.value === 'true';
        if (pctEl) {
            pctEl.readOnly = !isEarly;
            if (!isEarly) pctEl.value = '0';
            else if (Number(pctEl.value) === 0) pctEl.value = '50';
        }
    }

    async function refreshQuote() {
        syncControls();
        const loanId = loanSel?.value;
        if (!loanId) return;
        const seq = ++quoteSeq;

        const isPartial = typeSel?.value === 'true';
        const isEarly = !isPartial && modeSel?.value === 'true';
        const rebatePercent = isEarly ? Math.min(100, Math.max(0, Number(pctEl?.value) || 0)) : 0;
        const charges = Math.max(0, Number(chgEl?.value) || 0);
        const overduePenalty = Math.max(0, Number(penEl?.value) || 0);

        const url = `/LoansMvc/SettlementQuoteJson?loanId=${encodeURIComponent(loanId)}&isEarlyClosure=${isEarly}&rebatePercent=${rebatePercent}&charges=${charges}&overduePenalty=${overduePenalty}`;
        try {
            const resp = await fetch(url);
            if (seq !== quoteSeq || !resp.ok) return;
            const q = await resp.json();
            if (seq !== quoteSeq) return;
            document.getElementById('lc-prin').value = fmt(q.outstandingPrincipal);
            document.getElementById('lc-int').value = fmt(q.outstandingInterest);
            document.getElementById('lc-int-lbl').textContent = fmt(q.outstandingInterest);
            document.getElementById('lc-rebate-amt').textContent = fmt(q.rebateAmount);
            document.getElementById('lc-net').textContent = fmt(q.netPayable);
        } catch {
            // ignore transient network error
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
                opt.textContent = `${l.loanCode} \u2014 ${l.memberName} (${l.productName}, Out: ${fmt(l.totalOutstanding)})`;
                loanSel.appendChild(opt);
            });
            if (searchStatus) searchStatus.textContent = `Showing ${list.length} active loan(s).`;
            refreshQuote();
        } catch {
            if (seq === searchSeq && searchStatus) searchStatus.textContent = 'Unable to search loans.';
        }
    }

    searchInput?.addEventListener('input', function () {
        clearTimeout(searchTimer);
        const val = (this.value || '').trim();
        searchTimer = setTimeout(() => searchLoans(val), 220);
    });

    ['lc-loan', 'lc-type', 'lc-mode', 'lc-rebate-pct', 'lc-penalty', 'lc-charges'].forEach(id => {
        const el = document.getElementById(id);
        el?.addEventListener('input', refreshQuote);
        el?.addEventListener('change', refreshQuote);
    });

    refreshQuote();
})();
