// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.
window.VelocityToast = {
    _icons: { success: 'check', error: 'close', warning: 'warning', info: 'info' },
    show: function (message, type) {
        type = type || 'info';
        var container = document.getElementById('velocity-toast-container');
        if (!container) return;
        var icon = this._icons[type] || 'info';
        var toast = document.createElement('div');
        toast.className = 'velocity-toast toast-' + type;
        toast.innerHTML = '<div class="toast-icon"><span class="material-symbols-outlined">' + icon + '</span></div>' +
            '<span class="toast-message"></span>' +
            '<button type="button" class="toast-close" aria-label="Dismiss">&times;</button>';
        toast.querySelector('.toast-message').textContent = message;
        toast.querySelector('.toast-close').addEventListener('click', function () {
            toast.classList.add('toast-exit');
            setTimeout(function () { toast.remove(); }, 250);
        });
        container.appendChild(toast);
        setTimeout(function () {
            if (toast.parentNode) {
                toast.classList.add('toast-exit');
                setTimeout(function () { toast.remove(); }, 250);
            }
        }, 4000);
    },
    success: function (msg) { this.show(msg, 'success'); },
    error: function (msg) { this.show(msg, 'error'); },
    warning: function (msg) { this.show(msg, 'warning'); },
    info: function (msg) { this.show(msg, 'info'); }
};
