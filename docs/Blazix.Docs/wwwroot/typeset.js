// @ts-check
// The typeset builder's browser side (/typeset): sends the choices to the specimen frame, previews a picker's item while
// the pointer or the keyboard rests on it (without committing it, as shadcn's preview override), loads the fonts the
// pickers show, keeps the URL in step, and passes undo and redo keys, from the page or the frame, to the builder.

const PARAMS_MESSAGE = 'typeset-params';
const COMMAND_MESSAGE = 'typeset-command';
const READY_MESSAGE = 'typeset-ready';

// How long the pointer must rest on an item before it previews, as shadcn's: moving on re-arms it. Clearing is at once.
const PREVIEW_DELAY_MS = 50;

const loadedStylesheets = new Set();

// noinspection JSUnusedGlobalSymbols
/** Whether shortcuts read with ⌘, as the menu shows them. */
export function isApplePlatform() {
  return /Mac|iPhone|iPad|iPod/.test(navigator.platform || navigator.userAgent);
}

/** @param {EventTarget | null} target */
function isTyping(target) {
  return (target instanceof HTMLElement && target.isContentEditable) || target instanceof HTMLInputElement ||
    target instanceof HTMLTextAreaElement || target instanceof HTMLSelectElement;
}

// noinspection JSUnusedGlobalSymbols
/**
 * @param {HTMLIFrameElement} frame The specimen frame.
 * @param {{ invokeMethodAsync: (name: string) => Promise<unknown> }} dotnet The builder: its Undo and Redo.
 * @param {Record<string, string>} initial The committed params.
 */
export function connect(frame, dotnet, initial) {
  /** @type {Record<string, string>} */
  let committed = initial;
  /** @type {Record<string, string> | null} */
  let override = null;
  /** @type {string | null} */
  let lastSent = null;
  /** @type {number | undefined} */
  let timer;

  // Only what differs from the last message: each one restyles the whole specimen.
  const send = (force = false) => {
    const params = override ? { ...committed, ...override } : committed;
    const json = JSON.stringify(params);
    if (!force && json === lastSent) return;
    lastSent = json;
    frame.contentWindow?.postMessage({ type: PARAMS_MESSAGE, data: params }, location.origin);
  };
  const onLoad = () => send(true);
  frame.addEventListener('load', onLoad);

  const cancel = () => {
    clearTimeout(timer);
    timer = undefined;
  };

  // A picker item marked data-typeset-param and data-typeset-value previews when it has the pointer or focus, which the
  // menu moves to the item the arrow keys reach. Not below md, where the pickers open over the card, as shadcn's.
  /** @param {Event} e */
  const onItem = (e) => {
    const item = /** @type {HTMLElement | null} */ (/** @type {HTMLElement} */ (e.target).closest?.('[data-typeset-param]'));
    if (!item || matchMedia('(max-width: 767px)').matches) return;
    const param = item.dataset.typesetParam ?? '';
    const value = item.dataset.typesetValue ?? '';
    cancel();
    timer = setTimeout(() => {
      timer = undefined;
      override = { [param]: value };
      send();
    }, PREVIEW_DELAY_MS);
  };
  // Leaving a picker's list reverts the preview, as closing it does (clear()).
  /** @param {MouseEvent} e */
  const onOut = (e) => {
    const list = /** @type {HTMLElement} */ (e.target).closest?.('[data-typeset-picker]');
    if (list && !(e.relatedTarget instanceof Node && list.contains(e.relatedTarget))) clear();
  };
  const clear = () => {
    cancel();
    if (override) {
      override = null;
      send();
    }
  };
  document.addEventListener('mousemove', onItem);
  document.addEventListener('focusin', onItem);
  document.addEventListener('mouseout', onOut);

  /** @param {string} command */
  const run = (command) => {
    if (command === 'undo') dotnet.invokeMethodAsync('Undo').catch(() => {});
    if (command === 'redo') dotnet.invokeMethodAsync('Redo').catch(() => {});
  };
  /** @param {KeyboardEvent} e */
  const onKey = (e) => {
    if (!(e.metaKey || e.ctrlKey) || isTyping(e.target)) return;
    const key = e.key.toLowerCase();
    const command = (key === 'z' && e.shiftKey) || (key === 'y' && e.ctrlKey) ? 'redo' : key === 'z' ? 'undo' : null;
    if (!command) return;
    e.preventDefault();
    run(command);
  };
  /** @param {MessageEvent} e */
  const onMessage = (e) => {
    if (e.origin !== location.origin || e.source !== frame.contentWindow) return;
    if (e.data?.type === COMMAND_MESSAGE) run(String(e.data.command));
    // The create page's frame listens only once WebAssembly runs it, after its load event: what was sent before is lost.
    if (e.data?.type === READY_MESSAGE) send(true);
  };
  document.addEventListener('keydown', onKey);
  addEventListener('message', onMessage);

  // noinspection JSUnusedGlobalSymbols
  return {
    /**
     * The params the builder committed, and the URL that keeps them, which replaces the current one, as nuqs' shallow
     * updates do: no history entry, and the page doesn't navigate.
     * @param {Record<string, string>} params
     * @param {string} url
     */
    commit(params, url) {
      committed = params;
      override = null;
      cancel();
      send();
      if (url !== location.pathname + location.search) history.replaceState(history.state, '', url);
    },
    clear,
    /** @param {string[]} stylesheets The fonts' stylesheets, loaded once each, for the pickers' samples. */
    loadFonts(stylesheets) {
      for (const href of stylesheets) {
        if (loadedStylesheets.has(href)) continue;
        loadedStylesheets.add(href);
        const link = document.createElement('link');
        link.rel = 'stylesheet';
        link.href = href;
        document.head.append(link);
      }
    },
    dispose() {
      cancel();
      frame.removeEventListener('load', onLoad);
      document.removeEventListener('mousemove', onItem);
      document.removeEventListener('focusin', onItem);
      document.removeEventListener('mouseout', onOut);
      document.removeEventListener('keydown', onKey);
      removeEventListener('message', onMessage);
    },
  };
}
