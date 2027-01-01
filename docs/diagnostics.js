// Illustrative readings only. The site does not read the visitor's network.
(() => {
  const demo = document.querySelector('[data-diagnostics]');
  const en = document.documentElement.lang === 'en';
  const samples = [
    { ping: [11, 12, 144, 245, 155, 12], wifi: 42, result: en ? 'Weak Wi-Fi may be part of the problem.' : 'Wi-Fi мог замедлить связь.',
      next: en ? 'The signal dropped as latency rose. Try another reading closer to the router.' : 'Сигнал ослаб одновременно со скачком задержки. Повтори замер ближе к роутеру.' },
    { ping: [9, 10, null, null, 12, 11], wifi: 84, result: en ? 'The router missed two replies.' : 'Роутер пропустил два ответа.',
      next: en ? 'A router can filter ping replies. If websites also fail, check Wi-Fi or the cable.' : 'Роутер может фильтровать пинг. Если сайты тоже недоступны, проверь Wi-Fi или кабель.' },
    { ping: [9, 12, 11, 10, 13, 9], wifi: 84, result: en ? 'The router looks fine.' : 'До роутера без сбоев.',
      next: en ? 'If only one game or site is slow, the delay may be farther away.' : 'Если тормозит одна игра или сайт, задержка может быть дальше.' }
  ];
  const choices = [...demo.querySelectorAll('[data-case]')];
  const bars = demo.querySelector('.diagnosis-bars');
  const result = demo.querySelector('.diagnosis-result');
  const get = selector => demo.querySelector(selector);
  const show = index => {
    const sample = samples[index];
    demo.dataset.health = index===2?"ok":"attention";
    choices.forEach((button, i) => button.setAttribute('aria-pressed', String(i === index)));
    bars.replaceChildren(...sample.ping.map(value => {
      const bar = document.createElement('span');
      bar.style.setProperty('--reading', value == null ? '12%' : Math.max(12, value / 2.5) + '%');
      bar.classList.toggle('missed', value == null);
      return bar;
    }));
    get('.diagnosis-metrics').textContent = sample.ping.map(value => value == null ? '—' : value).join(' · ') +
      (en ? ' ms' : ' мс') + '  /  Wi-Fi ' + sample.wifi + '%';
    result.querySelector('strong').textContent = sample.result;
    result.querySelector('p').textContent = sample.next;
  };
  const keys = ['wifi', 'replies', 'stable'];
  const selected = keys.indexOf(new URLSearchParams(location.search).get('case'));
  show(Math.max(0,selected));
  const note = get('.share-note');
  choices.forEach((button, i) => button.addEventListener('click', () => {
    note.textContent = '';
    show(i);
  }));
  get('.share-case').addEventListener('click', async () => {
    const link = new URL(location.pathname, location.href);
    link.searchParams.set('case',keys[choices.indexOf(get('[data-case][aria-pressed=true]'))]);
    link.hash = 'diagnostics';
    try {
      await navigator.clipboard.writeText(link.href);
      demo.dispatchEvent(new CustomEvent('pinglo-copy',{bubbles:true}));
      note.textContent = en ? 'Copied' : 'Ссылка скопирована';
    } catch { note.textContent = link.href; }
  });
  if ('IntersectionObserver' in window) {
    const once = new IntersectionObserver(entries => {
      for (const entry of entries) if (entry.isIntersecting) {
        entry.target.classList.add('signal-in');
        once.unobserve(entry.target);
      }
    });
    document.querySelectorAll('h1,h2').forEach(title => once.observe(title));
  }

  const material = document.querySelector('[data-material-toggle]');
  const appearance = document.querySelector('[data-light-toggle]');
  const root = document.documentElement;
  try { root.dataset.material = localStorage.getItem('pinglo-material') || 'glass'; } catch {}
  const photo = document.querySelector('[data-product-shot]');
  const sync = () => {
    const graphite = root.dataset.material !== 'glass';
    material.setAttribute('aria-pressed',String(graphite));
    material.title = (en ? 'Switch to ' : 'Включить ') + (graphite ? 'Liquid Glass' : 'Graphite');
    const light = root.dataset.theme === 'light';
    appearance.title = en ? (light ? 'Dark mode' : 'Light mode') : (light ? 'Тёмная тема' : 'Светлая тема');
    appearance.setAttribute('aria-label',appearance.title);
    if (photo) {
      const key = (graphite ? 'graphite' : 'glass') + (root.dataset.theme === 'light' ? 'Light' : '');
      const source = photo.dataset[key];
      if (source && photo.getAttribute('src') !== source) photo.setAttribute('src', source);
    }

  };
  material.addEventListener('click', () => {
    root.dataset.material = root.dataset.material === 'graphite' ? 'glass' : 'graphite';
    try { localStorage.setItem('pinglo-material', root.dataset.material); } catch {}
    sync();
  });
  if (appearance) appearance.addEventListener('click', () => {
    root.dataset.theme = root.dataset.theme === 'light' ? 'dark' : 'light';
    try { localStorage.setItem('pinglo-console-theme', root.dataset.theme); } catch {}
    sync();
  });
  const motion = document.querySelector('[data-motion-toggle]');
  try { root.dataset.motion = localStorage.getItem('pinglo-motion') || 'system'; } catch {}
  if (motion) {
    const updateMotion = () => motion.setAttribute('aria-pressed', String(root.dataset.motion === 'reduce'));
    motion.addEventListener('click', () => {
      root.dataset.motion = root.dataset.motion === 'reduce' ? 'system' : 'reduce';
      try { localStorage.setItem('pinglo-motion', root.dataset.motion); } catch {}
      updateMotion();
    });
    updateMotion();
  }
  new MutationObserver(sync).observe(root, {attributes:true, attributeFilter:['data-theme']});
  sync();
})();
