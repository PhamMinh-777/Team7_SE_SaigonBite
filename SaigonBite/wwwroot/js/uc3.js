(() => {
    'use strict';
    const root = document.querySelector('[data-uc3]');
    if (!root) return;
    const search = root.querySelector('[data-uc3-search]');
    const filter = root.querySelector('[data-uc3-filter]');
    const items = Array.from(root.querySelectorAll('[data-uc3-item]'));
    const count = root.querySelector('[data-uc3-count]');
    const empty = root.querySelector('[data-uc3-empty]');
    const pager = root.querySelector('[data-uc3-pager]');
    const prev = root.querySelector('[data-uc3-prev]');
    const next = root.querySelector('[data-uc3-next]');
    const pageText = root.querySelector('[data-uc3-page]');
    const pageSize = 6;
    let page = 1;
    const normalize = value => (value || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/đ/g, 'd');
    function render(reset = false) {
        if (reset) page = 1;
        const term = normalize(search?.value).trim();
        const status = filter?.value || '';
        const matches = items.filter(item => (!status || item.dataset.status === status) && normalize(item.dataset.search).includes(term));
        const pages = Math.max(1, Math.ceil(matches.length / pageSize));
        page = Math.max(1, Math.min(page, pages));
        const visible = new Set(matches.slice((page - 1) * pageSize, page * pageSize));
        items.forEach(item => { item.hidden = !visible.has(item); });
        if (count) count.textContent = String(matches.length);
        if (empty) empty.hidden = matches.length !== 0;
        if (pager) pager.hidden = pages <= 1;
        if (prev) prev.disabled = page <= 1;
        if (next) next.disabled = page >= pages;
        if (pageText) pageText.textContent = `${page} / ${pages}`;
    }
    search?.addEventListener('input', () => render(true));
    filter?.addEventListener('change', () => render(true));
    prev?.addEventListener('click', () => { page--; render(); });
    next?.addEventListener('click', () => { page++; render(); });
    render();
    // Do not disable hidden fields, checkbox, or select: the server must receive them.
    root.addEventListener('submit', event => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement) || !form.hasAttribute('data-uc3-submit')) return;
        if (form.dataset.busy === '1') { event.preventDefault(); return; }
        if (form.dataset.confirm && !window.confirm(form.dataset.confirm)) { event.preventDefault(); return; }
        form.dataset.busy = '1';
        const button = event.submitter;
        if (button && !button.disabled) { button.dataset.uc3Locked = '1'; button.disabled = true; }
    });
    window.addEventListener('pageshow', () => {
        root.querySelectorAll('form[data-uc3-submit]').forEach(form => delete form.dataset.busy);
        root.querySelectorAll('[data-uc3-locked]').forEach(button => { button.disabled = false; delete button.dataset.uc3Locked; });
    });
})();
