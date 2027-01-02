// @ts-check
//
// The browser side of OTP Field: one input per character. Typing fills the slot and moves on,
// Backspace clears and moves back, arrows move, and a paste (or the browser's one-time-code autofill,
// which types the whole code into the first slot) is spread across the slots from where it lands.
// Blazor owns the value; this writes the slots at once, reports the new value and then shows the one
// .NET kept.

import { byId, isRTL, on } from './core/dom.js';

/** @typedef {{ length: number, pattern: string, disabled: boolean, readOnly: boolean }} OtpOptions */

/**
 * @param {import('./core/dom.js').DotNetRef} dotnet
 * @param {string} rootId
 * @param {OtpOptions} initial
 */
export function createOtpField(dotnet, rootId, initial) {
  let options = initial;
  let latest = 0;
  // Android keyboards report all typing as composition, so there it isn't waited for.
  const android = /android/i.test(navigator.userAgent);
  const root = () => byId(rootId);
  const slots = () => /** @type {HTMLInputElement[]} */ ([...(root()?.querySelectorAll('[data-blazix-otp-input]') ?? [])]);
  const allowed = (/** @type {string} */ c) => !options.pattern || new RegExp(options.pattern).test(c);
  const sanitize = (/** @type {string} */ text) => [...text.replace(/\s/g, '')].filter(allowed).join('');
  const value = () => slots().map((slot) => slot.value.slice(0, 1)).join('');
  const blocked = () => options.disabled || options.readOnly;

  /** @param {number} index */
  function focusSlot(index) {
    const list = slots();
    const slot = list[Math.max(0, Math.min(list.length - 1, index))];
    if (!slot) return;
    slot.focus();
    slot.select();
  }

  /** @param {string} text */
  function write(text) {
    slots().forEach((slot, index) => {
      if (slot.value !== (text[index] ?? '')) slot.value = text[index] ?? '';
    });
  }

  /**
   * Calls .NET and writes the value it kept into the slots, unless a later call will.
   * @param {string} method @param {...string} args
   * @returns {Promise<string | undefined>}
   */
  async function sync(method, ...args) {
    const id = ++latest;
    const kept = await dotnet.invokeMethodAsync(method, ...args).catch(() => undefined);
    if (id !== latest || typeof kept !== 'string') return undefined;
    write(kept);
    return kept;
  }

  /** Shows and reports a new value, and moves the focus from slot `index` to `target`. */
  async function change(/** @type {string} */ next, /** @type {string} */ reason, /** @type {number} */ index, target = index) {
    write(next);
    if (target !== index) focusSlot(target);
    const kept = await sync('SetValue', next, reason);
    if (kept !== undefined && kept !== next && slots().some((slot) => slot === document.activeElement)) focusSlot(index);
  }

  /** Puts the allowed characters of `text` in the slots from `index` on. False when there are none. */
  function fill(/** @type {number} */ index, /** @type {string} */ text, /** @type {string} */ reason) {
    const chars = sanitize(text).slice(0, options.length - index);
    if (!chars) return false;
    const current = value();
    change(current.slice(0, index) + chars + current.slice(index + chars.length), reason, index, Math.min(index + chars.length, options.length - 1));
    return true;
  }

  /** Takes the character out of slot `index`; those after it move up. */
  function remove(/** @type {number} */ index, target = index) {
    const current = value();
    const next = current.slice(0, index) + current.slice(index + 1);
    if (next !== current) change(next, 'input-clear', index, target);
  }

  /** The browser changed a slot itself: autofill, a password manager or an input method. */
  function edited(/** @type {number} */ index) {
    if (blocked()) return;
    const text = slots()[index].value;
    if (!text) change(value(), 'input-clear', index);
    else if (!fill(index, text, 'input-change')) sync('GetValue');
  }

  /** @param {Event} event */
  const slotOf = (event) => {
    const el = /** @type {HTMLInputElement} */ (event.target);
    if (!el?.matches?.('[data-blazix-otp-input]') || el.closest('[data-blazix-otp-field]') !== root()) return -1;
    return slots().indexOf(el);
  };

  const offs = [
    on(document, 'beforeinput', (/** @type {InputEvent} */ event) => {
      const index = slotOf(event);
      if (index < 0 || !event.cancelable) return;
      if (blocked()) {
        event.preventDefault();
        return;
      }
      if (event.inputType.startsWith('delete')) {
        event.preventDefault();
        remove(index);
        return;
      }
      const data = event.data ?? event.dataTransfer?.getData('text') ?? '';
      if (!data) return;
      event.preventDefault();
      fill(index, data, data.length > 1 ? 'input-paste' : 'input-change');
    }),
    on(document, 'input', (/** @type {InputEvent} */ event) => {
      const index = slotOf(event);
      if (index >= 0 && (android || !event.isComposing)) edited(index);
    }),
    on(document, 'compositionend', (/** @type {CompositionEvent} */ event) => {
      const index = slotOf(event);
      if (index >= 0 && !android) edited(index);
    }),
    on(document, 'paste', (/** @type {ClipboardEvent} */ event) => {
      const index = slotOf(event);
      if (index < 0 || blocked()) return;
      event.preventDefault();
      fill(index, event.clipboardData?.getData('text') ?? '', 'input-paste');
    }),
    on(document, 'keydown', (/** @type {KeyboardEvent} */ event) => {
      const index = slotOf(event);
      if (index < 0 || event.isComposing || event.ctrlKey || event.metaKey || event.altKey) return;
      const list = slots();
      switch (event.key) {
        case 'Backspace':
          event.preventDefault();
          if (blocked()) return;
          remove(list[index].value ? index : Math.max(0, index - 1), Math.max(0, index - 1));
          return;
        case 'Delete':
          event.preventDefault();
          if (blocked()) return;
          remove(index);
          return;
        case 'ArrowLeft':
        case 'ArrowRight': {
          // Left and Right follow the slots as laid out: in right-to-left text the first slot is on the right.
          event.preventDefault();
          const back = isRTL(list[index]) ? 'ArrowRight' : 'ArrowLeft';
          focusSlot(event.key === back ? index - 1 : index + 1);
          return;
        }
        case 'Home':
          event.preventDefault();
          focusSlot(0);
          return;
        case 'End':
          event.preventDefault();
          focusSlot(list.length - 1);
          return;
        default:
          // Typing the character a slot already holds still moves on.
          if (event.key.length === 1 && list[index].value === event.key && !blocked()) {
            event.preventDefault();
            focusSlot(index + 1);
          }
      }
    }),
    on(document, 'focusin', (/** @type {FocusEvent} */ event) => {
      if (event.target === root()?.nextElementSibling) {
        // The browser focuses the input that holds the value when the form is submitted without one.
        focusSlot(0);
        return;
      }
      const index = slotOf(event);
      if (index < 0) return;
      // Focus goes to the first empty slot rather than past a gap.
      const list = slots();
      const firstEmpty = list.findIndex((slot) => !slot.value);
      if (firstEmpty >= 0 && index > firstEmpty) {
        focusSlot(firstEmpty);
        return;
      }
      list[index].select();
    }),
  ];

  return {
    /** @param {OtpOptions} next */
    update(next) {
      options = next;
    },
    /** Submits the field's form, for autoSubmit once the code is complete. */
    submit() {
      root()?.closest('form')?.requestSubmit();
    },
    dispose() {
      for (const off of offs) off();
    },
  };
}
