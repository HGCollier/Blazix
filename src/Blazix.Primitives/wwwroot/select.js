// @ts-check
//
// The browser side of Select, on the shared popup layer. Options take real focus while the list is
// open (like menu items): arrows, Home/End and typeahead move it, Enter and Space choose, and every
// move is reported so C# knows the highlighted option. Closed, arrows on the trigger open the list,
// and typing picks the matching option without opening it, like a native select.
//
// alignItemWithTrigger: the popup is placed so the selected option's text sits over the trigger's
// value text (data-side="none"), falling back to normal placement when there isn't room for that.

import { byId, call, focus, isDisabled, isTypeaheadKey, labelOf, lastPointer, listTarget, on, usingKeyboard } from './core/dom.js';
import { createPopup } from './core/popup.js';
import { bindPress } from './core/press.js';
import { createTypeahead } from './core/typeahead.js';

const OPTION = '[role="option"]';
const PADDING = 5;
// Releasing the mouse on an option chooses it once the list has been open this long, or after a drag this far over the options.
const RELEASE_DELAY = 400;
const RELEASE_DRAG = 8;
// Keys typed within this many milliseconds of each other are one search.
const TYPEAHEAD_RESET = 750;

/** @typedef {{ loopFocus?: boolean, highlightItemOnHover?: boolean, typeahead?: boolean, alignItemWithTrigger?: boolean, triggerIds?: string[] }} SelectOptions */

/**
 * @param {import('./core/dom.js').DotNetRef} dotnet
 * @param {string} triggerId
 * @param {SelectOptions} initial
 */
export function createSelect(dotnet, triggerId, initial) {
  let id = triggerId;
  let options = initial;
  let open = false;
  /** @type {string | null | undefined} */ let reported;
  /** @type {(() => void)[]} */ let openOffs = [];
  const typeahead = createTypeahead(TYPEAHEAD_RESET);
  // The search on the closed trigger. .NET has the options, so it does the matching.
  /** @type {ReturnType<typeof setTimeout> | undefined} */ let typing;
  let missed = false;
  const trigger = () => byId(id);
  const popup = createPopup({ trigger, requestClose: (reason) => call(dotnet, 'RequestClose', reason) });
  const popupEl = () => popup.popup;

  const listEl = () => /** @type {HTMLElement | null} */ (popupEl()?.querySelector('[role="listbox"]') ?? (popupEl()?.getAttribute('role') === 'listbox' ? popupEl() : null));
  const options_ = () => /** @type {HTMLElement[]} */ ([...(popupEl()?.querySelectorAll(OPTION) ?? [])]).filter((el) => !isDisabled(el));
  const selected = () => /** @type {HTMLElement | null} */ (popupEl()?.querySelector(`${OPTION}[aria-selected="true"]`) ?? null);

  function syncHighlight() {
    const el = popupEl();
    if (!el) return;
    const active = /** @type {HTMLElement | null} */ (document.activeElement);
    const item = active && el.contains(active) ? /** @type {HTMLElement | null} */ (active.closest(OPTION)) : null;
    for (const h of el.querySelectorAll('[data-highlighted]')) if (h !== item) h.removeAttribute('data-highlighted');
    if (item && !item.hasAttribute('data-highlighted')) item.setAttribute('data-highlighted', '');
    const next = item?.id || null;
    if (next !== reported) {
      reported = next;
      call(dotnet, 'Notify', 'highlight', next);
    }
    updateScrollArrows();
  }

  function updateScrollArrows() {
    const list = listEl() ?? popupEl();
    const el = popupEl();
    if (!list || !el) return;
    const up = /** @type {HTMLElement | null} */ (el.querySelector('[data-blazix-select-scroll="up"]'));
    const down = /** @type {HTMLElement | null} */ (el.querySelector('[data-blazix-select-scroll="down"]'));
    const side = el.getAttribute('data-side');
    for (const arrow of [up, down]) if (side && arrow?.getAttribute('data-side') !== side) arrow?.setAttribute('data-side', side);
    const canUp = list.scrollTop > 1;
    const canDown = list.scrollTop + list.clientHeight < list.scrollHeight - 1;
    if (up) {
      up.hidden = !canUp;
      up.toggleAttribute('data-visible', canUp);
    }
    if (down) {
      down.hidden = !canDown;
      down.toggleAttribute('data-visible', canDown);
    }
  }

  /** Places the popup so the selected option's text sits over the trigger's value. False when it doesn't fit. */
  function alignWithTrigger() {
    const t = trigger();
    const el = popupEl();
    const host = el?.parentElement;
    const item = selected() ?? options_()[0];
    if (!t || !el || !host || !item) return false;
    const list = listEl() ?? el;
    host.style.left = '0px';
    host.style.top = '0px';
    const tr = t.getBoundingClientRect();
    host.style.setProperty('--anchor-width', `${tr.width}px`);
    host.style.setProperty('--anchor-height', `${tr.height}px`);
    const value = /** @type {HTMLElement} */ (t.querySelector('[data-blazix-select-value]') ?? t);
    const text = /** @type {HTMLElement} */ (item.querySelector('[data-blazix-select-item-text]') ?? item);
    const hostRect = host.getBoundingClientRect();
    const textRect = text.getBoundingClientRect();
    const itemRect = item.getBoundingClientRect();
    const valueRect = value.getBoundingClientRect();
    const view = { width: document.documentElement.clientWidth, height: document.documentElement.clientHeight };
    if (hostRect.height > view.height - PADDING * 2) return false;
    let left = valueRect.left - (textRect.left - hostRect.left);
    // Center the option on the trigger. The list scrolls to keep it there when the popup would overflow.
    let top = tr.top + tr.height / 2 - (itemRect.top - hostRect.top + itemRect.height / 2);
    const overflowTop = PADDING - top;
    const overflowBottom = top + hostRect.height - (view.height - PADDING);
    if (overflowTop > 0) {
      const scroll = Math.min(overflowTop, list.scrollHeight - list.clientHeight - list.scrollTop);
      list.scrollTop += scroll;
      top += overflowTop;
    } else if (overflowBottom > 0) {
      const scroll = Math.min(overflowBottom, list.scrollTop);
      list.scrollTop -= scroll;
      top -= overflowBottom;
    }
    // The trigger must stay covered: if shifting moved the popup off it, use normal placement.
    if (top > tr.top || top + hostRect.height < tr.bottom) return false;
    left = Math.min(Math.max(left, PADDING), Math.max(PADDING, view.width - hostRect.width - PADDING));
    host.style.left = `${Math.round(left)}px`;
    host.style.top = `${Math.round(top)}px`;
    host.style.setProperty('--transform-origin', `${Math.round(tr.left + tr.width / 2 - left)}px ${Math.round(tr.top + tr.height / 2 - top)}px`);
    host.setAttribute('data-side', 'none');
    el.setAttribute('data-side', 'none');
    return true;
  }

  /** @param {KeyboardEvent} event */
  function onKeyDown(event) {
    if (event.defaultPrevented) return;
    const list = options_();
    const current = list.indexOf(/** @type {HTMLElement} */ (document.activeElement));
    const to = listTarget(event.key, current, list.length - 1, options.loopFocus);
    if (to !== undefined) {
      event.preventDefault();
      typeahead.reset();
      list[to]?.focus();
      list[to]?.scrollIntoView({ block: 'nearest' });
      return;
    }
    switch (event.key) {
      case ' ':
        event.preventDefault();
        if (typeahead.active()) search(' ', list, current);
        else if (current >= 0) list[current].click();
        return;
      case 'Enter':
        event.preventDefault();
        if (current >= 0) list[current].click();
        return;
      default:
        if (isTypeaheadKey(event)) {
          event.preventDefault();
          search(event.key, list, current);
        }
    }
  }

  /** @param {string} key @param {HTMLElement[]} list @param {number} current */
  function search(key, list, current) {
    const index = typeahead(key, list.map(labelOf), current);
    if (index >= 0) {
      list[index].focus();
      list[index].scrollIntoView({ block: 'nearest' });
    }
  }

  let openedAt = 0;
  /** @type {number | null} */ let dragFrom = null;
  let dragged = false;
  /** @type {Element | null} */ let pressedOption = null;

  const optionOf = (/** @type {EventTarget | null} */ target) =>
    /** @type {HTMLElement | null} */ (target instanceof Element ? target.closest(OPTION) : null);

  /** @param {PointerEvent} event */
  function onPointerDown(event) {
    pressedOption = optionOf(event.target);
    dragFrom = null;
  }

  /**
   * A press that started on the trigger, or on another option, chooses the option it's released on. Opening can place
   * an option under the pointer, so not right away; and the selected one takes a longer hold, not a drag.
   * @param {MouseEvent} event
   */
  function onMouseUp(event) {
    const option = optionOf(event.target);
    const pressed = pressedOption;
    pressedOption = null;
    dragFrom = null;
    // Pressed and released on the same option: its click chooses it.
    if (!option || option === pressed || isDisabled(option) || lastPointer().type === 'touch') return;
    const held = performance.now() - openedAt >= RELEASE_DELAY;
    if (held || (dragged && option.getAttribute('aria-selected') !== 'true')) option.click();
  }

  /** @param {PointerEvent} event */
  function onPointerMove(event) {
    if (event.pointerType === 'mouse' && event.buttons === 1 && optionOf(event.target)) {
      dragFrom ??= event.clientY;
      if (Math.abs(event.clientY - dragFrom) >= RELEASE_DRAG) dragged = true;
    }
    if (event.pointerType === 'touch' || !lastPointer().moved || options.highlightItemOnHover === false) return;
    const item = /** @type {HTMLElement | null} */ (/** @type {Element} */ (event.target).closest(OPTION));
    if (item && !isDisabled(item) && document.activeElement !== item) item.focus({ preventScroll: true });
  }

  const triggerOf = (/** @type {EventTarget | null} */ target) =>
    (options.triggerIds?.length ? options.triggerIds : [id]).map(byId).find((el) => target instanceof Node && el?.contains(target)) ?? null;

  const triggerOffs = [
    bindPress({ dotnet, triggerOf, isOpen: (el) => open && el.id === id, contains: popup.contains }),
    on(document, 'keydown', (/** @type {KeyboardEvent} */ event) => {
      const t = trigger();
      if (!t || event.target !== t || event.defaultPrevented || isDisabled(t) || open) return;
      if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
        event.preventDefault();
        call(dotnet, 'RequestOpen', 'list-navigation', event.key === 'ArrowUp' ? 'last' : 'selected');
      } else if (options.typeahead && isTypeaheadKey(event) && (event.key !== ' ' || (typing && !missed))) {
        // Closed, typing picks the matching option, like a native select. A space opens the list, except in a search.
        event.preventDefault();
        call(dotnet, 'Notify', typing ? 'typeahead' : 'typeahead-start', event.key);
        endTyping();
        typing = setTimeout(endTyping, TYPEAHEAD_RESET);
      }
    }),
    on(document, 'focusout', (/** @type {FocusEvent} */ event) => {
      if (event.target === trigger()) endTyping();
    }),
  ];

  function endTyping() {
    clearTimeout(typing);
    typing = undefined;
    missed = false;
  }

  function detach() {
    for (const off of openOffs) off();
    openOffs = [];
  }

  return {
    /** @param {import('./core/popup.js').ShowOptions & { focus?: string, alignItemWithTrigger?: boolean }} next */
    show(next) {
      const wasOpen = open;
      open = true;
      detach();
      endTyping();
      reported = undefined;
      // Touch screens get normal placement.
      const align = next.alignItemWithTrigger && lastPointer().type !== 'touch';
      popup.show({ ...next, initialFocus: 'none' });
      if (!wasOpen && align) {
        popup.stopPositioning();
        if (!alignWithTrigger()) popup.show({ ...next, initialFocus: 'none' });
      }
      const host = byId(next.hosts.at(-1));
      if (host) {
        openOffs.push(on(host, 'keydown', onKeyDown));
        openOffs.push(on(host, 'pointermove', onPointerMove));
        openOffs.push(on(host, 'pointerdown', onPointerDown));
        openOffs.push(on(host, 'mouseup', onMouseUp));
        openOffs.push(on(host, 'focusin', syncHighlight));
        openOffs.push(on(host, 'scroll', updateScrollArrows, { capture: true, passive: true }));
        // Hovering a scroll arrow scrolls the list.
        /** @type {ReturnType<typeof setInterval> | undefined} */
        let scrolling;
        openOffs.push(on(host, 'pointerover', (/** @type {PointerEvent} */ event) => {
          const arrow = /** @type {HTMLElement | null} */ (/** @type {Element} */ (event.target).closest('[data-blazix-select-scroll]'));
          clearInterval(scrolling);
          if (!arrow) return;
          const list = listEl() ?? popupEl();
          scrolling = setInterval(() => {
            if (!list) return;
            list.scrollTop += arrow.dataset.blazixSelectScroll === 'up' ? -12 : 12;
            updateScrollArrows();
          }, 16);
        }));
        openOffs.push(() => clearInterval(scrolling));
        const observer = new MutationObserver(() => syncHighlight());
        observer.observe(host, { childList: true, subtree: true, attributes: true, attributeFilter: ['aria-disabled', 'aria-selected', 'data-side'] });
        openOffs.push(() => observer.disconnect());
      }
      if (!wasOpen) {
        openedAt = performance.now();
        dragFrom = null;
        dragged = false;
        pressedOption = null;
        const list = options_();
        const target = next.focus === 'last' ? list.at(-1)
          : selected() ?? (usingKeyboard() ? list[0] : null);
        focus(target ?? popupEl());
        target?.scrollIntoView({ block: 'nearest' });
        updateScrollArrows();
      }
    },
    /** @param {boolean} restore */
    hide(restore) {
      open = false;
      detach();
      typeahead.reset();
      return popup.hide(restore, popup.options?.finalFocusId ?? null);
    },
    restoreFocus: popup.restoreFocus,
    /** @param {string} triggerIdNext @param {SelectOptions} next */
    setTrigger(triggerIdNext, next) {
      id = triggerIdNext;
      options = next;
    },
    typeaheadMissed() {
      missed = true;
    },
    dispose() {
      detach();
      endTyping();
      for (const off of triggerOffs) off();
      popup.dispose();
    },
  };
}
