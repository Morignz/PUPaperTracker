// PUPaperTracker V2: small helpers for the login / sign-up pages and the student navbar.
// Each piece looks for its own element, so this one file is safe to load on every V2 page.

(function () {
    // ---------- Show / hide password ----------
    document.querySelectorAll('[data-toggle-password]').forEach(function (button) {
        button.addEventListener('click', function () {
            var input = document.getElementById(button.getAttribute('data-toggle-password'));
            if (!input) return;
            var show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            button.classList.toggle('is-shown', show);
            button.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
        });
    });

    // ---------- The six boxes for the 6-digit code ----------
    var otpForm = document.querySelector('[data-otp-form]');
    if (otpForm) {
        var boxes = Array.prototype.slice.call(otpForm.querySelectorAll('.v2-otp-box'));
        var hidden = otpForm.querySelector('[data-otp-target]');

        var updateHidden = function () {
            hidden.value = boxes.map(function (b) { return b.value; }).join('');
        };

        boxes.forEach(function (box, index) {
            box.addEventListener('input', function () {
                box.value = box.value.replace(/\D/g, '').slice(-1);   // digits only, one per box
                updateHidden();
                if (box.value && index < boxes.length - 1) boxes[index + 1].focus();
            });

            box.addEventListener('keydown', function (e) {
                if (e.key === 'Backspace' && !box.value && index > 0) boxes[index - 1].focus();
                if (e.key === 'ArrowLeft' && index > 0) boxes[index - 1].focus();
                if (e.key === 'ArrowRight' && index < boxes.length - 1) boxes[index + 1].focus();
            });

            // Pasting the whole code into any box fills all six
            box.addEventListener('paste', function (e) {
                var text = (e.clipboardData || window.clipboardData).getData('text').replace(/\D/g, '').slice(0, boxes.length);
                if (!text) return;
                e.preventDefault();
                boxes.forEach(function (b, i) { b.value = text[i] || ''; });
                updateHidden();
                boxes[Math.min(text.length, boxes.length - 1)].focus();
            });
        });

        otpForm.addEventListener('submit', updateHidden);
        if (boxes.length) boxes[0].focus();
    }

    // ---------- Resend button: wait before it can be used again ----------
    document.querySelectorAll('[data-wait]').forEach(function (button) {
        var left = parseInt(button.getAttribute('data-wait'), 10) || 0;
        var label = button.textContent;
        if (left <= 0) return;

        button.disabled = true;
        var timer = setInterval(function () {
            left--;
            if (left <= 0) {
                clearInterval(timer);
                button.disabled = false;
                button.textContent = label;
            } else {
                button.textContent = label + ' (' + left + 's)';
            }
        }, 1000);
        button.textContent = label + ' (' + left + 's)';
    });

    // ---------- Go to another page after a few seconds (the "Account verified" screen) ----------
    var redirect = document.querySelector('[data-redirect-url]');
    if (redirect) {
        var delay = parseInt(redirect.getAttribute('data-redirect-delay'), 10) || 4000;
        setTimeout(function () { window.location.href = redirect.getAttribute('data-redirect-url'); }, delay);
    }

    // ---------- Student navbar: account menu ----------
    var menuButton = document.querySelector('[data-menu-toggle]');
    var menuPanel = document.querySelector('[data-menu-panel]');
    if (menuButton && menuPanel) {
        menuButton.addEventListener('click', function (e) {
            e.stopPropagation();
            var open = menuPanel.hidden;
            menuPanel.hidden = !open;
            menuButton.setAttribute('aria-expanded', open ? 'true' : 'false');
        });
        document.addEventListener('click', function (e) {
            if (!menuPanel.hidden && !menuPanel.contains(e.target)) {
                menuPanel.hidden = true;
                menuButton.setAttribute('aria-expanded', 'false');
            }
        });
    }

    // Links for modules that come in later phases do nothing
    document.querySelectorAll('.is-soon').forEach(function (link) {
        link.addEventListener('click', function (e) { e.preventDefault(); });
    });
})();
