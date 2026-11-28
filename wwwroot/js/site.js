// Format UTC ISO timestamps into the viewer's local date and time.
window.formatLocalTimes = function (root) {
    const container = root || document;
    const elements = container.querySelectorAll('[data-utc]');
    elements.forEach(function (el) {
        const raw = el.getAttribute('data-utc');
        if (!raw) return;
        const dt = new Date(raw);
        if (Number.isNaN(dt.getTime())) return;

        const mode = el.getAttribute('data-utc-format') || 'datetime';
        if (mode === 'time') {
            el.textContent = dt.toLocaleTimeString([], {
                hour: '2-digit',
                minute: '2-digit',
                second: '2-digit'
            });
        } else if (mode === 'date') {
            el.textContent = dt.toLocaleDateString([], {
                year: 'numeric',
                month: 'short',
                day: 'numeric'
            });
        } else {
            el.textContent = dt.toLocaleString([], {
                year: 'numeric',
                month: 'short',
                day: 'numeric',
                hour: '2-digit',
                minute: '2-digit'
            });
        }
    });
};

document.addEventListener('DOMContentLoaded', function () {
    window.formatLocalTimes(document);
});
