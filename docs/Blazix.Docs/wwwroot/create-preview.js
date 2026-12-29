// @ts-check
// The frame of the create page's preview (/view/create/preview-02): hands the create page's choices, which typeset.js sends it as the
// typeset builder's frame gets them, to the page's .NET side, and puts the style's class on <body> and the menu color's
// classes on the menus, as shadcn's frame does. The create page's undo and redo keys work in the frame too: it passes
// them on.

/** @param {EventTarget | null} target */
const isTyping = (target) => (target instanceof HTMLElement && target.isContentEditable) || target instanceof HTMLInputElement ||
  target instanceof HTMLTextAreaElement || target instanceof HTMLSelectElement;

// noinspection JSUnusedGlobalSymbols
/** @param {{ invokeMethodAsync: (name: string, ...args: unknown[]) => Promise<unknown> }} dotnet The preview: its Apply. */
export function connect(dotnet) {
  /** @param {MessageEvent} e */
  const onMessage = (e) => {
    if (e.origin !== location.origin || e.source !== parent || e.data?.type !== 'typeset-params' || typeof e.data.data !== 'object') return;
    dotnet.invokeMethodAsync('Apply', e.data.data).catch(() => {});
  };
  /** @param {KeyboardEvent} e */
  const onKey = (e) => {
    if (parent === window || !(e.metaKey || e.ctrlKey) || isTyping(e.target)) return;
    const key = e.key.toLowerCase();
    const command = (key === 'z' && e.shiftKey) || (key === 'y' && e.ctrlKey) ? 'redo' : key === 'z' ? 'undo' : null;
    if (!command) return;
    e.preventDefault();
    parent.postMessage({ type: 'typeset-command', command }, location.origin);
  };
  addEventListener('message', onMessage);
  document.addEventListener('keydown', onKey);
  // Asks for the choices made while the frame was starting, which had no listener to reach.
  if (parent !== window) parent.postMessage({ type: 'typeset-ready' }, location.origin);

  // The menu color, as shadcn's DesignSystemProvider gives it: inverted menus (cn-menu-target) take the dark class, and
  // translucent ones keep cn-menu-translucent, which the others trade for a data-menu-translucent attribute, so that a
  // later change can find them. Menus open later, so new elements get it too.
  let inverted = false;
  let translucent = false;
  let frame = 0;
  const updateMenus = () => {
    const menus = /** @type {NodeListOf<HTMLElement>} */ (document.querySelectorAll('.cn-menu-target, [data-menu-translucent]'));
    if (menus.length === 0) return;
    // No transitions while the classes change.
    menus.forEach((menu) => { menu.style.transition = 'none'; });
    menus.forEach((menu) => {
      if (menu.classList.contains('cn-menu-target')) menu.classList.toggle('dark', inverted);
      if (translucent) {
        menu.classList.add('cn-menu-translucent');
        menu.removeAttribute('data-menu-translucent');
      } else if (menu.classList.contains('cn-menu-translucent')) {
        menu.classList.remove('cn-menu-translucent');
        menu.setAttribute('data-menu-translucent', '');
      }
    });
    void document.body.offsetHeight;
    menus.forEach((menu) => { menu.style.transition = ''; });
  };
  const observer = new MutationObserver(() => {
    if (frame) return;
    frame = requestAnimationFrame(() => {
      frame = 0;
      updateMenus();
    });
  });

  // noinspection JSUnusedGlobalSymbols
  return {
    /** @param {...string} classes The style's and the base color's: style-nova, base-color-neutral. */
    setBody(...classes) {
      for (const name of [...document.body.classList]) {
        if (name.startsWith('style-') || name.startsWith('base-color-')) document.body.classList.remove(name);
      }
      document.body.classList.add(...classes);
    },
    /** @param {string} menuColor default, inverted, default-translucent or inverted-translucent. */
    setMenuColor(menuColor) {
      inverted = menuColor === 'inverted' || menuColor === 'inverted-translucent';
      translucent = menuColor === 'default-translucent' || menuColor === 'inverted-translucent';
      updateMenus();
      observer.observe(document.body, { childList: true, subtree: true });
    },
    dispose() {
      removeEventListener('message', onMessage);
      document.removeEventListener('keydown', onKey);
      observer.disconnect();
      cancelAnimationFrame(frame);
    },
  };
}
