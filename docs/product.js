(() => {
  const root = document.documentElement;
  const theme = document.querySelector('#theme');
  const motion = document.querySelector('#motion');
  const system = matchMedia('(prefers-reduced-motion: reduce)');
  const stage = document.querySelector('.stage picture');
  const dark = [...stage.children].map(node => node.srcset || node.getAttribute('src'));
  function save(key, value) {
    try { localStorage.setItem(key, value); } catch {}
  }
  function applyTheme(light) {
    root.dataset.theme = light ? 'light' : 'graphite';
    theme.setAttribute('aria-pressed', String(light));
    [...stage.children].forEach((node, i) => {
      const url = light ? dark[i].replaceAll('ping', 'light') : dark[i];
      node.setAttribute(node.tagName === 'IMG' ? 'src' : 'srcset', url);
    });
  }
  applyTheme(root.dataset.theme === 'light');
  theme.onclick = () => {
    applyTheme(root.dataset.theme !== 'light');
    save('pinglo-theme', root.dataset.theme);
  };

  const waves = document.querySelector('.waves');
  for (let i = 0; i < 32; i++) {
    const line = document.createElementNS(waves.namespaceURI, 'path');
    line.setAttribute('d', 'M-10 '+(176+i*7)+' C155 '+(115+i*3)+' 130 '+(520-i*7)+' 440 380 S835 '+(480-i*7)+' 925 '+(260-i*3)+' S1070 '+(195+i*5)+' 1120 '+(76+i*6));
    line.setAttribute('opacity', String(.08 + .26 * Math.sin(i / 31 * Math.PI)));
    waves.append(line);
  }

  let reduced = false;
  try { reduced = localStorage.getItem('pinglo-reduce') === '1'; } catch {}
  window.pingloMotion = () => !reduced && !system.matches;
  let observer;
  function applyMotion() {
    observer?.disconnect();
    motion.disabled = system.matches;
    motion.checked = !window.pingloMotion();
    root.classList.toggle('quiet', motion.checked);
    document.querySelectorAll('.pending').forEach(section => section.classList.remove('pending'));
    if (motion.checked || !('IntersectionObserver' in window)) return;
    observer = new IntersectionObserver(entries => {
      for (const entry of entries) if (entry.isIntersecting) {
        entry.target.classList.remove('pending');
        observer.unobserve(entry.target);
      }
    });
    for (const section of document.querySelectorAll('.reveal')) {
      if (section.getBoundingClientRect().top < innerHeight) continue;
      section.classList.add('pending');
      observer.observe(section);
    }
  }
  motion.onchange = () => {
    reduced = motion.checked;
    save('pinglo-reduce', reduced ? '1' : '0');
    applyMotion();
  };
  system.addEventListener('change', applyMotion);
  applyMotion();
  function followLink() {
    const id = location.hash.slice(1);
    const section = document.getElementById(id === 'demo' ? 'report' : id);
    if (!section) return;
    if (section.matches('details')) section.open = true;
    section.closest('.pending')?.classList.remove('pending');
    section.scrollIntoView();
  }
  window.addEventListener('hashchange', followLink);
  followLink();
})();