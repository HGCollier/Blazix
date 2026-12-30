// @ts-check
//
// Opening a select or a menu on mouse press (after Base UI's useClick), so that one press can open it,
// drag to an item and choose it on release. .NET decides, as for a click: this tells it about the press,
// and it ignores the click that ends the same press. Touch, the keyboard and assistive technology click.

import { call, isDisabled, lastPointer, on } from './dom.js';

// How far outside the trigger a release still counts as on it.
const EDGE = 2;

/** The mouse press on a trigger that's still down. Shared, as a menubar's menus switch during one press. */
let down = /** @type {{ at: number, trigger: HTMLElement } | null} */ (null);

/** The press that opened a popup, while it's down: its trigger, and how long it's been held in milliseconds. */
export const openingPress = () => (down ? { trigger: down.trigger, held: performance.now() - down.at } : null);

/**
 * @param {{
 *   dotnet: import('./dom.js').DotNetRef,
 *   triggerOf: (target: EventTarget | null) => HTMLElement | null,
 *   isOpen: (trigger: HTMLElement) => boolean,
 *   ignore?: (trigger: HTMLElement) => boolean,
 *   contains: (node: Node) => boolean,
 * }} config `ignore` leaves a press to its click; `contains` is what a release inside keeps open.
 */
export function bindPress({ dotnet, triggerOf, isOpen, ignore, contains }) {
  /** @type {(() => void) | null} */ let send = null;
  /** @type {(() => void) | null} */ let offUp = null;
  let frame = 0;

  function flush() {
    cancelAnimationFrame(frame);
    const next = send;
    send = null;
    next?.();
  }

  const offDown = on(document, 'mousedown', (/** @type {MouseEvent} */ event) => {
    const trigger = triggerOf(event.target);
    if (!trigger || event.button !== 0 || event.defaultPrevented || lastPointer().type === 'touch') return;
    if (isDisabled(trigger) || ignore?.(trigger)) return;
    offUp?.();
    const press = { at: performance.now(), trigger };
    const opens = !isOpen(trigger);
    if (opens) down = press;
    // After the browser has moved the focus to the trigger, so that it doesn't take it from the popup.
    send = () => call(dotnet, 'PressTrigger', trigger.id);
    frame = requestAnimationFrame(flush);

    offUp = on(window, 'mouseup', (/** @type {MouseEvent} */ up) => {
      if (up.button !== 0) return;
      offUp?.();
      offUp = null;
      flush();
      // The popup's own mouseup listener still needs to know about this press.
      setTimeout(() => { if (down === press) down = null; });
      const target = /** @type {Node} */ (up.target);
      if (trigger.contains(target)) return;
      call(dotnet, 'ReleaseTrigger');
      dropClick(trigger);
      const box = trigger.getBoundingClientRect();
      const near = up.clientX >= box.left - EDGE && up.clientX <= box.right + EDGE && up.clientY >= box.top - EDGE && up.clientY <= box.bottom + EDGE;
      if (opens && !near && !contains(target)) call(dotnet, 'RequestClose', 'cancel-open');
    }, { capture: true });
  });

  return () => {
    offDown();
    offUp?.();
    cancelAnimationFrame(frame);
  };
}

/**
 * A press on the trigger released on the popup clicks what holds both of them. That could be a label, which would
 * click the trigger again, or a row with a click handler of its own.
 * @param {HTMLElement} trigger
 */
function dropClick(trigger) {
  const off = on(window, 'click', (/** @type {MouseEvent} */ event) => {
    if (!(/** @type {Node} */ (event.target).contains(trigger))) return;
    event.preventDefault();
    event.stopPropagation();
  }, { capture: true });
  setTimeout(off);
}
