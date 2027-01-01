(() => {
  const size = 14, step = 23, limit = 72;
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');
  const canvas = document.createElement('canvas');
  canvas.className = 'digital-squares';
  canvas.setAttribute('aria-hidden', 'true');
  const ctx = canvas.getContext('2d');
  if (!ctx) return;
  document.body.prepend(canvas);
  let width, height, ambient = [], frame = 0, last = -Infinity, moved = -Infinity;
  let click = null;
  const sparks = [];
  const allowed = () => !reduced.matches && !document.hidden &&
    document.documentElement.dataset.motion !== 'reduce';
  const random = (min, max) => min + Math.random() * (max - min);

  function resize() {
    width = innerWidth; height = innerHeight;
    const density = Math.min(devicePixelRatio || 1, 2);
    canvas.width = Math.round(width * density);
    canvas.height = Math.round(height * density);
    ctx.setTransform(density, 0, 0, density, 0, 0);
    ambient = Array.from({length: Math.min(58, Math.round(width * height / 18500))}, () => ({
      x: Math.floor(random(0, width / step)) * step,
      y: Math.floor(random(0, height / step)) * step,
      phase: random(0, Math.PI * 2), period: random(2600, 5200)
    }));
    sparks.length = 0;
    click = null;
  }

  function square(x, y, opacity, glow) {
    ctx.fillStyle = 'rgba(57,167,255,' + opacity + ')';
    ctx.shadowColor = 'rgba(55,172,255,.5)';
    ctx.shadowBlur = glow;
    ctx.fillRect(x, y, size, size);
    ctx.shadowBlur = 0;
    ctx.fillStyle = 'rgba(166,220,255,' + opacity * .9 + ')';
    ctx.fillRect(x, y, size, 1);
  }

  function draw(now) {
    frame = 0;
    if (!allowed()) return;
    if (now - last >= 24) {
      last = now;
      ctx.clearRect(0, 0, width, height);
      const light = document.documentElement.dataset.theme === 'light';
      ctx.strokeStyle = light ? 'rgba(25,112,192,.07)' : 'rgba(63,154,223,.085)';
      ctx.lineWidth = 1;
      ctx.beginPath();
      for (let x = .5; x < width; x += step) { ctx.moveTo(x, 0); ctx.lineTo(x, height); }
      for (let y = .5; y < height; y += step) { ctx.moveTo(0, y); ctx.lineTo(width, y); }
      ctx.stroke();
      for (const tile of ambient) {
        const pulse = (1 + Math.sin(tile.phase + now * Math.PI * 2 / tile.period)) / 2;
        square(tile.x, tile.y, .10 + .22 * pulse, 8);
      }
      for (let i = sparks.length - 1; i >= 0; i--) {
        const tile = sparks[i], fade = 1 - (now - tile.start) / tile.life;
        if (fade <= 0) sparks.splice(i, 1);
        else square(tile.x, tile.y, tile.opacity * fade * fade, 11);
      }
      if (click) {
        const fade = 1 - (now - click.start) / 360;
        if (fade <= 0) click = null;
        else square(click.x - size / 2, click.y - size / 2, .72 * fade * fade, 23);
      }
    }
    frame = requestAnimationFrame(draw);
  }

  function sync() {
    if (allowed()) {
      if (!frame) frame = requestAnimationFrame(draw);
    } else {
      cancelAnimationFrame(frame);
      frame = 0;
      sparks.length = 0;
      click = null;
      ctx.clearRect(0, 0, width, height);
    }
  }

  window.addEventListener('pointermove', event => {
    if (!allowed() || event.pointerType !== 'mouse') return;
    const now = performance.now();
    if (now - moved < 46) return;
    moved = now;
    const x = Math.floor(event.clientX / step) * step;
    const y = Math.floor(event.clientY / step) * step;
    for (let i = 0; i < 3; i++) {
      sparks.push({
        x: x + Math.round(random(-3, 3)) * step,
        y: y + Math.round(random(-2, 2)) * step,
        start: now, life: random(200, 425), opacity: random(.17, .37)
      });
    }
    if (sparks.length > limit) sparks.splice(0, sparks.length - limit);
  }, {passive: true});

  window.addEventListener('pointerdown', event => {
    if (allowed() && event.isPrimary && event.button === 0)
      click = {x: event.clientX, y: event.clientY, start: performance.now()};
  }, {passive: true});
  window.addEventListener('resize', resize, {passive: true});
  document.addEventListener('visibilitychange', sync);
  reduced.addEventListener('change', sync);
  new MutationObserver(sync).observe(document.documentElement,
    {attributes: true, attributeFilter: ['data-motion']});
  resize();
  sync();
})();
