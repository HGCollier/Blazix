// @ts-check
//
// A vertical sortable list: dnd-kit's useSortable with closestCenter, restrictToVerticalAxis and
// verticalListSortingStrategy, ported from dnd-kit (@dnd-kit/core 6, @dnd-kit/sortable 10).
// dnd-kit: MIT License, Copyright (c) 2021, Claudéric Demers, https://github.com/clauderic/dnd-kit
//
// Blazor owns the items and their order; this moves them while a drag runs (transforms only) and
// reports the result, which .NET applies by reordering.
//
// The container (found by id on each drag, so it may come and go) holds the items as children with
// data-sortable-id; each item's drag handle carries data-sortable-handle. Like dnd-kit's mouse and
// touch sensors with no activation constraint, a press on a handle starts a drag at once, and a
// touch drag stops the page from scrolling. From the keyboard, Space or Enter picks an item up, the
// arrow keys move it, Space or Enter drops it and Escape cancels. Screen readers get dnd-kit's
// instructions (point handles' aria-describedby at describedById) and its announcements.

import { byId, call, on } from './core/dom.js';

const TRANSITION = 'transform 250ms ease';

const INSTRUCTIONS =
  'To pick up a draggable item, press the space bar. While dragging, use the arrow keys to move the item. ' +
  'Press space again to drop the item in its new position, or press escape to cancel.';

/** @param {Element} el */
function isScrollable(el) {
  const style = getComputedStyle(el);
  return /(auto|scroll|overlay)/.test(style.overflowY) && el.scrollHeight > el.clientHeight;
}

/** @param {Element} el */
function isRoot(el) {
  return el === document.scrollingElement || el === document.documentElement;
}

/** The element's scrollable ancestors, nearest first, ending with the document. @param {Element} el */
function scrollParents(el) {
  /** @type {Element[]} */
  const parents = [];
  for (let at = el.parentElement; at && at !== document.body && !isRoot(at); at = at.parentElement) {
    if (isScrollable(at)) parents.push(at);
  }
  parents.push(document.scrollingElement ?? document.documentElement);
  return parents;
}

/** @param {Element[]} parents */
function scrollTotal(parents) {
  return parents.reduce((sum, el) => sum + el.scrollTop, 0);
}

/** @param {number} y */
function translate(y) {
  return `translate3d(0px, ${y}px, 0) scaleX(1) scaleY(1)`;
}

// noinspection JSUnusedGlobalSymbols
/**
 * @param {string} containerId The element whose children are the items, e.g. a tbody.
 * @param {string} describedById An id for the hidden instructions.
 * @param {import('./core/dom.js').DotNetRef} dotnet Gets DragStart(id) and DragEnd(activeId, overId or null).
 */
export function create(containerId, describedById, dotnet) {
  const description = document.createElement('div');
  description.id = describedById;
  description.style.display = 'none';
  description.textContent = INSTRUCTIONS;
  const live = document.createElement('div');
  live.setAttribute('role', 'status');
  live.setAttribute('aria-live', 'assertive');
  live.setAttribute('aria-atomic', 'true');
  Object.assign(live.style, {
    position: 'fixed', top: '0', left: '0', width: '1px', height: '1px', margin: '-1px', border: '0', padding: '0',
    overflow: 'hidden', clip: 'rect(0 0 0 0)', clipPath: 'inset(100%)', whiteSpace: 'nowrap',
  });
  document.body.append(description, live);

  /** @param {string} text */
  const announce = (text) => { live.textContent = text; };

  /**
   * @typedef {{
   *   mode: 'pointer' | 'touch' | 'keyboard', pointerId: number, handle: HTMLElement, container: HTMLElement,
   *   nodes: HTMLElement[], ids: string[], rects: DOMRect[], active: number, over: number,
   *   startY: number, deltaY: number, pointerY: number, scrollParents: Element[], startScroll: number,
   *   frame: number, cleanup: (() => void)[],
   * }} Drag
   */
  /** @type {Drag | null} */
  let drag = null;

  /**
   * How far the active item has moved. A pointer drag adds any scrolling since the start, so the item
   * stays under the pointer; a keyboard drag lines it up with a slot, which scrolls along with it.
   */
  const offset = (/** @type {Drag} */ d) =>
    d.mode === 'keyboard' ? d.deltaY : d.deltaY + scrollTotal(d.scrollParents) - d.startScroll;

  /** closestCenter: the item whose center is nearest the dragged item's center. */
  const closest = (/** @type {Drag} */ d) => {
    const rect = d.rects[d.active];
    const center = rect.top + offset(d) + rect.height / 2;
    let best = d.active;
    let distance = Infinity;
    d.rects.forEach((r, i) => {
      const gap = Math.abs(r.top + r.height / 2 - center);
      if (gap < distance) {
        distance = gap;
        best = i;
      }
    });
    return best;
  };

  /** The space between neighbors, as verticalListSortingStrategy measures it. */
  const itemGap = (/** @type {DOMRect[]} */ rects, /** @type {number} */ index) => {
    const current = rects[index];
    const next = rects[index + 1];
    const previous = rects[index - 1];
    if (next) return next.top - (current.top + current.height);
    return previous ? current.top - (previous.top + previous.height) : 0;
  };

  /** Writes every item's transform: the active one follows the drag, the ones it passed make room. */
  const layout = (/** @type {Drag} */ d) => {
    const height = d.rects[d.active].height + itemGap(d.rects, d.active);
    d.nodes.forEach((node, i) => {
      if (i === d.active) {
        node.style.transition = d.mode === 'keyboard' ? TRANSITION : '';
        node.style.transform = translate(offset(d));
        return;
      }
      const y = i > d.active && i <= d.over ? -height : i < d.active && i >= d.over ? height : 0;
      node.style.transition = TRANSITION;
      node.style.transform = y ? translate(y) : '';
    });
  };

  const update = (/** @type {Drag} */ d) => {
    const over = d.mode === 'keyboard' ? d.over : closest(d);
    if (over !== d.over) {
      d.over = over;
      announce(`Draggable item ${d.ids[d.active]} was moved over droppable area ${d.ids[over]}.`);
    }
    layout(d);
  };

  // dnd-kit's auto-scroll: near an edge of a scrollable ancestor (or the viewport), scroll it, faster the
  // closer the pointer gets.
  const autoScroll = () => {
    const d = drag;
    if (!d) return;
    for (const el of d.scrollParents) {
      const top = isRoot(el) ? 0 : el.getBoundingClientRect().top;
      const height = isRoot(el) ? window.innerHeight : el.clientHeight;
      const threshold = height * 0.2;
      let speed = 0;
      if (d.pointerY < top + threshold && el.scrollTop > 0) {
        speed = -10 * Math.min(1, (top + threshold - d.pointerY) / threshold);
      } else if (d.pointerY > top + height - threshold && el.scrollTop + el.clientHeight < el.scrollHeight) {
        speed = 10 * Math.min(1, (d.pointerY - (top + height - threshold)) / threshold);
      }
      if (speed) {
        el.scrollTop += speed;
        break;
      }
    }
    d.frame = requestAnimationFrame(autoScroll);
  };

  /** Plays each item from where it was drawn to where the new order puts it (dnd-kit's layout animation). */
  const settle = (/** @type {HTMLElement[]} */ nodes, /** @type {Map<HTMLElement, number>} */ before, /** @type {HTMLElement | null} */ refocus) => {
    for (const node of nodes) {
      node.style.transition = '';
      node.style.transform = '';
    }
    const moved = nodes.filter((node) => {
      const top = before.get(node);
      if (top == null || !node.isConnected) return false;
      const delta = top - node.getBoundingClientRect().top;
      if (!delta) return false;
      node.style.transform = translate(delta);
      return true;
    });
    if (refocus?.isConnected) refocus.focus({ preventScroll: true });
    if (!moved.length) return;
    requestAnimationFrame(() => {
      for (const node of moved) {
        node.style.transition = TRANSITION;
        node.style.transform = '';
      }
      setTimeout(() => {
        for (const node of moved) {
          if (!node.style.transform) node.style.transition = '';
        }
      }, 250);
    });
  };

  /** @param {boolean} drop */
  const end = (drop) => {
    const d = drag;
    if (!d) return;
    drag = null;
    cancelAnimationFrame(d.frame);
    d.cleanup.forEach((fn) => fn());
    const activeId = d.ids[d.active];
    const overId = d.ids[d.over];
    const before = new Map(d.nodes.map((node) => [node, node.getBoundingClientRect().top]));
    const refocus = d.mode === 'keyboard' ? d.handle : null;
    if (drop && d.over !== d.active) {
      announce(`Draggable item ${activeId} was dropped over droppable area ${overId}`);
      // Blazor moves the rows (keyed) once .NET has the new order: settle when they move. Moving a focused
      // row loses its focus, so a keyboard drop puts it back on the handle, as dnd-kit's RestoreFocus does.
      const reorder = new MutationObserver(() => {
        reorder.disconnect();
        clearTimeout(fallback);
        settle(d.nodes, before, refocus);
      });
      reorder.observe(d.container, { childList: true });
      const fallback = setTimeout(() => {
        reorder.disconnect();
        settle(d.nodes, before, refocus);
      }, 1000);
      call(dotnet, 'DragEnd', activeId, overId);
    } else {
      announce(drop
        ? `Draggable item ${activeId} was dropped over droppable area ${overId}`
        : `Dragging was cancelled. Draggable item ${activeId} was dropped.`);
      call(dotnet, 'DragEnd', activeId, null);
      settle(d.nodes, before, refocus);
    }
  };

  /** @param {number} y */
  const move = (y) => {
    const d = drag;
    if (!d) return;
    d.pointerY = y;
    d.deltaY = y - d.startY;
    update(d);
  };

  /** Keys while a drag runs. @param {KeyboardEvent} event */
  const onDragKey = (event) => {
    const d = drag;
    if (!d) return;
    if (event.key === 'Escape') {
      event.preventDefault();
      end(false);
      return;
    }
    if (d.mode !== 'keyboard') return;
    if (event.key === ' ' || event.key === 'Enter') {
      event.preventDefault();
      end(true);
      return;
    }
    const step = event.key === 'ArrowDown' ? 1 : event.key === 'ArrowUp' ? -1 : 0;
    if (!step) return;
    event.preventDefault();
    const target = d.over + step;
    if (target < 0 || target >= d.rects.length) return;
    // sortableKeyboardCoordinates: the item moves to the slot it is over, lined up with that slot's edge.
    const activeRect = d.rects[d.active];
    const rect = d.rects[target];
    d.deltaY = (target > d.active ? rect.top + rect.height - activeRect.height : rect.top) - activeRect.top;
    d.over = target;
    announce(`Draggable item ${d.ids[d.active]} was moved over droppable area ${d.ids[target]}.`);
    layout(d);
    d.nodes[d.active].scrollIntoView({ block: 'nearest' });
  };

  /** The handle an event started on, if it belongs to this list. @param {Event} event */
  const handleOf = (event) => {
    const target = /** @type {Element | null} */ (event.target);
    const handle = /** @type {HTMLElement | null} */ (target?.closest?.('[data-sortable-handle]') ?? null);
    const item = handle?.closest('[data-sortable-id]');
    return item?.parentElement?.id === containerId ? handle : null;
  };

  /**
   * @param {HTMLElement} handle
   * @param {Drag['mode']} mode
   * @param {number} pointerId
   * @param {number} y
   */
  const start = (handle, mode, pointerId, y) => {
    const container = byId(containerId);
    const item = /** @type {HTMLElement | null} */ (handle.closest('[data-sortable-id]'));
    if (!container || !item) return;
    const nodes = /** @type {HTMLElement[]} */ ([...container.children].filter((el) => el instanceof HTMLElement && el.dataset.sortableId != null));
    const active = nodes.indexOf(item);
    if (active < 0) return;
    const parents = scrollParents(container);
    /** @type {Drag} */
    const d = {
      mode, pointerId, handle, container, nodes, active, over: active,
      ids: nodes.map((n) => /** @type {string} */ (n.dataset.sortableId)),
      rects: nodes.map((n) => n.getBoundingClientRect()),
      startY: y, deltaY: 0, pointerY: y, scrollParents: parents, startScroll: scrollTotal(parents), frame: 0, cleanup: [],
    };
    drag = d;
    d.cleanup.push(
      on(document, 'selectionchange', () => document.getSelection()?.removeAllRanges()),
      on(document, 'dragstart', (/** @type {Event} */ e) => e.preventDefault()),
      on(document, 'contextmenu', (/** @type {Event} */ e) => e.preventDefault()),
      on(document, 'visibilitychange', () => end(false)),
      on(window, 'resize', () => end(false)),
      on(window, 'keydown', onDragKey, true),
    );
    for (const el of d.scrollParents) {
      d.cleanup.push(on(isRoot(el) ? window : el, 'scroll', () => drag && update(drag), { passive: true }));
    }
    if (mode === 'pointer') {
      d.cleanup.push(
        on(window, 'pointermove', (/** @type {PointerEvent} */ e) => e.pointerId === pointerId && move(e.clientY)),
        on(window, 'pointerup', (/** @type {PointerEvent} */ e) => e.pointerId === pointerId && end(true)),
        on(window, 'pointercancel', (/** @type {PointerEvent} */ e) => e.pointerId === pointerId && end(false)),
      );
    } else if (mode === 'touch') {
      const touch = (/** @type {TouchEvent} */ e) => [...e.changedTouches].find((t) => t.identifier === pointerId);
      d.cleanup.push(
        on(window, 'touchmove', (/** @type {TouchEvent} */ e) => {
          const t = touch(e);
          if (!t) return;
          e.preventDefault();
          move(t.clientY);
        }, { passive: false }),
        on(window, 'touchend', (/** @type {TouchEvent} */ e) => touch(e) && end(true)),
        on(window, 'touchcancel', (/** @type {TouchEvent} */ e) => touch(e) && end(false)),
      );
    }
    if (mode !== 'keyboard') d.frame = requestAnimationFrame(autoScroll);
    announce(`Picked up draggable item ${d.ids[active]}.`);
    call(dotnet, 'DragStart', d.ids[active]);
    layout(d);
  };

  const disposers = [
    on(document, 'pointerdown', (/** @type {PointerEvent} */ event) => {
      if (drag || event.pointerType === 'touch' || event.button !== 0 || !event.isPrimary) return;
      const handle = handleOf(event);
      if (handle) start(handle, 'pointer', event.pointerId, event.clientY);
    }),
    on(document, 'touchstart', (/** @type {TouchEvent} */ event) => {
      const t = event.changedTouches[0];
      if (drag || event.touches.length > 1 || !t) return;
      const handle = handleOf(event);
      if (handle) start(handle, 'touch', t.identifier, t.clientY);
    }, { passive: true }),
    on(document, 'keydown', (/** @type {KeyboardEvent} */ event) => {
      if (drag || (event.key !== ' ' && event.key !== 'Enter')) return;
      const handle = handleOf(event);
      if (!handle || handle !== event.target) return;
      event.preventDefault();
      start(handle, 'keyboard', -1, 0);
    }),
  ];

  return {
    dispose() {
      if (drag) {
        cancelAnimationFrame(drag.frame);
        drag.cleanup.forEach((fn) => fn());
        drag = null;
      }
      disposers.forEach((fn) => fn());
      description.remove();
      live.remove();
    },
  };
}
