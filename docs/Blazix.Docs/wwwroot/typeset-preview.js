// @ts-check
// The typeset builder's specimen frame (/view/typeset/docs): applies the builder's choices as the --preview-* variables
// of the specimen's wrapper, which its styles read, and loads the fonts they name. A classic script first in the wrapper,
// so the choices in the query string apply before the specimen is parsed; the builder then sends each change as a
// message, as shadcn's frame takes them.
// The builder's undo and redo keys work in the frame too: it passes them on to the builder.
(() => {
  const script = /** @type {HTMLScriptElement} */ (document.currentScript);
  /** @type {{ defaults: Record<string, string>, fonts: Record<string, { family: string, stylesheet: string }>,
   *           measures: Record<string, string>, values: Record<string, string[]> }} */
  const config = JSON.parse(script.dataset.config ?? '{}');
  const wrapper = /** @type {HTMLElement} */ (script.parentElement);
  const loaded = new Set();

  /**
   * @param {string} key
   * @param {unknown} value
   */
  function accepts(key, value) {
    if (typeof value !== 'string') return false;
    if (key === 'body' || key === 'mono') return value in config.fonts;
    if (key === 'heading') return value === 'inherit' || value in config.fonts;
    return config.values[key]?.includes(value) ?? false;
  }

  /** @param {Record<string, unknown>} raw */
  function read(raw) {
    /** @type {Record<string, string>} */
    const params = { ...config.defaults };
    for (const key of Object.keys(params)) {
      const value = raw[key];
      if (accepts(key, value)) params[key] = /** @type {string} */ (value);
    }
    return params;
  }

  /** @param {string} id */
  function load(id) {
    const font = config.fonts[id];
    if (!font || loaded.has(id)) return;
    loaded.add(id);
    const link = document.createElement('link');
    link.rel = 'stylesheet';
    link.href = font.stylesheet;
    document.head.append(link);
  }

  /** @param {Record<string, string>} params */
  function apply(params) {
    const heading = params.heading === 'inherit' ? params.body : params.heading;
    /** @type {Record<string, string | undefined>} */
    const values = {
      '--preview-size': `${params.scale}px`,
      '--preview-leading': params.leading,
      '--preview-flow': params.flow,
      '--preview-measure': config.measures[params.measure],
      '--preview-font': config.fonts[params.body]?.family,
      '--preview-font-heading': config.fonts[heading]?.family,
      '--preview-font-mono': config.fonts[params.mono]?.family,
    };
    for (const [name, value] of Object.entries(values)) {
      if (value) wrapper.style.setProperty(name, value);
    }
    [params.body, heading, params.mono].forEach(load);
  }

  apply(read(Object.fromEntries(new URLSearchParams(location.search))));

  addEventListener('message', (e) => {
    if (e.origin !== location.origin || e.source !== parent || e.data?.type !== 'typeset-params' || typeof e.data.data !== 'object') return;
    apply(read(e.data.data));
  });

  /** @param {EventTarget | null} target */
  const isTyping = (target) => (target instanceof HTMLElement && target.isContentEditable) || target instanceof HTMLInputElement ||
    target instanceof HTMLTextAreaElement || target instanceof HTMLSelectElement;

  document.addEventListener('keydown', (e) => {
    if (parent === window || !(e.metaKey || e.ctrlKey) || isTyping(e.target)) return;
    const key = e.key.toLowerCase();
    const command = (key === 'z' && e.shiftKey) || (key === 'y' && e.ctrlKey) ? 'redo' : key === 'z' ? 'undo' : null;
    if (!command) return;
    e.preventDefault();
    parent.postMessage({ type: 'typeset-command', command }, location.origin);
  });
})();
