(function () {
    'use strict';

    function fmtMoney(n) {
        return '৳ ' + Number(n || 0).toLocaleString('en-US', {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        });
    }

    function el(tag, className, text) {
        var node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined && text !== null) node.textContent = String(text);
        return node;
    }

    document.addEventListener('DOMContentLoaded', function () {
        var printBtn = document.getElementById('glPrintBtn');
        if (printBtn) {
            printBtn.addEventListener('click', function () {
                window.print();
            });
        }

        var quickSearch = document.getElementById('glAccountQuickSearch');
        var coaList = document.getElementById('glCoaList');
        if (quickSearch && coaList) {
            quickSearch.addEventListener('input', function () {
                var q = (quickSearch.value || '').trim().toLowerCase();
                coaList.querySelectorAll('.gl-coa-item').forEach(function (item) {
                    var hay = item.getAttribute('data-coa-search') || '';
                    item.classList.toggle('d-none', q.length > 0 && hay.indexOf(q) === -1);
                });
            });
        }

        var modalEl = document.getElementById('glDrilldownModal');
        var bodyEl = document.getElementById('glDrilldownBody');
        var titleEl = document.getElementById('glDrilldownTitle');

        document.querySelectorAll('.gl-vch-drill').forEach(function (btn) {
            btn.addEventListener('click', function () {
                if (!modalEl || !bodyEl || typeof bootstrap === 'undefined') return;
                var voucherId = btn.getAttribute('data-voucher-id');
                if (!voucherId) return;

                if (titleEl) titleEl.textContent = 'Source Voucher Details';
                bodyEl.replaceChildren(el('div', 'text-center text-muted py-4', 'Loading voucher...'));
                bootstrap.Modal.getOrCreateInstance(modalEl).show();

                fetch('/GeneralLedger/VoucherDetails?id=' + encodeURIComponent(voucherId), {
                    headers: { 'Accept': 'application/json' }
                })
                    .then(function (resp) {
                        if (!resp.ok) {
                            throw new Error(resp.status === 403
                                ? 'You are not authorized to view this voucher.'
                                : 'Unable to load source voucher details.');
                        }
                        return resp.json();
                    })
                    .then(function (v) {
                        if (titleEl) titleEl.textContent = 'Voucher ' + (v.voucherNo || '');
                        var paper = el('div', 'receipt-paper');
                        paper.style.maxWidth = '100%';
                        paper.style.boxShadow = 'none';

                        var hdr = el('div', 'receipt-header');
                        var left = el('div');
                        left.appendChild(el('h5', 'mb-0', bodyEl.getAttribute('data-org-name') || 'Surma MMS'));
                        left.appendChild(el('small', 'text-muted', (v.voucherType || '') + ' — ' + (v.branchName || '')));
                        var right = el('div', 'text-end');
                        right.appendChild(el('strong', null, v.voucherNo || ''));
                        right.appendChild(document.createElement('br'));
                        right.appendChild(el('small', null, (v.postingDate || '') + ' | ' + (v.status || '')));
                        hdr.appendChild(left);
                        hdr.appendChild(right);
                        paper.appendChild(hdr);

                        if (v.referenceNo) {
                            paper.appendChild(el('p', 'small mb-1', 'Reference: ' + v.referenceNo));
                        }
                        paper.appendChild(el('p', 'small mb-2', 'Narration: ' + (v.narration || '')));

                        var wrap = el('div', 'table-responsive');
                        var tbl = el('table', 'table table-sm table-bordered mb-2');
                        var thead = el('thead');
                        var htr = el('tr');
                        htr.appendChild(el('th', null, 'Account'));
                        htr.appendChild(el('th', null, 'Memo'));
                        htr.appendChild(el('th', 'text-end', 'Debit'));
                        htr.appendChild(el('th', 'text-end', 'Credit'));
                        thead.appendChild(htr);
                        tbl.appendChild(thead);

                        var tbody = el('tbody');
                        (v.lines || []).forEach(function (l) {
                            var tr = el('tr');
                            tr.appendChild(el('td', null, (l.accountCode || '') + ' — ' + (l.accountName || '')));
                            tr.appendChild(el('td', null, l.memo || '-'));
                            tr.appendChild(el('td', 'text-end', Number(l.debit || 0) > 0 ? fmtMoney(l.debit) : '-'));
                            tr.appendChild(el('td', 'text-end', Number(l.credit || 0) > 0 ? fmtMoney(l.credit) : '-'));
                            tbody.appendChild(tr);
                        });
                        tbl.appendChild(tbody);
                        wrap.appendChild(tbl);
                        paper.appendChild(wrap);

                        var tot = el('div', 'text-end fw-bold');
                        tot.textContent = 'Total: ' + fmtMoney(v.totalDebit || 0);
                        paper.appendChild(tot);

                        bodyEl.replaceChildren(paper);
                    })
                    .catch(function (err) {
                        bodyEl.replaceChildren(el('div', 'alert alert-danger mb-0', err.message || 'Error loading voucher.'));
                    });
            });
        });

        if (window.gctlI18n && typeof window.gctlI18n.apply === 'function') {
            window.gctlI18n.apply();
        }
    });
})();
