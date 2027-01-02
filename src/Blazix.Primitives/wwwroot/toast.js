// @ts-check
//
// The browser side of Toast. The viewport renders in the top layer as a persistent layer (it stays
// above, and live over, modal dialogs). This measures the toasts for stacking (--toast-height,
// --toast-offset-y, --toast-frontmost-height), runs each toast's timer and pauses them while the
// region is hovered or focused or the window is in the background, handles swipe to dismiss, and
// waits for a closing toast's exit animation before Blazor removes it. F6 focuses the region.
// Anchored toasts (in a Toast.Positioner) are placed against their anchor like any popup.
// --toast-swipe-movement-x/y are 0px at rest. Blazor rewrites a toast's style attribute when it
// renders a new one (--toast-index), so the variables set here are put back right after.

import { byId, call, on } from './core/dom.js';
import { HOST_STYLE, bindPersistentLayer } from './core/layers.js';
import { position } from './core/position.js';
import { animateIn, whenAnimationsFinish } from './core/presence.js';

const SWIPE_THRESHOLD = 40;

/** @typedef {{ swipeDirections: string[] }} ToastOptions */

/**
 * @param {import('./core/dom.js').DotNetRef} dotnet
 * @param {string} hostId
 * @param {ToastOptions} initial
 */
export function createToasts(dotnet, hostId, initial) {
  let options = initial;
  const host = byId(hostId);
  if (!host) return { dispose() {} };
  host.style.cssText = HOST_STYLE;
  try { host.showPopover(); } catch { /* not supported */ }
  const releaseLayer = bindPersistentLayer(host);

  const viewport = () => /** @type {HTMLElement | null} */ (host.querySelector('[data-blazix-toast-viewport]'));
  const toasts = () => /** @type {HTMLElement[]} */ ([...host.querySelectorAll('[data-blazix-toast]')]);

  /** @type {Map<HTMLElement, { delay: number, remaining: number, started: number, timer: ReturnType<typeof setTimeout> | undefined }>} */
  const timers = new Map();
  // The toasts laid out so far, with the data-blazix-timer their timer was last started for.
  /** @type {Map<HTMLElement, string | undefined>} */
  const known = new Map();
  /** @type {Map<HTMLElement, ReturnType<typeof position>>} */
  const positioned = new Map();
  /** @type {WeakMap<HTMLElement, Map<string, string>>} */
  const varsOf = new WeakMap();
  const setVar = (/** @type {HTMLElement} */ el, /** @type {string} */ name, /** @type {string} */ value) => {
    let vars = varsOf.get(el);
    if (!vars) varsOf.set(el, (vars = new Map()));
    vars.set(name, value);
    el.style.setProperty(name, value);
  };
  const restoreVars = (/** @type {HTMLElement} */ el) => {
    for (const [name, value] of varsOf.get(el) ?? []) {
      if (el.style.getPropertyValue(name) !== value) el.style.setProperty(name, value);
    }
  };
  let expanded = false;
  let windowBlurred = false;
  const paused = () => expanded || windowBlurred;

  function startTimer(/** @type {HTMLElement} */ toast) {
    const entry = timers.get(toast);
    if (!entry || entry.timer) return;
    // Paused when it was already due: it gets its whole time again, as in Base UI.
    if (entry.remaining <= 0) entry.remaining = entry.delay;
    entry.started = Date.now();
    entry.timer = setTimeout(() => {
      timers.delete(toast);
      call(dotnet, 'Close', toast.dataset.blazixToast);
    }, entry.remaining);
  }

  function dropTimer(/** @type {HTMLElement} */ toast) {
    clearTimeout(timers.get(toast)?.timer);
    timers.delete(toast);
  }

  function pauseTimers() {
    for (const entry of timers.values()) {
      if (!entry.timer) continue;
      clearTimeout(entry.timer);
      entry.timer = undefined;
      entry.remaining = Math.max(0, entry.remaining - (Date.now() - entry.started));
    }
  }

  function resumeTimers() {
    if (paused()) return;
    for (const toast of timers.keys()) startTimer(toast);
  }

  /** @param {HTMLElement} toast @param {boolean} value */
  function markExpanded(toast, value) {
    toast.toggleAttribute('data-expanded', value);
    for (const content of toast.querySelectorAll('[data-blazix-toast-content]')) content.toggleAttribute('data-expanded', value);
  }

  function setExpanded(/** @type {boolean} */ value) {
    if (expanded === value) return;
    expanded = value;
    viewport()?.toggleAttribute('data-expanded', value);
    for (const toast of toasts()) markExpanded(toast, value);
    if (value) pauseTimers();
    else resumeTimers();
  }

  // A toast closed from its own button takes the focus and the pointer with it, and Firefox then
  // fires neither focusout nor pointerleave: without this the region stays expanded (and paused).
  const syncExpanded = () => setExpanded(host.matches(':hover') || host.contains(document.activeElement));

  /** Starts placing new positioners against their anchors; stops for the ones that left. */
  function positionAnchored() {
    const current = /** @type {HTMLElement[]} */ ([...host.querySelectorAll('[data-blazix-toast-positioner]')]);
    for (const el of current) {
      if (positioned.has(el)) {
        positioned.get(el)?.update();
        continue;
      }
      el.style.position = 'fixed';
      const placement = () => JSON.parse(el.dataset.blazixPlacement ?? '{}');
      positioned.set(el, position(() => byId(placement().anchor), el, placement, {
        popup: () => /** @type {HTMLElement | null} */ (el.querySelector('[data-blazix-toast]')),
        arrow: () => /** @type {HTMLElement | null} */ (el.querySelector('[data-blazix-toast-arrow]')),
      }));
    }
    for (const [el, stop] of positioned) {
      if (!el.isConnected) {
        stop();
        positioned.delete(el);
      }
    }
  }

  /**
   * A toast's own height. CSS usually sizes a toast from the variables measured here (all take the
   * frontmost one's height while stacked), so its rendered height would only read those back: measure
   * it at height auto.
   * @param {HTMLElement} toast
   */
  function naturalHeight(toast) {
    const previous = toast.style.height;
    toast.style.height = 'auto';
    const height = toast.offsetHeight;
    toast.style.height = previous;
    return height;
  }

  // Newest first: each toast's offset is the height of the toasts in front of it.
  function layout() {
    layoutFrame = 0;
    // New toasts enter from data-starting-style. Mark them before anything below reads layout: that
    // computes their style, and a starting style set afterwards would be transitioned to, not from.
    for (const toast of toasts()) {
      if (known.has(toast)) continue;
      known.set(toast, undefined);
      sizes.observe(toast.querySelector('[data-blazix-toast-content]') ?? toast);
      setVar(toast, '--toast-swipe-movement-x', '0px');
      setVar(toast, '--toast-swipe-movement-y', '0px');
      markExpanded(toast, expanded);
      animateIn([toast]);
    }
    positionAnchored();
    const list = toasts().filter((toast) => !toast.hasAttribute('data-ending-style'));
    const heights = list.map(naturalHeight);
    let offset = 0;
    list.forEach((toast, index) => {
      setVar(toast, '--toast-height', `${heights[index]}px`);
      setVar(toast, '--toast-offset-y', `${offset}px`);
      offset += heights[index];
    });
    // Keep the last height while the last toast closes: at 0px it would squash as it slides out.
    if (list.length) viewport()?.style.setProperty('--toast-frontmost-height', `${heights[0]}px`);
    for (const toast of toasts()) {
      const start = toast.dataset.blazixTimer;
      if (known.get(toast) === start || toast.hasAttribute('data-ending-style')) continue;
      // New, or an update started its timer over (a loading toast that finished).
      known.set(toast, start);
      dropTimer(toast);
      const timeout = Number(toast.dataset.timeout ?? 0);
      if (timeout > 0) {
        timers.set(toast, { delay: timeout, remaining: timeout, started: 0, timer: undefined });
        if (!paused()) startTimer(toast);
      }
    }
    for (const toast of known.keys()) {
      if (!toast.isConnected) {
        known.delete(toast);
        dropTimer(toast);
      }
    }
    // Measuring writes styles: those changes are ours, and would lay out again every frame.
    changes.takeRecords();
  }

  let layoutFrame = 0;
  const scheduleLayout = () => {
    layoutFrame ||= requestAnimationFrame(layout);
  };

  const changes = new MutationObserver((records) => {
    // Before the next paint: put back what Blazor's new style attribute dropped.
    for (const record of records) {
      if (record.attributeName === 'style') restoreVars(/** @type {HTMLElement} */ (record.target));
    }
    scheduleLayout();
  });
  changes.observe(host, {
    childList: true, characterData: true, subtree: true, attributes: true,
    attributeFilter: ['data-blazix-placement', 'data-blazix-timer', 'data-ending-style', 'style'],
  });
  const sizes = new ResizeObserver(scheduleLayout);
  layout();

  /** @type {{ toast: HTMLElement, id: string, pointerId: number, x: number, y: number, dx: number, dy: number } | null} */
  let swipe = null;

  const offs = [
    on(host, 'pointerenter', () => setExpanded(true)),
    on(host, 'pointerleave', () => {
      if (!host.contains(document.activeElement)) setExpanded(false);
    }),
    on(host, 'focusin', () => setExpanded(true)),
    on(host, 'focusout', (/** @type {FocusEvent} */ event) => {
      if (!host.contains(/** @type {Node | null} */ (event.relatedTarget)) && !host.matches(':hover')) setExpanded(false);
    }),
    on(document, 'pointerover', (/** @type {PointerEvent} */ event) => {
      if (expanded && !swipe && !host.contains(/** @type {Node} */ (event.target))) syncExpanded();
    }),
    on(window, 'blur', () => {
      windowBlurred = true;
      pauseTimers();
    }),
    on(window, 'focus', () => {
      windowBlurred = false;
      resumeTimers();
    }),
    on(document, 'keydown', (/** @type {KeyboardEvent} */ event) => {
      if (event.key !== 'F6' || !toasts().length) return;
      event.preventDefault();
      viewport()?.focus();
    }),
    on(host, 'pointerdown', (/** @type {PointerEvent} */ event) => {
      const target = /** @type {Element} */ (event.target);
      const toast = /** @type {HTMLElement | null} */ (target.closest('[data-blazix-toast]'));
      if (!toast || event.button !== 0 || target.closest('button,a,input,textarea,select,[data-swipe-ignore]')) return;
      swipe = { toast, id: toast.dataset.blazixToast ?? '', pointerId: event.pointerId, x: event.clientX, y: event.clientY, dx: 0, dy: 0 };
      toast.setPointerCapture?.(event.pointerId);
    }),
    on(document, 'pointermove', (/** @type {PointerEvent} */ event) => {
      if (!swipe || event.pointerId !== swipe.pointerId) return;
      const dirs = options.swipeDirections;
      let dx = event.clientX - swipe.x;
      let dy = event.clientY - swipe.y;
      // Movement the toast can't be dismissed in is damped, so it resists.
      if (!(dirs.includes('right') && dx > 0) && !(dirs.includes('left') && dx < 0)) dx = Math.sign(dx) * Math.sqrt(Math.abs(dx));
      if (!(dirs.includes('down') && dy > 0) && !(dirs.includes('up') && dy < 0)) dy = Math.sign(dy) * Math.sqrt(Math.abs(dy));
      swipe.dx = dx;
      swipe.dy = dy;
      swipe.toast.setAttribute('data-swiping', '');
      setVar(swipe.toast, '--toast-swipe-movement-x', `${dx}px`);
      setVar(swipe.toast, '--toast-swipe-movement-y', `${dy}px`);
    }),
    ...['pointerup', 'pointercancel'].map((type) => on(document, type, (/** @type {PointerEvent} */ event) => {
      if (!swipe || event.pointerId !== swipe.pointerId) return;
      const { toast, id, dx, dy } = swipe;
      swipe = null;
      const dirs = options.swipeDirections;
      /** @type {string | null} */
      let direction = null;
      if (dirs.includes('right') && dx > SWIPE_THRESHOLD) direction = 'right';
      else if (dirs.includes('left') && dx < -SWIPE_THRESHOLD) direction = 'left';
      else if (dirs.includes('down') && dy > SWIPE_THRESHOLD) direction = 'down';
      else if (dirs.includes('up') && dy < -SWIPE_THRESHOLD) direction = 'up';
      toast.removeAttribute('data-swiping');
      if (direction) {
        toast.setAttribute('data-swipe-direction', direction);
        call(dotnet, 'Close', id);
      } else {
        setVar(toast, '--toast-swipe-movement-x', '0px');
        setVar(toast, '--toast-swipe-movement-y', '0px');
      }
    })),
  ];

  return {
    /** Blazor rendered a toast as closing: wait for its exit animation, then let Blazor remove it. @param {string} id */
    async closing(id) {
      const find = () => toasts().find((el) => el.dataset.blazixToast === id);
      const toast = find();
      if (toast) {
        dropTimer(toast);
        await whenAnimationsFinish([toast]).done;
        // Added again meanwhile: what's there now is a new toast.
        if ((find() ?? toast) !== toast) return;
      }
      call(dotnet, 'Removed', id);
      requestAnimationFrame(() => {
        layout();
        if (expanded && !host.contains(document.activeElement)) syncExpanded();
      });
    },
    /** @param {ToastOptions} next */
    update(next) {
      options = next;
    },
    dispose() {
      for (const off of offs) off();
      cancelAnimationFrame(layoutFrame);
      changes.disconnect();
      sizes.disconnect();
      for (const stop of positioned.values()) stop();
      positioned.clear();
      pauseTimers();
      releaseLayer();
    },
  };
}
