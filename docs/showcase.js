// Real Pinglo screenshots, separate from the interactive sample data below.
;(() => {
  const showcase = document.getElementById('showcase');
  if (!showcase) return;
  const preview = document.getElementById('showcase-preview');
  const image = document.getElementById('showcase-screen');
  const modes = [...showcase.querySelectorAll('[data-showcase]')];
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');

  for (const mode of modes) {
    mode.addEventListener('click', () => {
      if (mode.getAttribute('aria-pressed') === 'true') return;
      for (const item of modes) item.setAttribute('aria-pressed', String(item === mode));
      showcase.dataset.view = mode.dataset.showcase;
      image.classList.remove('showcase-swap');
      image.src = mode.dataset.image;
      image.alt = mode.dataset.alt;
      preview.dataset.preview = mode.dataset.image;
      preview.dataset.previewAlt = mode.dataset.alt;
      preview.setAttribute('aria-label', 'Увеличить скриншот: ' + mode.dataset.alt);
    });
  }
  image.addEventListener('load', () => image.classList.add('showcase-swap'));

  function resetSpot() {
    showcase.style.removeProperty('--spot-x');
    showcase.style.removeProperty('--spot-y');
  }
  showcase.addEventListener('pointermove', event => {
    if (event.pointerType === 'touch' || reduced.matches || document.body.classList.contains('motion-paused')) return;
    const box = showcase.getBoundingClientRect();
    showcase.style.setProperty('--spot-x', (event.clientX - box.left) / box.width * 100 + '%');
    showcase.style.setProperty('--spot-y', (event.clientY - box.top) / box.height * 100 + '%');
  }, {passive: true});
  showcase.addEventListener('pointerleave', resetSpot);
  reduced.addEventListener('change', resetSpot);
  document.addEventListener('pinglo:motionchange', resetSpot);

  for (const link of document.querySelectorAll('[data-gallery-target]')) {
    link.addEventListener('click', () => {
      document.querySelector('.views [data-img="' + link.dataset.galleryTarget + '"]')?.click();
    });
  }
})();
