(() => {
  const marks = [...document.querySelectorAll('.brand-mark')];
  if (!marks.length) return;
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');
  const pointer = matchMedia('(hover: hover) and (pointer: fine)');
  const root = document.documentElement;
  const allowed = () => !reduced.matches && root.dataset.motion !== 'reduce' &&
    !document.body.classList.contains('motion-paused') && !document.hidden;
  for (const mark of marks) {
    const link = mark.closest('a');
    link.addEventListener('pointermove', event => {
      if (!allowed() || !pointer.matches || event.pointerType !== 'mouse') return;
      const rect = link.getBoundingClientRect();
      const x = Math.max(-1, Math.min(1, 2 * (event.clientX - rect.left) / rect.width - 1));
      const y = Math.max(-1, Math.min(1, 2 * (event.clientY - rect.top) / rect.height - 1));
      mark.style.setProperty('--tilt-x', (-5 * y) + 'deg');
      mark.style.setProperty('--tilt-y', (7 * x) + 'deg');
    }, {passive:true});
    const reset = () => mark.removeAttribute('style');
    link.addEventListener('pointerleave', reset);
    link.addEventListener('pointercancel', reset);
  }
})();
