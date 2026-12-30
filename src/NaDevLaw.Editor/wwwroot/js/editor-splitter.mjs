const DEFAULT_WIDTH = 340;
const MIN_WIDTH = 220;
const MAX_WIDTH = 760;

function clamp(value) {
  return Math.max(MIN_WIDTH, Math.min(MAX_WIDTH, Math.round(value)));
}

export function initSplitter(workbenchEl, splitterEl, storageKey) {
  if (!workbenchEl || !splitterEl) {
    return { dispose() {} };
  }

  try {
    const saved = Number(localStorage.getItem(storageKey));
    if (Number.isFinite(saved) && saved >= MIN_WIDTH) {
      workbenchEl.style.setProperty('--law-tree-width', `${clamp(saved)}px`);
    }
  } catch {
    // Storage may be unavailable in restricted contexts.
  }

  let dragging = false;
  let pointerId = null;

  const applyWidth = (clientX) => {
    const rect = workbenchEl.getBoundingClientRect();
    const width = clamp(clientX - rect.left);
    workbenchEl.style.setProperty('--law-tree-width', `${width}px`);
    return width;
  };

  const onPointerDown = (event) => {
    if (event.button !== 0) {
      return;
    }
    dragging = true;
    pointerId = event.pointerId;
    splitterEl.classList.add('is-dragging');
    try {
      splitterEl.setPointerCapture(pointerId);
    } catch {
      // Ignore capture errors on synthetic events.
    }
    event.preventDefault();
  };

  const onPointerMove = (event) => {
    if (!dragging || event.pointerId !== pointerId) {
      return;
    }
    applyWidth(event.clientX);
  };

  const finishDrag = (event) => {
    if (!dragging || (event && event.pointerId !== pointerId)) {
      return;
    }
    dragging = false;
    splitterEl.classList.remove('is-dragging');
    if (event) {
      const width = applyWidth(event.clientX);
      try {
        localStorage.setItem(storageKey, String(width));
      } catch {
        // Ignore storage errors.
      }
      try {
        if (splitterEl.hasPointerCapture(event.pointerId)) {
          splitterEl.releasePointerCapture(event.pointerId);
        }
      } catch {
        // Ignore release errors.
      }
    }
    pointerId = null;
  };

  const onDoubleClick = () => {
    workbenchEl.style.setProperty('--law-tree-width', `${DEFAULT_WIDTH}px`);
    try {
      localStorage.removeItem(storageKey);
    } catch {
      // Ignore storage errors.
    }
  };

  splitterEl.addEventListener('pointerdown', onPointerDown);
  splitterEl.addEventListener('pointermove', onPointerMove);
  splitterEl.addEventListener('pointerup', finishDrag);
  splitterEl.addEventListener('pointercancel', finishDrag);
  splitterEl.addEventListener('dblclick', onDoubleClick);

  return {
    dispose() {
      splitterEl.removeEventListener('pointerdown', onPointerDown);
      splitterEl.removeEventListener('pointermove', onPointerMove);
      splitterEl.removeEventListener('pointerup', finishDrag);
      splitterEl.removeEventListener('pointercancel', finishDrag);
      splitterEl.removeEventListener('dblclick', onDoubleClick);
    }
  };
}
