(() => {
  const size = 14, step = 23, inset = 5, margin = 16;
  const reduced = matchMedia('(prefers-reduced-motion: reduce)');
  const root = document.documentElement;
  const canvas = document.createElement('canvas');
  canvas.className = 'digital-squares';
  canvas.setAttribute('aria-hidden', 'true');
  canvas.style.setProperty('--step', step + 'px');
  const ctx = canvas.getContext('2d');
  if (!ctx) return;
  document.body.prepend(canvas);

  let width, height, density, sprite, ambient = [], frame = 0, last = -Infinity;
  let previous = null;
  const sparks = [];
  const allowed = () => !reduced.matches && !document.hidden &&
    root.dataset.motion !== 'reduce' && !document.body.classList.contains('motion-paused');
  const random = (min, max) => min + Math.random() * (max - min);

  // Cache the illuminated tile, including the bevel, once per palette and scale.
  function makeSprite() {
    const light = root.dataset.theme === 'light';
    sprite = document.createElement('canvas');
    sprite.width = sprite.height = Math.round((size + 2 * margin) * density);
    const brush = sprite.getContext('2d');
    brush.scale(density, density);
    brush.shadowBlur = 12 * density;
    brush.shadowColor = light ? '#1787ff99' : '#209bff';
    const fill = brush.createLinearGradient(0, margin, 0, margin + size);
    fill.addColorStop(0, light ? '#3092fe' : '#6ccaff');
    fill.addColorStop(1, light ? '#1863d4' : '#177dff');
    brush.fillStyle = fill;
    brush.fillRect(margin, margin, size, size);
    brush.shadowBlur = 0;
    brush.fillStyle = '#d6f5ff';
    brush.fillRect(margin, margin, size, 1);
  }

  function resize() {
    // Keep the existing pattern when mobile browser controls slide in or out.
    const oldWidth = width;
    width = document.documentElement.clientWidth; height = innerHeight;
    const scale = Math.min(devicePixelRatio || 1, 2);
    if (scale !== density) {
      density = scale;
      makeSprite();
    }
    canvas.width = Math.round(width * density);
    canvas.height = Math.round(height * density);
    ctx.setTransform(density, 0, 0, density, 0, 0);
    if (oldWidth !== width) ambient = [];
    const count = Math.min(64, Math.round(width * height / 18500));
    if (ambient.length > count) ambient.length = count;
    while (ambient.length < count) ambient.push({
      x: Math.floor(random(0, width / step)), y: Math.floor(random(0, height / step)),
      phase: random(0, Math.PI * 2), period: random(3000, 5600)
    });
    sparks.length = 0;
    previous = null;
  }

  function square(x, y, opacity) {
    if (opacity < .005) return;
    ctx.globalAlpha = opacity;
    ctx.drawImage(sprite, x * step + inset - margin, y * step + inset - margin,
      size + margin * 2, size + margin * 2);
  }

  // A small pulse travels from outside one edge to outside the other.
  function signal(now, row, reverse) {
    const columns = Math.ceil(width / step);
    const head = now / 155 % (columns + 20) - 3;
    const base = Math.floor(height * row / step);
    const peak = Math.round(columns * .28);
    for (let i = Math.floor(head) - 9; i <= Math.ceil(head); i++) {
      const age = head - i;
      const brightness = age < 0 ? 1 + age : (1 - age / 10) ** 2;
      const x = reverse ? columns - i : i;
      const y = base - Math.max(0, 2 - Math.abs(i - peak));
      square(x, y, brightness * .40);
      square(x, y + 1, brightness * .095);
    }
  }

  function draw(now) {
    frame = 0;
    if (!allowed()) return;
    if (now - last >= (sparks.length ? 15 : 32)) {
      last = now;
      ctx.clearRect(0, 0, width, height);
      for (const tile of ambient) {
        const pulse = (1 + Math.sin(tile.phase + now * Math.PI * 2 / tile.period)) / 2;
        square(tile.x, tile.y, .035 + .26 * pulse * pulse);
      }
      signal(now, width > 740 ? .85 : .105, false);
      if (width > 740) signal(now * .78 + 2400, .16, true);
      for (let i = sparks.length - 1; i >= 0; i--) {
        const tile = sparks[i], age = (now - tile.start) / tile.life;
        if (age >= 1) sparks.splice(i, 1);
        else if (age >= 0) square(tile.x, tile.y, tile.opacity * Math.min(1, age * 10) * (1 - age) ** 2);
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
      previous = null;
      ctx.clearRect(0, 0, width, height);
    }
  }

  function spark(x, y, start, life, opacity) {
    if (sparks.length >= 120) sparks.shift();
    sparks.push({x, y, start, life, opacity});
  }

  window.addEventListener('pointermove', event => {
    if (!allowed() || event.pointerType !== 'mouse') return;
    const now = performance.now();
    const x = Math.floor(event.clientX / step), y = Math.floor(event.clientY / step);
    if (previous && now - previous.time < 140) {
      if (previous.x === x && previous.y === y) return;
      const dx = x - previous.x, dy = y - previous.y;
      const distance = Math.max(Math.abs(dx), Math.abs(dy));
      if (distance < 7) for (let i = 1; i < distance; i++) {
        spark(previous.x + Math.round(dx * i / distance),
          previous.y + Math.round(dy * i / distance), now, 380, .39);
      }
    }
    previous = {x, y, time: now};
    spark(x, y, now, 460, .55);
    for (const side of [-1, 1]) {
      spark(x + Math.round(random(-1, 1)), y + side, now + random(10, 70), 420, random(.16, .31));
    }
  }, {passive: true});

  window.addEventListener('pointerdown', event => {
    if (!allowed() || !event.isPrimary || event.button !== 0) return;
    const now = performance.now();
    const x = Math.floor(event.clientX / step), y = Math.floor(event.clientY / step);
    for (let dx = -3; dx <= 3; dx++) for (let dy = -3; dy <= 3; dy++) {
      const radius = Math.hypot(dx, dy);
      if (radius <= 3) spark(x + dx, y + dy, now + radius * 65, 395, .94 / (1 + radius));
    }
  }, {passive: true});
  window.addEventListener('resize', resize, {passive: true});
  document.addEventListener('visibilitychange', sync);
  reduced.addEventListener('change', sync);
  const preference = new MutationObserver(sync);
  preference.observe(root, {attributes: true, attributeFilter: ['data-motion']});
  preference.observe(document.body, {attributes: true, attributeFilter: ['class']});
  new MutationObserver(makeSprite).observe(root, {attributes: true, attributeFilter: ['data-theme']});
  resize();
  sync();
})();
