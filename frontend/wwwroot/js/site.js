// DigiBallot - small helpers used on every page.
(function () {
    'use strict';

    // Stronger shadow under the sticky header once the page is scrolled.
    (function () {
        const nav = document.querySelector('.db-navbar');
        if (!nav) { return; }
        const update = function () { nav.classList.toggle('is-scrolled', window.scrollY > 8); };
        window.addEventListener('scroll', update, { passive: true });
        update();
    })();

    // Confirmation dialog for forms marked with data-confirm="question" (delete, reject, open, close).
    document.addEventListener('submit', function (event) {
        const form = event.target;
        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        const question = form.getAttribute('data-confirm');
        if (question && !window.confirm(question)) {
            event.preventDefault();
            return;
        }

        // Forms marked data-once (casting a vote) can be submitted only once, to avoid double clicks.
        if (form.hasAttribute('data-once')) {
            if (form.dataset.submitted === 'true') {
                event.preventDefault();
                return;
            }
            form.dataset.submitted = 'true';
            form.querySelectorAll('button[type="submit"]').forEach(function (button) {
                button.disabled = true;
                button.innerHTML = '<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>Recording your vote…';
            });
        }
    });

    // Pretty-print the JSON in the audit log.
    document.querySelectorAll('pre[data-json]').forEach(function (pre) {
        try {
            pre.textContent = JSON.stringify(JSON.parse(pre.textContent), null, 2);
        } catch (e) {
            // Leave the text as it is if it is not valid JSON.
        }
    });

    // Success messages fade out after a few seconds; errors stay until closed.
    document.querySelectorAll('.alert-success.alert-dismissible').forEach(function (alert) {
        window.setTimeout(function () {
            if (window.bootstrap && window.bootstrap.Alert) {
                window.bootstrap.Alert.getOrCreateInstance(alert).close();
            }
        }, 6000);
    });

    // The OTP box accepts digits only.
    document.querySelectorAll('.db-otp-input').forEach(function (input) {
        input.addEventListener('input', function () {
            input.value = input.value.replace(/\D/g, '').slice(0, 6);
        });
    });
})();
