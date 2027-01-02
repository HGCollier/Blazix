// @ts-check
//
// The browser side of Slider. Blazor owns the values and renders every position; this turns
// pointer drags and key presses into values (snapped to the step, kept apart by the minimum
// distance, neighbours pushed along), writes the thumb and indicator positions at once so dragging
// stays smooth on Blazor Server, and reports each change (Change) and the end of a drag (Commit).
//
// Each thumb holds a visually hidden <input type="range"> that takes focus, so screen readers get
// a native slider; its arrow keys are handled here to add Shift for the large step.

import { byId, call, isRTL, on } from './core/dom.js';

/**
 * @typedef {{
 *   min: number, max: number, step: number, largeStep: number, minStepsBetweenValues: number,
 *   orientation: 'horizontal' | 'vertical', thumbAlignment: 'center' | 'edge', disabled: boolean, readOnly: boolean,
 *   values: number[],
 * }} SliderOptions
 */

/** How many decimals a number has, also when it prints as 1e-7. @param {number} value */
function decimals(value) {
  const [digits, exponent = '0'] = String(value).split('e');
  return Math.max(0, (digits.split('.')[1] ?? '').length - Number(exponent));
}

/** @param {number} value @param {SliderOptions} o */
function snap(value, o) {
  const steps = Math.round((value - o.min) / o.step);
  const snapped = Number((o.min + steps * o.step).toFixed(Math.max(decimals(o.step), decimals(o.min))));
  return Math.min(o.max, Math.max(o.min, snapped));
}

/**
 * Moves one thumb, pushing its neighbours to keep the minimum distance; never past the ends.
 * @param {number[]} values @param {number} index @param {number} value @param {SliderOptions} o
 */
export function moveThumb(values, index, value, o) {
  const next = [...values];
  const gap = o.minStepsBetweenValues * o.step;
  const count = next.length;
  // The furthest this thumb can go while every other thumb still fits.
  const low = o.min + index * gap;
  const high = o.max - (count - 1 - index) * gap;
  next[index] = Math.min(high, Math.max(low, value));
  for (let j = index + 1; j < count; j++) next[j] = Math.max(next[j], next[j - 1] + gap);
  for (let j = index - 1; j >= 0; j--) next[j] = Math.min(next[j], next[j + 1] - gap);
  return next;
}

/**
 * @param {import('./core/dom.js').DotNetRef} dotnet
 * @param {string} controlId
 * @param {SliderOptions} initial
 */
export function createSlider(dotnet, controlId, initial) {
  let options = initial;
  /**
   * offset: from a pressed thumb's center to the pointer. moved: false until the pointer sets a value.
   * @type {{ index: number, pointerId: number, offset: number, moved: boolean } | null}
   */
  let drag = null;
  let frame = 0;

  const control = () => byId(controlId);
  const root = () => control()?.closest('[data-blazix-slider]') ?? null;
  const vertical = () => options.orientation === 'vertical';
  const percent = (/** @type {number} */ value) => (options.max > options.min ? ((value - options.min) / (options.max - options.min)) * 100 : 0);
  const inset = () => options.thumbAlignment === 'edge';

  /**
   * The size of a thumb along the control, which an inset thumb's travel leaves out. Kept in --slider-thumb-size on
   * the root too, where the indicator's position reads it (SliderGeometry in Slider.cs).
   */
  function thumbSize() {
    const el = root();
    const thumb = /** @type {HTMLElement | null} */ (el?.querySelector('[data-blazix-slider-thumb]') ?? null);
    if (!el || !thumb) return 0;
    const size = vertical() ? thumb.offsetHeight : thumb.offsetWidth;
    const css = `${size}px`;
    if (/** @type {HTMLElement} */ (el).style.getPropertyValue('--slider-thumb-size') !== css) {
      /** @type {HTMLElement} */ (el).style.setProperty('--slider-thumb-size', css);
    }
    return size;
  }

  // The thumb's size can change with the page's fonts and styles, and Blazor rewrites the root's style attribute when
  // the author's changes, so measure again whenever the control or a thumb resizes, and on every paint.
  const resizes = new ResizeObserver(() => { if (inset()) thumbSize(); });
  const observe = () => {
    const el = root();
    if (!el) return;
    resizes.disconnect();
    resizes.observe(el);
    for (const thumb of el.querySelectorAll('[data-blazix-slider-thumb]')) resizes.observe(thumb);
  };
  observe();
  if (inset()) thumbSize();

  /** The same CSS as SliderGeometry in Slider.cs. @param {number} at */
  const thumbCenter = (at) => `calc(${at}% + ${0.5 - at / 100} * var(--slider-thumb-size,0px))`;

  /** Writes positions at once, ahead of Blazor's render of the same values. @param {number[]} values */
  function paint(values) {
    const el = root();
    if (!el) return;
    const edge = vertical() ? 'bottom' : 'insetInlineStart';
    const size = vertical() ? 'height' : 'width';
    const edgeAligned = inset();
    if (edgeAligned) thumbSize();
    const rtl = !vertical() && isRTL(/** @type {HTMLElement} */ (el));
    for (const thumb of el.querySelectorAll('[data-blazix-slider-thumb]')) {
      const index = Number(/** @type {HTMLElement} */ (thumb).dataset.index ?? 0);
      if (values[index] === undefined) continue;
      const at = percent(values[index]);
      const style = (/** @type {HTMLElement} */ (thumb)).style;
      style[edge] = `${at}%`;
      if (edgeAligned) style.translate = vertical() ? `-50% ${at}%` : `${rtl ? '' : '-'}${at}% -50%`;
    }
    const indicator = /** @type {HTMLElement | null} */ (el.querySelector('[data-blazix-slider-indicator]'));
    if (indicator) {
      const range = values.length > 1;
      const start = range ? percent(values[0]) : 0;
      const end = percent(values[values.length - 1]);
      if (edgeAligned) {
        indicator.style[edge] = range ? thumbCenter(start) : '0%';
        indicator.style[size] = range
          ? `calc(${end - start}% - ${(end - start) / 100} * var(--slider-thumb-size,0px))`
          : thumbCenter(end);
      } else {
        indicator.style[edge] = `${start}%`;
        indicator.style[size] = `${end - start}%`;
      }
    }
  }

  /** @param {number[]} values @param {'drag' | 'keyboard'} [reason] */
  function change(values, commit = false, reason = 'drag') {
    options = { ...options, values };
    paint(values);
    if (commit) {
      cancelAnimationFrame(frame);
      frame = 0;
      call(dotnet, 'Change', values, true, reason);
      return;
    }
    frame ||= requestAnimationFrame(() => {
      frame = 0;
      call(dotnet, 'Change', options.values, false, reason);
    });
  }

  /** @param {PointerEvent} event @param {number} [offset] */
  function valueAt(event, offset = 0) {
    const el = control();
    if (!el) return options.min;
    const rect = el.getBoundingClientRect();
    // An inset thumb's center only travels between half a thumb in from either end.
    const thumb = inset() ? thumbSize() : 0;
    const travel = (vertical() ? rect.height : rect.width) - thumb;
    if (travel <= 0) return options.min;
    let fraction = vertical()
      ? (rect.bottom - event.clientY + offset - thumb / 2) / travel
      : (event.clientX - offset - rect.left - thumb / 2) / travel;
    if (!vertical() && isRTL(el)) fraction = 1 - fraction;
    return snap(options.min + Math.min(1, Math.max(0, fraction)) * (options.max - options.min), options);
  }

  /** The thumb a press at this value moves: the closest; between two equal ones, the one it moves away from. */
  function closestThumb(/** @type {number} */ value) {
    const values = options.values;
    let best = 0;
    for (let i = 1; i < values.length; i++) {
      const d = Math.abs(values[i] - value);
      const b = Math.abs(values[best] - value);
      if (d < b || (d === b && value > values[i])) best = i;
    }
    return best;
  }

  const focusThumb = (/** @type {number} */ index) => {
    const input = /** @type {HTMLElement | null} */ (root()?.querySelector(`[data-blazix-slider-input][data-index="${index}"]`) ?? null);
    input?.focus({ preventScroll: true });
  };

  const offs = [
    on(document, 'pointerdown', (/** @type {PointerEvent} */ event) => {
      const el = control();
      if (!el || !el.contains(/** @type {Node} */ (event.target)) || event.button !== 0) return;
      if (options.disabled || options.readOnly) return;
      event.preventDefault();
      const value = valueAt(event);
      const thumb = /** @type {HTMLElement | null} */ (/** @type {Element} */ (event.target).closest('[data-blazix-slider-thumb]'));
      const index = thumb ? Number(thumb.dataset.index ?? 0) : closestThumb(value);
      let offset = 0;
      if (thumb) {
        const rect = thumb.getBoundingClientRect();
        offset = vertical() ? event.clientY - (rect.top + rect.bottom) / 2 : event.clientX - (rect.left + rect.right) / 2;
      }
      drag = { index, pointerId: event.pointerId, offset, moved: !thumb };
      el.setPointerCapture?.(event.pointerId);
      focusThumb(index);
      call(dotnet, 'DragStart', index);
      // Pressing a thumb itself doesn't move it; pressing the track jumps the closest thumb there.
      if (!thumb) change(moveThumb(options.values, index, value, options));
    }),
    on(document, 'pointermove', (/** @type {PointerEvent} */ event) => {
      if (!drag || event.pointerId !== drag.pointerId) return;
      drag.moved = true;
      change(moveThumb(options.values, drag.index, valueAt(event, drag.offset), options));
    }),
    ...['pointerup', 'pointercancel'].map((type) => on(document, type, (/** @type {PointerEvent} */ event) => {
      if (!drag || event.pointerId !== drag.pointerId) return;
      if (drag.moved) change(options.values, true);
      drag = null;
      call(dotnet, 'DragEnd');
    })),
    on(document, 'keydown', (/** @type {KeyboardEvent} */ event) => {
      const input = /** @type {HTMLInputElement} */ (event.target);
      if (!input?.matches?.('[data-blazix-slider-input]') || root() !== input.closest('[data-blazix-slider]') || options.disabled || options.readOnly) return;
      const index = Number(input.dataset.index ?? 0);
      const current = options.values[index] ?? options.min;
      const step = event.shiftKey ? options.largeStep : options.step;
      const rtl = !vertical() && isRTL(input);
      let next;
      switch (event.key) {
        case 'ArrowUp': next = current + step; break;
        case 'ArrowDown': next = current - step; break;
        case 'ArrowRight': next = current + (rtl ? -step : step); break;
        case 'ArrowLeft': next = current - (rtl ? -step : step); break;
        case 'PageUp': next = current + options.largeStep; break;
        case 'PageDown': next = current - options.largeStep; break;
        case 'Home': next = options.min; break;
        case 'End': next = options.max; break;
        default: return;
      }
      event.preventDefault();
      change(moveThumb(options.values, index, snap(next, options), options), true, 'keyboard');
    }),
  ];

  return {
    /** @param {SliderOptions} next */
    update(next) {
      // Keep the values a drag is producing until Blazor has caught up with them.
      options = drag ? { ...next, values: options.values } : next;
      // Thumbs come and go with the values, and the alignment can change.
      observe();
      if (inset()) thumbSize();
    },
    /** Puts the thumbs back: .NET didn't take the values. @param {number[]} values */
    restore(values) {
      options = { ...options, values };
      paint(values);
      for (const input of /** @type {NodeListOf<HTMLInputElement>} */ (root()?.querySelectorAll('[data-blazix-slider-input]') ?? [])) {
        const value = values[Number(input.dataset.index ?? 0)];
        if (value !== undefined) input.value = String(value);
      }
    },
    dispose() {
      cancelAnimationFrame(frame);
      resizes.disconnect();
      for (const off of offs) off();
    },
  };
}
