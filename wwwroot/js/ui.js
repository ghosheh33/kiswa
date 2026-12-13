// Kiswa interface touches, ported from Magic UI, Aceternity and React Bits patterns to plain JavaScript.
// Every effect is decoration only: the page works the same without this file.
(function () {
    var root = document.documentElement;
    root.classList.add('js');
    var still = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    // Blur fade: show sections as they scroll into view.
    function reveal() {
        var items = document.querySelectorAll('.reveal');
        if (still || !('IntersectionObserver' in window)) { items.forEach(function (el) { el.classList.add('in'); }); return; }
        var io = new IntersectionObserver(function (entries) {
            entries.forEach(function (e) { if (e.isIntersecting) { e.target.classList.add('in'); io.unobserve(e.target); } });
        }, { rootMargin: '0px 0px -8% 0px', threshold: 0.08 });
        items.forEach(function (el) { io.observe(el); });
    }

    // Number ticker: count up to the real number once it is seen.
    function count() {
        var nums = document.querySelectorAll('[data-count]');
        var run = function (el) {
            var to = parseInt(el.getAttribute('data-count'), 10);
            if (isNaN(to) || still || to === 0) { return; }
            var start = null, dur = Math.min(1400, 500 + to * 12);
            var step = function (t) {
                if (start === null) start = t;
                var p = Math.min(1, (t - start) / dur), eased = 1 - Math.pow(1 - p, 3);
                el.textContent = Math.round(to * eased);
                if (p < 1) requestAnimationFrame(step); else el.textContent = to;
            };
            el.textContent = '0';
            requestAnimationFrame(step);
        };
        if (!('IntersectionObserver' in window)) return;
        var io = new IntersectionObserver(function (entries) {
            entries.forEach(function (e) { if (e.isIntersecting) { run(e.target); io.unobserve(e.target); } });
        }, { threshold: 0.4 });
        nums.forEach(function (el) { io.observe(el); });
    }

    // Spotlight: a soft light that follows the pointer over cards.
    function spotlight() {
        document.querySelectorAll('.spotlight').forEach(function (el) {
            el.addEventListener('pointermove', function (ev) {
                var r = el.getBoundingClientRect();
                el.style.setProperty('--mx', (ev.clientX - r.left) + 'px');
                el.style.setProperty('--my', (ev.clientY - r.top) + 'px');
            });
        });
    }

    // Header gets a hairline once the page scrolls.
    function header() {
        var h = document.querySelector('.app-header');
        if (!h) return;
        var on = function () { h.classList.toggle('scrolled', window.scrollY > 8); };
        on();
        window.addEventListener('scroll', on, { passive: true });
    }

    var ready = function () { reveal(); count(); spotlight(); header(); };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', ready); else ready();
})();
