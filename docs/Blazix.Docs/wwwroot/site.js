// @ts-check
// The docs site's own browser code: theme, table-of-contents tracking, search keys, sidebar scroll.
// No single-character shortcuts (WCAG 2.1.4): they fire by accident for speech input and keyboard users.
// Everything here is site chrome; the components it documents load their own JS.

const THEME_COLORS = { light: '#ffffff', dark: '#09090b' };

/** @param {boolean} dark */
function applyTheme(dark) {
  const root = document.documentElement;
  // Switch at once (like next-themes' disableTransitionOnChange): while this attribute is
  // on, <html>'s data-theme-switching variants turn every transition off, so colors don't fade.
  root.setAttribute('data-theme-switching', '');
  root.classList.toggle('dark', dark);
  root.style.colorScheme = dark ? 'dark' : 'light';
  document.querySelector('meta[name="theme-color"]')?.setAttribute('content', dark ? THEME_COLORS.dark : THEME_COLORS.light);
  void getComputedStyle(document.body).opacity; // apply the new colors with transitions off
  setTimeout(() => root.removeAttribute('data-theme-switching'), 1);
}

export function toggleTheme() {
  const dark = !document.documentElement.classList.contains('dark');
  try {
    localStorage.setItem('theme', dark ? 'dark' : 'light');
  } catch {
    // Storage can be off; the toggle still works for this page.
  }
  applyTheme(dark);
}

// Another page of the site switched the theme: follow it, as next-themes does. The blocks page shows each block in a
// frame, so its previews switch with the surrounding page (the event comes to every other page of the origin).
addEventListener('storage', (e) => {
  if (e.key !== 'theme' && e.key !== null) {
    return;
  }
  const theme = e.key === null ? null : e.newValue;
  const dark = theme === 'dark' || ((theme === null || theme === 'system') && matchMedia('(prefers-color-scheme: dark)').matches);
  if (dark !== document.documentElement.classList.contains('dark')) {
    applyTheme(dark);
  }
});

/** @param {EventTarget | null} target */
export function isTyping(target) {
  return (target instanceof HTMLElement && target.isContentEditable) || target instanceof HTMLInputElement ||
    target instanceof HTMLTextAreaElement || target instanceof HTMLSelectElement;
}

const reducedMotion = () => matchMedia('(prefers-reduced-motion: reduce)').matches;

/**
 * Moves focus to an in-page link's target, as following a fragment does, so the skip link and the table of contents
 * take keyboard and screen reader users there too. An element that isn't focusable gets tabindex="-1".
 * @param {HTMLElement} target
 */
function focusTarget(target) {
  if (!target.matches('a[href], button, input, select, textarea, [tabindex], [contenteditable]')) target.setAttribute('tabindex', '-1');
  target.focus({ preventScroll: true });
}

// In-page links (#usage): with <base href="/"> the browser resolves them against the site root and leaves the page.
// Scroll to the target instead, move focus there, and put the fragment on the current URL.
document.addEventListener('click', (e) => {
  if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
  const link = /** @type {HTMLElement} */ (e.target).closest?.('a[href^="#"]');
  if (!link) return;
  const id = decodeURIComponent(/** @type {HTMLAnchorElement} */ (link).getAttribute('href')?.slice(1) ?? '');
  if (!id) {
    // A bare "#", the placeholder the examples and blocks link to: stay on this page and go to its top, as the link
    // does without <base href="/">. The click still reaches the link's own handlers (a menu item it selects).
    e.preventDefault();
    history.pushState(history.state, '', `${location.pathname}${location.search}#`);
    scrollTo({ top: 0, behavior: reducedMotion() ? 'auto' : 'smooth' });
    return;
  }
  e.preventDefault();
  e.stopPropagation();
  history.pushState(history.state, '', `${location.pathname}${location.search}#${encodeURIComponent(id)}`);
  const target = document.getElementById(id);
  if (!target) return;
  target.scrollIntoView({ behavior: reducedMotion() ? 'auto' : 'smooth', block: 'start' });
  focusTarget(target);
}, true);

/**
 * ⌘K or Ctrl+K opens the search dialog, unless you're typing somewhere.
 * @param {{ invokeMethodAsync: (name: string) => Promise<unknown> }} dotnet
 */
export function watchSearchKeys(dotnet) {
  /** @param {KeyboardEvent} e */
  const onKey = (e) => {
    if (!(e.key === 'k' && (e.metaKey || e.ctrlKey)) || isTyping(e.target)) return;
    e.preventDefault();
    dotnet.invokeMethodAsync('Toggle').catch(() => {});
  };
  document.addEventListener('keydown', onKey);
  return { dispose: () => document.removeEventListener('keydown', onKey) };
}

/**
 * Marks the table-of-contents link of the heading that's at the top of the viewport (data-active).
 * @param {HTMLElement | null} toc Null when the list was removed before the call arrived.
 */
export function watchToc(toc) {
  if (!toc) return { dispose: () => {} };
  /** @type {IntersectionObserver | undefined} */
  let observer;
  const connect = () => {
    observer?.disconnect();
    const links = /** @type {HTMLAnchorElement[]} */ ([...toc.querySelectorAll('a[href^="#"]')]);
    const ids = links.map((a) => decodeURIComponent(a.hash.slice(1)));
    observer = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        if (!entry.isIntersecting) continue;
        for (const a of links) {
          const active = a.hash.slice(1) === entry.target.id;
          a.setAttribute('data-active', String(active));
          if (active) a.setAttribute('aria-current', 'location');
          else a.removeAttribute('aria-current');
        }
      }
    }, { rootMargin: '0% 0% -80% 0%' });
    for (const id of ids) {
      const heading = document.getElementById(id);
      if (heading) observer.observe(heading);
    }
  };
  connect();
  const mutations = new MutationObserver(connect);
  mutations.observe(toc, { childList: true, subtree: true });
  return { dispose: () => { observer?.disconnect(); mutations.disconnect(); } };
}

/**
 * The search dialog's list: filters as you type, moves the selection with the arrow keys, Enter follows it,
 * and ⌘C/Ctrl+C copies the selected component's install command. The footer (data-search-footer) says what
 * Enter and ⌘C do for the selection.
 * @param {HTMLInputElement | null} input
 * @param {HTMLElement | null} list
 * @param {HTMLElement | null} footer
 * Null when the dialog closed before the call arrived.
 */
export function searchList(input, list, footer) {
  if (!input || !list || !footer) return { dispose: () => {} };
  const dialog = input.closest('[role=dialog]') ?? document;
  const empty = dialog.querySelector('[data-search-empty]');
  const status = dialog.querySelector('[data-search-status]');
  /** @type {ReturnType<typeof setTimeout> | undefined} */
  let announce;
  // A moment after typing stops, say how many pages match (a status message: focus stays in the input).
  const announceCount = () => {
    clearTimeout(announce);
    announce = setTimeout(() => {
      const count = items().length;
      if (status) status.textContent = count === 0 ? 'No results found.' : `${count} ${count === 1 ? 'result' : 'results'}.`;
    }, 600);
  };
  const items = () => /** @type {HTMLElement[]} */ ([...list.querySelectorAll('[data-search-item]')]).filter((el) => !el.hidden);
  /** @param {HTMLElement | undefined} item */
  const select = (item) => {
    for (const el of list.querySelectorAll('[data-search-item]')) {
      el.setAttribute('data-selected', String(el === item));
      el.setAttribute('aria-selected', String(el === item));
    }
    if (item) {
      input.setAttribute('aria-activedescendant', item.id);
      item.scrollIntoView({ block: 'nearest' });
    } else {
      input.removeAttribute('aria-activedescendant');
    }
    const copy = item?.dataset.copy ?? '';
    const action = footer.querySelector('[data-search-action]');
    if (action) action.textContent = item ? 'Go to Page' : '';
    for (const el of /** @type {NodeListOf<HTMLElement>} */ (footer.querySelectorAll('[data-search-copy]'))) el.hidden = copy === '';
    const text = footer.querySelector('[data-search-copy-text]');
    if (text) text.textContent = copy;
  };
  const filter = () => {
    const query = input.value.trim().toLowerCase();
    let any = false;
    for (const group of list.querySelectorAll('[data-search-group]')) {
      let shown = false;
      for (const el of /** @type {NodeListOf<HTMLElement>} */ (group.querySelectorAll('[data-search-item]'))) {
        const text = `${el.dataset.value ?? ''} ${el.dataset.keywords ?? ''}`.toLowerCase();
        // Full-text results come from .NET (SearchIndex), already matched to what was typed.
        el.hidden = !el.hasAttribute('data-search-keep') && query !== '' && !text.includes(query);
        shown ||= !el.hidden;
      }
      /** @type {HTMLElement} */ (group).hidden = !shown;
      any ||= shown;
    }
    empty?.toggleAttribute('hidden', any);
    select(items()[0]);
    if (query !== '') announceCount();
  };
  /** @param {KeyboardEvent} e */
  const onKey = (e) => {
    // An input method's keys, such as the Enter that accepts a candidate, aren't the list's (as cmdk has it).
    if (e.isComposing || e.keyCode === 229) return;
    const all = items();
    const current = all.findIndex((el) => el.getAttribute('data-selected') === 'true');
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault();
      if (all.length === 0) return;
      const next = e.key === 'ArrowDown' ? (current + 1) % all.length : (current - 1 + all.length) % all.length;
      select(all[next]);
    } else if (e.key === 'Home' && e.ctrlKey) {
      e.preventDefault();
      select(all[0]);
    } else if (e.key === 'End' && e.ctrlKey) {
      e.preventDefault();
      select(all[all.length - 1]);
    } else if (e.key === 'Enter' && current >= 0) {
      e.preventDefault();
      all[current].click();
    } else if (e.key === 'c' && (e.metaKey || e.ctrlKey) && input.selectionStart === input.selectionEnd && current >= 0) {
      const copy = all[current].dataset.copy;
      if (copy) {
        e.preventDefault();
        navigator.clipboard?.writeText(copy).catch(() => {});
      }
    }
  };
  /** @param {PointerEvent} e */
  const onMove = (e) => {
    const item = /** @type {HTMLElement | null} */ (/** @type {HTMLElement} */ (e.target).closest('[data-search-item]'));
    if (item && item.getAttribute('data-selected') !== 'true') select(item);
  };
  // Full-text results arrive after the filtering: update the empty message, and select one if nothing is.
  const results = new MutationObserver(() => {
    const any = items().length > 0;
    empty?.toggleAttribute('hidden', any);
    if (input.value.trim() !== '') announceCount();
    if (!items().some((el) => el.getAttribute('data-selected') === 'true')) select(items()[0]);
  });
  results.observe(list, { childList: true, subtree: true });
  input.addEventListener('input', filter);
  input.addEventListener('keydown', onKey);
  list.addEventListener('pointermove', onMove);
  filter();
  return {
    dispose: () => {
      results.disconnect();
      clearTimeout(announce);
      input.removeEventListener('input', filter);
      input.removeEventListener('keydown', onKey);
      list.removeEventListener('pointermove', onMove);
    },
  };
}

/**
 * Focuses the code in a container: "View Code" shows an example's whole source and removes itself, and focus would
 * otherwise drop to the page.
 * @param {HTMLElement | null} container
 */
export function focusCode(container) {
  /** @type {HTMLElement | null | undefined} */ (container?.querySelector('pre[tabindex], code[tabindex]'))?.focus({ preventScroll: true });
}

/**
 * Scrolls the sidebar so the active page's link is in view after navigating.
 * @param {HTMLElement | null} container Null when the sidebar was removed before the call arrived.
 */
export function revealActive(container) {
  if (!container) return;
  // The registry's SidebarMenuButton marks the active page with a bare data-active attribute.
  const active = container.querySelector('[data-active]');
  if (!active) return;
  const box = container.getBoundingClientRect();
  const rect = active.getBoundingClientRect();
  if (rect.top < box.top || rect.bottom > box.bottom) {
    container.scrollTop += rect.top - box.top - (container.clientHeight - rect.height) / 2;
  }
}

/**
 * Copies the docs page's Markdown, from the address the app or the static site serves it at. Resolves false when it
 * can't be fetched or the clipboard refused.
 * @param {string} url
 */
export async function copyPage(url) {
  const text = fetch(url).then(async (response) => {
    if (!response.ok) throw new Error(`${url}: ${response.status}`);
    return new Blob([await response.text()], { type: 'text/plain' });
  });
  try {
    // Written as a promise, within the click: Safari refuses a write that only starts once the fetch is done.
    await navigator.clipboard.write([new ClipboardItem({ 'text/plain': text })]);
    return true;
  } catch {
    return false;
  }
}
