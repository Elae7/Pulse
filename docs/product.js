(() => {
  const root = document.documentElement;
  const theme = document.querySelector('#theme');
  const motion = document.querySelector('#motion');
  const system = matchMedia('(prefers-reduced-motion: reduce)');
  const stage = document.querySelector('.stage picture');
  const dark = [...stage.children].map(node => node.srcset || node.getAttribute('src'));
  const video = document.querySelector('#productLoop');
  const frame = document.querySelector('#demoFrame');
  const progress = document.querySelector('.timeline');
  const film = frame.closest('figure');
  const timecode = film.querySelector('.timecode');
  const expand = film.querySelector('#expandDemo');
  const playback = document.querySelector('#loopPlayback');
  const en = root.lang === 'en';
  const note = film.querySelector('.film-note');
  // Captions follow the 12-second loop, including scrubbing and the return to frame one.
  const scenes = [
    [0, 'ok', 'Роутер отвечает за 9 мс', 'Your router replies in 9 ms'],
    [2.8, 'warning', 'Пинг вырос до 245 мс', 'Ping jumps to 245 ms'],
    [5, 'warning', 'Сигнал Wi-Fi упал до 32%', 'Wi-Fi signal drops to 32%'],
    [7.45, 'tip', 'Повторите замер ближе к роутеру', 'Try again closer to the router']
  ];
  const menu = document.getElementById('siteMenu');
  const trigger = menu.querySelector('summary');
  const navLinks = [...menu.querySelectorAll('.section-links a')];
  const language = menu.querySelector('.language');
  const langBase = language.getAttribute('href');
  const wide = matchMedia('(min-width:55rem)');
  function setLayout() {
    // Keep an active link available when a desktop viewport becomes narrow.
    const focused = document.activeElement;
    const keepOpen = menu.contains(focused) && focused !== trigger;
    menu.classList.toggle('nav-inline', wide.matches);
    menu.open = wide.matches || keepOpen;
    if (wide.matches && focused === trigger) navLinks[0].focus({preventScroll:true});
  }
  setLayout();
  root.classList.add('nav-ready');
  wide.addEventListener('change', setLayout);
  function closeMenu() { if (!wide.matches) menu.open = false; }
  document.addEventListener('pointerdown', e => { if (!menu.contains(e.target)) closeMenu(); });
  document.addEventListener('focusin', e => { if (!menu.contains(e.target)) closeMenu(); });
  document.addEventListener('keydown', e => {
    if (e.key !== 'Escape' || wide.matches || !menu.open) return;
    closeMenu();
    trigger.focus({preventScroll:true});
  });
  navLinks.forEach(link => link.addEventListener('click', event => {
    if (event.defaultPrevented || event.button || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
    closeMenu();
    // Native hash navigation runs after click handlers, so hand off focus afterwards.
    requestAnimationFrame(() => {
      const heading = document.querySelector(link.hash + ' h2');
      if (!heading || location.hash !== link.hash) return;
      heading.tabIndex = -1;
      heading.focus({preventScroll:true});
    });
  }));
  // A reading band includes the final section even when it cannot reach the top.
  const header = menu.closest('header');
  if ('IntersectionObserver' in window) {
    const topObserver = new IntersectionObserver(([entry]) => {
      header.classList.toggle('floating', entry.intersectionRatio < .99);
    }, {rootMargin:'-96px 0px 0px',threshold:.99});
    topObserver.observe(document.querySelector('h1'));
  }
  let readingObserver;
  function observeSections() {
    if (!('IntersectionObserver' in window)) return;
    readingObserver?.disconnect();
    const start = Math.max(0, Math.min(innerHeight - 1, header.offsetHeight + parseFloat(getComputedStyle(header).top) + 12));
    const end = Math.max(start + 1, Math.round(innerHeight * .42));
    const visible = new Set();
    readingObserver = new IntersectionObserver(entries => {
      entries.forEach(entry => {
        if (entry.isIntersecting) visible.add(entry.target.id); else visible.delete(entry.target.id);
      });
      const current = navLinks.find(link => visible.has(link.hash.slice(1)));
      navLinks.forEach(link => {
        if (link === current) link.setAttribute('aria-current', 'location');
        else link.removeAttribute('aria-current');
      });
      language.setAttribute('href', langBase + (current?.hash || ''));
    }, {rootMargin:'-' + start + 'px 0px -' + Math.max(0, innerHeight - end) + 'px 0px'});
    navLinks.forEach(link => readingObserver.observe(document.querySelector(link.hash)));
  }
  observeSections();
  window.addEventListener('resize', observeSections);

  function save(key, value) {
    try { localStorage.setItem(key, value); } catch {}
  }
  function applyTheme(light) {
    root.dataset.theme = light ? 'light' : 'graphite';
    const next = en ? (light ? 'Theme: switch to dark' : 'Theme: switch to light')
                    : (light ? 'Тема: включить тёмную' : 'Тема: включить светлую');
    theme.hidden = false;
    theme.title = next;
    theme.setAttribute('aria-label', next);
    [...stage.children].forEach((node, i) => {
      const url = light ? dark[i].replaceAll('ping', 'light') : dark[i];
      node.setAttribute(node.tagName === 'IMG' ? 'src' : 'srcset', url);
    });
    video.poster = light ? dark[dark.length - 1].replace('ping', 'light') : dark[dark.length - 1];
  }
  applyTheme(root.dataset.theme === 'light');
  theme.onclick = () => {
    const change = () => {
      applyTheme(root.dataset.theme !== 'light');
      save('pinglo-theme', root.dataset.theme);
    };
    if (window.pingloMotion() && document.startViewTransition) document.startViewTransition(change);
    else change();
  };

  let reduced = false;
  try { reduced = localStorage.getItem('pinglo-reduce') === '1'; } catch {}
  window.pingloMotion = () => !reduced && !system.matches;
  // The static product screenshot remains visible even if video cannot load.
  video.muted = true;
  let preference = window.pingloMotion();
  let wantVideo = preference, videoFailed = false, inView = false, pending = false, attempt = 0;
  const canPlay = () => !videoFailed && wantVideo && inView && !document.hidden;
  function updatePlayback() {
    playback.hidden = videoFailed;
    if (!frame.classList.contains('has-video')) note.textContent = en ? 'Pinglo in action' : 'Как работает Pinglo';
    progress.disabled = videoFailed || !frame.classList.contains('has-video');
    expand.hidden = progress.disabled || !(document.fullscreenEnabled || video.webkitEnterFullscreen);
    playback.toggleAttribute('data-playing', wantVideo);
    playback.textContent = '';
    playback.title = wantVideo ? (en ? 'Pause demo' : 'Пауза демо') : (en ? 'Play demo' : 'Смотреть демо');
    playback.setAttribute('aria-label', playback.title);
  }
  function syncVideo() {
    updatePlayback();
    if (!canPlay()) {
      attempt++;
      video.pause();
      return;
    }
    if (pending || !video.paused) return;
    const id = ++attempt;
    pending = true;
    video.play().then(() => {
      pending = false;
      if (id !== attempt || !canPlay()) video.pause();
      if (canPlay() && video.paused) syncVideo();
    }).catch(() => {
      pending = false;
      if (id !== attempt) { if (canPlay()) syncVideo(); return; }
      // Autoplay may be blocked by the browser; explicit playback remains available.
      wantVideo = false;
      frame.classList.remove('has-video');
      updatePlayback();
    });
  }
  // The video clock drives both the scrubber and its keyboard-accessible value.
  const clock = seconds => '0:' + String(Math.floor(seconds)).padStart(2, '0');
  function updateTime() {
    if (!frame.classList.contains('has-video') || !Number.isFinite(video.duration)) return;
    const time = video.currentTime >= 11.56 ? 0 : video.currentTime;
    let scene = scenes[0];
    for (const step of scenes) if (step[0] <= time) scene = step;
    const message = scene[en ? 3 : 2];
    if (note.textContent !== message) {
      note.dataset.state = scene[1];
      note.textContent = message;
      if (window.pingloMotion() && note.animate) note.animate(
        [{ opacity:0, transform:'translateY(4px)' }, { opacity:1, transform:'none' }],
        { duration:250, easing:'ease-out' }
      );
    }
    progress.max = video.duration;
    progress.value = video.currentTime;
    progress.style.setProperty('--played', (100 * video.currentTime / video.duration) + '%');
    const current = clock(video.currentTime), total = clock(video.duration);
    timecode.textContent = current + ' / ' + total;
    progress.setAttribute('aria-valuetext', current + (en ? ' of ' : ' из ') + total);
  }
  video.addEventListener('timeupdate', updateTime);
  progress.oninput = () => { video.currentTime = Number(progress.value); updateTime(); };
  expand.onclick = async () => {
    try {
      if (document.fullscreenElement === film) await document.exitFullscreen();
      else if (document.fullscreenEnabled) await film.requestFullscreen();
      else video.webkitEnterFullscreen();
    } catch { expand.hidden = true; }
  };
  document.addEventListener('fullscreenchange', () => {
    const active = document.fullscreenElement === film;
    const label = active ? (en ? 'Exit full screen' : 'Выйти из полноэкранного режима')
                         : (en ? 'Full screen' : 'На весь экран');
    expand.setAttribute('aria-label', label);
    expand.title = label;
  });
  video.addEventListener('playing', () => {
    if (!canPlay()) { video.pause(); return; }
    film.classList.add('is-playing');
    frame.classList.add('has-video');
    updateTime();
    updatePlayback();
  });
  video.addEventListener('pause', () => film.classList.remove('is-playing'));
  video.addEventListener('error', () => {
    film.classList.remove('is-playing');
    videoFailed = true;
    wantVideo = false;
    frame.classList.remove('has-video');
    updatePlayback();
  });
  playback.onclick = () => { wantVideo = !wantVideo; syncVideo(); };
  video.onclick = () => playback.click();
  document.addEventListener('visibilitychange', syncVideo);
  if ('IntersectionObserver' in window) {
    const videoObserver = new IntersectionObserver(entries => {
      inView = entries[entries.length - 1].intersectionRatio >= .12;
      syncVideo();
    }, { threshold: .12 });
    videoObserver.observe(frame);
  } else { inView = true; }
  let observer;
  function applyMotion() {
    const allowed = window.pingloMotion();
    if (allowed !== preference) {
      preference = allowed;
      wantVideo = allowed;
      if (!allowed) frame.classList.remove('has-video');
    }
    syncVideo();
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
    for (const section of document.querySelectorAll('.reveal, .bento article')) {
      if (section.matches(':target') || section.getBoundingClientRect().top < innerHeight) continue;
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
    const reveal = section.matches('details:not([open])');
    if (reveal) section.open = true;
    section.closest('.pending')?.classList.remove('pending');
    if (reveal || id === 'demo') section.scrollIntoView();
  }
  window.addEventListener('hashchange', followLink);
  followLink();
})();
