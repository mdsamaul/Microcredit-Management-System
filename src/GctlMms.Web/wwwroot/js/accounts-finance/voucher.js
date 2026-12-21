(function () {
    'use strict';

    const fmtMoney = v => '৳ ' + Number(v || 0).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const round2 = n => Math.round((n + Number.EPSILON) * 100) / 100;

    const form = document.getElementById('voucher-form');
    const linesBody = document.getElementById('v-lines-body');
    const orgNameEl = document.getElementById('voucher-org-name');
    const orgName = orgNameEl ? orgNameEl.dataset.orgName || 'Surma Microcredit Management System' : 'Surma Microcredit Management System';
    let submitting = false;
    let currentPrintNode = null;

    function recalcVoucher() {
        if (!linesBody) return;
        let dr = 0, cr = 0;
        linesBody.querySelectorAll('tr').forEach(tr => {
            dr = round2(dr + (Number(tr.querySelector('.vl-dr')?.value) || 0));
            cr = round2(cr + (Number(tr.querySelector('.vl-cr')?.value) || 0));
        });
        const sumDrEl = document.getElementById('v-sum-dr');
        const sumCrEl = document.getElementById('v-sum-cr');
        const stEl = document.getElementById('vch-bal-status');
        if (sumDrEl) sumDrEl.textContent = fmtMoney(dr);
        if (sumCrEl) sumCrEl.textContent = fmtMoney(cr);
        if (stEl) {
            const ok = dr > 0 && Math.abs(dr - cr) < 0.01;
            stEl.className = `badge ${ok ? 'bg-success' : 'bg-warning text-dark'}`;
            stEl.textContent = ok ? 'Balanced (Ready to Post)' : `Diff: ${fmtMoney(Math.abs(dr - cr))}`;
        }
    }

    function cloneAccountSelect(firstSel, selectedId) {
        const sel = document.createElement('select');
        sel.name = 'accountIds';
        sel.className = 'form-select form-select-sm vl-acc';
        Array.from(firstSel.options).forEach(opt => {
            const o = document.createElement('option');
            o.value = opt.value;
            o.textContent = opt.textContent;
            if (selectedId && opt.value === selectedId) o.selected = true;
            sel.appendChild(o);
        });
        return sel;
    }

    function createVoucherLineRow(firstSel, lineData, removable) {
        const tr = document.createElement('tr');

        const tdAcc = document.createElement('td');
        tdAcc.appendChild(cloneAccountSelect(firstSel, lineData ? lineData.accountId : null));
        tr.appendChild(tdAcc);

        const tdDr = document.createElement('td');
        const inDr = document.createElement('input');
        inDr.type = 'number';
        inDr.name = 'debits';
        inDr.className = 'form-control form-control-sm text-end vl-dr';
        inDr.value = lineData ? String(Number(lineData.debit || 0)) : '0';
        inDr.min = '0';
        inDr.step = '0.01';
        tdDr.appendChild(inDr);
        tr.appendChild(tdDr);

        const tdCr = document.createElement('td');
        const inCr = document.createElement('input');
        inCr.type = 'number';
        inCr.name = 'credits';
        inCr.className = 'form-control form-control-sm text-end vl-cr';
        inCr.value = lineData ? String(Number(lineData.credit || 0)) : '0';
        inCr.min = '0';
        inCr.step = '0.01';
        tdCr.appendChild(inCr);
        tr.appendChild(tdCr);

        const tdMemo = document.createElement('td');
        const inMemo = document.createElement('input');
        inMemo.type = 'text';
        inMemo.name = 'memos';
        inMemo.className = 'form-control form-control-sm vl-memo';
        inMemo.placeholder = 'Optional';
        inMemo.value = lineData && lineData.memo && lineData.memo !== '-' ? lineData.memo : '';
        tdMemo.appendChild(inMemo);
        tr.appendChild(tdMemo);

        const tdRm = document.createElement('td');
        if (removable) {
            const btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'btn btn-xs btn-outline-danger py-0 px-1 rm-vl';
            btn.textContent = '×';
            btn.addEventListener('click', () => { tr.remove(); recalcVoucher(); });
            tdRm.appendChild(btn);
        }
        tr.appendChild(tdRm);

        return tr;
    }

    function buildVoucherLinesTable(v) {
        const table = document.createElement('table');
        table.className = 'table table-sm table-bordered small';

        const thead = document.createElement('thead');
        thead.className = 'table-light';
        const htr = document.createElement('tr');
        [['Account', ''], ['Memo', ''], ['Debit', 'num-col'], ['Credit', 'num-col']].forEach(([label, cls]) => {
            const th = document.createElement('th');
            if (cls) th.className = cls;
            th.textContent = label;
            htr.appendChild(th);
        });
        thead.appendChild(htr);
        table.appendChild(thead);

        const tbody = document.createElement('tbody');
        (v.lines || []).forEach(l => {
            const tr = document.createElement('tr');

            const tdAcc = document.createElement('td');
            const codeEl = document.createElement('code');
            codeEl.textContent = l.code || '';
            tdAcc.appendChild(codeEl);
            tdAcc.appendChild(document.createTextNode(' ' + (l.name || '')));
            tr.appendChild(tdAcc);

            const tdMemo = document.createElement('td');
            tdMemo.className = 'small';
            tdMemo.textContent = l.memo || '-';
            tr.appendChild(tdMemo);

            const tdDr = document.createElement('td');
            tdDr.className = 'num-col';
            tdDr.textContent = l.debit ? fmtMoney(l.debit) : '-';
            tr.appendChild(tdDr);

            const tdCr = document.createElement('td');
            tdCr.className = 'num-col';
            tdCr.textContent = l.credit ? fmtMoney(l.credit) : '-';
            tr.appendChild(tdCr);

            tbody.appendChild(tr);
        });
        table.appendChild(tbody);

        const tfoot = document.createElement('tfoot');
        const ftr = document.createElement('tr');
        const fLabel = document.createElement('th');
        fLabel.colSpan = 2;
        fLabel.textContent = 'TOTAL';
        ftr.appendChild(fLabel);

        const fDr = document.createElement('th');
        fDr.className = 'num-col';
        fDr.textContent = fmtMoney(v.total);
        ftr.appendChild(fDr);

        const fCr = document.createElement('th');
        fCr.className = 'num-col';
        fCr.textContent = fmtMoney(v.total);
        ftr.appendChild(fCr);

        tfoot.appendChild(ftr);
        table.appendChild(tfoot);
        return table;
    }

    linesBody?.addEventListener('input', recalcVoucher);

    document.getElementById('v-add-line')?.addEventListener('click', () => {
        const firstSel = linesBody?.querySelector('.vl-acc');
        if (!firstSel) return;
        linesBody.appendChild(createVoucherLineRow(firstSel, null, true));
    });

    form?.addEventListener('submit', ev => {
        if (submitting) {
            ev.preventDefault();
            return;
        }
        let dr = 0, cr = 0;
        linesBody?.querySelectorAll('tr').forEach(tr => {
            dr = round2(dr + (Number(tr.querySelector('.vl-dr')?.value) || 0));
            cr = round2(cr + (Number(tr.querySelector('.vl-cr')?.value) || 0));
        });
        if (dr <= 0 || Math.abs(dr - cr) >= 0.01) {
            ev.preventDefault();
            alert(`Double-entry rule: Total Debit (${fmtMoney(dr)}) must equal Total Credit (${fmtMoney(cr)}) and be greater than zero.`);
            return;
        }
        submitting = true;
    });

    document.addEventListener('click', ev => {
        const viewBtn = ev.target.closest('.view-v-btn');
        if (viewBtn) {
            const v = JSON.parse(viewBtn.dataset.vch);
            document.getElementById('vv-title').textContent = `${v.type} Voucher — ${v.no}`;
            const body = document.getElementById('vv-body');
            body.replaceChildren();

            const meta = document.createElement('div');
            meta.className = 'small mb-3';
            const addMeta = (lbl, val) => {
                const b = document.createElement('strong');
                b.textContent = lbl + ' ';
                meta.appendChild(b);
                meta.appendChild(document.createTextNode(val));
            };
            addMeta('Date:', v.date || '');
            meta.appendChild(document.createTextNode(' • '));
            addMeta('Branch:', v.branch || '');
            meta.appendChild(document.createTextNode(' • '));
            const stStrong = document.createElement('strong');
            stStrong.textContent = 'Status: ';
            meta.appendChild(stStrong);
            const stBadge = document.createElement('span');
            stBadge.className = `status-badge ${v.status === 'Posted' ? 'badge-active' : v.status === 'Draft' ? 'badge-pending' : 'badge-rejected'}`;
            stBadge.textContent = v.status || '';
            meta.appendChild(stBadge);
            meta.appendChild(document.createElement('br'));
            addMeta('Narration:', v.narration || '');
            body.appendChild(meta);

            const table = buildVoucherLinesTable(v);
            body.appendChild(table);

            const paper = document.createElement('div');
            paper.className = 'receipt-paper';
            const hdr = document.createElement('div');
            hdr.className = 'receipt-header';
            const left = document.createElement('div');
            const h4 = document.createElement('h4');
            h4.textContent = orgName;
            const sub = document.createElement('small');
            sub.textContent = `${v.type} Voucher (${v.branch})`;
            left.append(h4, sub);
            const right = document.createElement('div');
            right.className = 'text-end';
            const noB = document.createElement('strong');
            noB.textContent = v.no || '';
            const dtS = document.createElement('small');
            dtS.textContent = v.date || '';
            right.append(noB, document.createElement('br'), dtS);
            hdr.append(left, right);
            const narP = document.createElement('p');
            narP.className = 'small';
            const narB = document.createElement('strong');
            narB.textContent = 'Narration: ';
            narP.append(narB, document.createTextNode(v.narration || ''));
            paper.append(hdr, narP, buildVoucherLinesTable(v));
            currentPrintNode = paper;

            if (window.GCTL_I18N && document.documentElement.lang === 'bn') window.GCTL_I18N.apply('bn');
            bootstrap.Modal.getOrCreateInstance(document.getElementById('viewVchModal')).show();
            return;
        }

        const revBtn = ev.target.closest('.rev-v-btn');
        if (revBtn) {
            document.getElementById('rv-id').value = revBtn.dataset.id || '';
            document.getElementById('rv-no').textContent = revBtn.dataset.no || '';
            bootstrap.Modal.getOrCreateInstance(document.getElementById('revVchModal')).show();
            return;
        }

        const editDraftBtn = ev.target.closest('.edit-draft-btn');
        if (editDraftBtn && linesBody) {
            const v = JSON.parse(editDraftBtn.dataset.vch);
            const firstSel = linesBody.querySelector('.vl-acc');
            if (!firstSel) return;

            document.getElementById('v-draft-id').value = v.id;
            document.getElementById('v-form-title').textContent = `Editing Draft Voucher — ${v.no}`;
            document.getElementById('v-type').value = String(v.typeVal || 1);
            document.getElementById('v-date').value = v.date || '';
            document.getElementById('v-branch').value = v.branchId || '';
            document.getElementById('v-ref').value = v.refNo || '';
            document.getElementById('v-narr').value = v.narration || '';

            linesBody.replaceChildren();
            (v.lines || []).forEach((l, idx) => {
                linesBody.appendChild(createVoucherLineRow(firstSel, l, idx >= 2));
            });
            recalcVoucher();
            form?.scrollIntoView({ behavior: 'smooth', block: 'start' });
        }
    });

    document.getElementById('mdl-prt-vch')?.addEventListener('click', () => {
        if (!currentPrintNode) return;
        const area = document.getElementById('print-area');
        if (!area) { window.print(); return; }
        area.replaceChildren(currentPrintNode.cloneNode(true));
        document.body.classList.add('printing-area');
        window.addEventListener('afterprint', () => {
            document.body.classList.remove('printing-area');
            area.replaceChildren();
        }, { once: true });
        setTimeout(() => window.print(), 120);
    });
})();
