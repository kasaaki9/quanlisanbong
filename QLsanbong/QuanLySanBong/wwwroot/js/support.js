(() => {
    const widget = document.getElementById('supportWidget');
    const panel = document.getElementById('supportPanel');
    const openButton = document.getElementById('supportOpen');
    const closeButton = document.getElementById('supportClose');
    const input = document.getElementById('supportInput');
    const footerPhone = document.querySelector('.site-footer .footer-phone');

    if (!widget || !panel || !openButton) return;

    let positionFrame = 0;
    const avoidFooterPhone = () => {
        positionFrame = 0;
        widget.style.removeProperty('--support-widget-bottom');
        if (!footerPhone || !panel.hidden) return;

        const launcherRect = openButton.getBoundingClientRect();
        const phoneRect = footerPhone.getBoundingClientRect();
        const overlapsHorizontally = launcherRect.left < phoneRect.right && launcherRect.right > phoneRect.left;
        const overlapsVertically = launcherRect.top < phoneRect.bottom && launcherRect.bottom > phoneRect.top;
        if (!overlapsHorizontally || !overlapsVertically) return;

        const gap = 12;
        const safeBottom = Math.max(14, window.innerHeight - phoneRect.top + gap);
        widget.style.setProperty('--support-widget-bottom', `${safeBottom}px`);
    };
    const scheduleFooterCheck = () => {
        if (!positionFrame) positionFrame = window.requestAnimationFrame(avoidFooterPhone);
    };
    window.addEventListener('scroll', scheduleFooterCheck, { passive: true });
    window.addEventListener('resize', scheduleFooterCheck);
    window.addEventListener('load', scheduleFooterCheck, { once: true });
    document.fonts?.ready?.then(scheduleFooterCheck);
    scheduleFooterCheck();

    let closeFallback;

    const finishClose = () => {
        if (!panel.classList.contains('is-closing')) return;
        window.clearTimeout(closeFallback);
        panel.hidden = true;
        panel.classList.remove('is-opening', 'is-closing');
        widget.classList.remove('is-open');
        openButton.setAttribute('aria-expanded', 'false');
    };

    const openPanel = () => {
        window.clearTimeout(closeFallback);
        panel.hidden = false;
        panel.classList.remove('is-closing', 'is-opening');
        void panel.offsetWidth;
        widget.classList.add('is-open');
        panel.classList.add('is-opening');
        openButton.setAttribute('aria-expanded', 'true');
        input?.focus();
    };

    const closePanel = () => {
        if (panel.hidden || panel.classList.contains('is-closing')) return;
        panel.classList.remove('is-opening');
        panel.classList.add('is-closing');
        closeFallback = window.setTimeout(finishClose, 450);
    };

    openButton.addEventListener('click', () => {
        if (panel.hidden) openPanel();
        else closePanel();
    });

    closeButton?.addEventListener('click', closePanel);

    panel.addEventListener('animationend', event => {
        if (event.target !== panel) return;
        if (event.animationName === 'support-chat-open')
            panel.classList.remove('is-opening');
        else if (event.animationName === 'support-chat-close')
            finishClose();
    });
})();
