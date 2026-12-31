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
      mark.style.setProperty('--eye-x', (1.1 * x) + 'px');
      mark.style.setProperty('--eye-y', (.75 * y) + 'px');
      mark.style.setProperty('--light-x', (40 + 22 * x) + '%');
      mark.style.setProperty('--light-y', (26 + 18 * y) + '%');
    }, {passive:true});
    const reset = () => mark.removeAttribute('style');
    link.addEventListener('pointerleave', reset);
    link.addEventListener('pointercancel', reset);
  }
  let timer;
  function schedule() {
    clearTimeout(timer);
    if (!allowed()) return;
    timer = setTimeout(() => {
      if (!allowed()) return;
      for (const mark of marks) {
        const rect = mark.getBoundingClientRect();
        if (rect.bottom <= 0 || rect.top >= innerHeight) continue;
        const eyes = mark.querySelector('.mark-eyes');
        eyes.classList.add('is-blinking');
        setTimeout(() => eyes.classList.remove('is-blinking'), 210);
      }
      schedule();
    }, 2500 + Math.random() * 4200);
  }
  reduced.addEventListener('change', schedule);
  document.addEventListener('visibilitychange', schedule);
  const preference = new MutationObserver(schedule);
  preference.observe(root, {attributes:true,attributeFilter:['data-motion']});
  preference.observe(document.body, {attributes:true,attributeFilter:['class']});
  schedule();
})();
