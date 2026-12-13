// Keeps the delete confirmation out of inline markup so the Content-Security-Policy can forbid inline scripts.
document.addEventListener('click', function (e) {
    var el = e.target.closest('[data-confirm]');
    if (el && !window.confirm(el.getAttribute('data-confirm'))) {
        e.preventDefault();
    }
}, true);
