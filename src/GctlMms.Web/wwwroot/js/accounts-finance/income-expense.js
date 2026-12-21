(function () {
    'use strict';

    document.addEventListener('DOMContentLoaded', function () {
        var printBtn = document.getElementById('ie-print');
        if (printBtn) {
            printBtn.addEventListener('click', function () {
                window.print();
            });
        }

        var srcSel = document.getElementById('iePaymentSource');
        var bankSel = document.getElementById('ieBankAccountId');
        var syncBankSelect = function () {
            if (!srcSel || !bankSel) return;
            var isBank = srcSel.value === 'Bank';
            bankSel.disabled = !isBank;
            bankSel.required = isBank;
            if (!isBank) {
                bankSel.value = '';
            }
        };
        if (srcSel && bankSel) {
            srcSel.addEventListener('change', syncBankSelect);
            syncBankSelect();
        }

        if (window.gctlI18n && typeof window.gctlI18n.apply === 'function') {
            window.gctlI18n.apply();
        }
    });
})();
