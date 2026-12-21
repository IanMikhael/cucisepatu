(() => {
    "use strict";

    const body = document.body;
    const sidebar = document.getElementById("mkb-dashboard-sidebar");
    const main = document.getElementById("mkb-dashboard-main");
    const header = document.getElementById("mkb-mobile-header");
    const toggle = document.getElementById("mkb-mobile-menu-toggle");
    const closeButton = document.getElementById("mkb-sidebar-close");
    const backdrop = document.getElementById("mkb-sidebar-backdrop");
    if (!body || !sidebar || !main || !header || !toggle || !closeButton || !backdrop) return;

    const mobile = window.matchMedia("(max-width: 991.98px)");
    let open = false;

    const focusable = () => Array.from(sidebar.querySelectorAll(
        'a[href], button:not([disabled]), input:not([disabled]):not([type="hidden"]), ' +
        'select:not([disabled]), textarea:not([disabled]), [tabindex]'
    )).filter(el => el.tabIndex >= 0 && el.getClientRects().length > 0 &&
        getComputedStyle(el).visibility !== "hidden");

    function setOpen(next, restoreFocus = true) {
        open = mobile.matches && next;
        body.classList.toggle("mkb-sidebar-open", open);
        toggle.setAttribute("aria-expanded", String(open));
        backdrop.hidden = !open;

        if (open) {
            sidebar.inert = false;
            sidebar.removeAttribute("aria-hidden");
            sidebar.setAttribute("role", "dialog");
            sidebar.setAttribute("aria-modal", "true");
            closeButton.focus({ preventScroll: true });
            main.inert = true;
            header.inert = true;
        } else {
            main.inert = false;
            header.inert = false;
            sidebar.removeAttribute("role");
            sidebar.removeAttribute("aria-modal");
            if (mobile.matches) {
                if (restoreFocus || sidebar.contains(document.activeElement)) {
                    toggle.focus({ preventScroll: true });
                }
                sidebar.inert = true;
                sidebar.setAttribute("aria-hidden", "true");
            } else {
                sidebar.inert = false;
                sidebar.removeAttribute("aria-hidden");
            }
        }
    }

    toggle.addEventListener("click", () => setOpen(!open));
    closeButton.addEventListener("click", () => setOpen(false));
    backdrop.addEventListener("click", () => setOpen(false));

    sidebar.addEventListener("click", event => {
        const link = event.target.closest("nav a[href]");
        if (open && link && event.button === 0 && !event.ctrlKey && !event.metaKey &&
            !event.shiftKey && !event.altKey && !event.defaultPrevented) {
            setOpen(false);
        }
    });

    document.addEventListener("keydown", event => {
        if (!open) return;
        if (event.key === "Escape") {
            event.preventDefault();
            setOpen(false);
        } else if (event.key === "Tab") {
            const items = focusable();
            if (!items.length) {
                event.preventDefault();
                return;
            }
            const first = items[0];
            const last = items[items.length - 1];
            const active = document.activeElement;
            if (!items.includes(active) || (event.shiftKey ? active === first : active === last)) {
                event.preventDefault();
                (event.shiftKey ? last : first).focus();
            }
        }
    });

    function resetForViewport() {
        const focusWasInMobileControls = document.activeElement === closeButton ||
            document.activeElement === toggle;
        setOpen(false, false);
        if (!mobile.matches && focusWasInMobileControls) {
            const next = sidebar.querySelector("nav a.active[href]") || sidebar.querySelector("nav a[href]");
            if (next) next.focus({ preventScroll: true });
        }
    }

    if (typeof mobile.addEventListener === "function") {
        mobile.addEventListener("change", resetForViewport);
    } else {
        mobile.addListener(resetForViewport);
    }
    window.addEventListener("pageshow", resetForViewport);

    body.classList.add("mkb-sidebar-ready");
    resetForViewport();
})();
