(function () {
    'use strict';

    document.addEventListener('DOMContentLoaded', function () {
        var printBtn = document.getElementById('bs-print');
        if (printBtn) {
            printBtn.addEventListener('click', function () {
                window.print();
            });
        }

        if (window.gctlI18n && typeof window.gctlI18n.apply === 'function') {
            window.gctlI18n.apply();
        }
    });
})();
