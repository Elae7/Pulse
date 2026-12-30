(() => {
  const demo = document.getElementById('widgetDemo');
  if (!demo) return;

  const stage = document.getElementById('widgetStage');
  const widget = document.getElementById('widgetWindow');
  const handle = document.getElementById('widgetHandle');
  const pin = document.getElementById('widgetPin');
  const ping = document.getElementById('widgetPing');
  const traffic = document.getElementById('widgetTraffic');
  const value = document.getElementById('widgetValue');
  const unit = document.getElementById('widgetUnit');
  const reading = document.getElementById('widgetReading');
  const trace = document.getElementById('widgetTrace');
  const form = document.getElementById('widgetThresholdForm');
  const threshold = document.getElementById('widgetThreshold');
  const spike = document.getElementById('widgetSpike');
  const reopen = document.getElementById('widgetReopen');
  const status = document.getElementById('widgetStatus');

  const storageKey = 'pinglo.widget-demo';
  const defaults = { mode: 'traffic', threshold: 100, pinned: false, x: 0.8, y: 0.5 };
  const basePing = [11, 12, 10, 14, 11, 12, 10, 12, 14, 12, 13, 12];
  const baseTraffic = [6, 8, 12, 24, 21, 28, 19, 13, 10, 20, 26, 32.57];
  const slowPing = [245, 245, 245];
  const russianNumber = new Intl.NumberFormat('ru-RU', { maximumFractionDigits: 2 });
  const direction = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };

  const clamp = (value, min, max) => Math.min(max, Math.max(min, value));
  const validThreshold = value => Number.isInteger(value) && value >= 1 && value <= 1000;
  const validAnchor = (value, backup) => Number.isFinite(value) ? clamp(value, 0, 1) : backup;

  function readSettings() {
    try {
      const saved = JSON.parse(localStorage.getItem(storageKey));
      if (saved && typeof saved === 'object') {
        return {
          mode: saved.mode === 'ping' ? 'ping' : 'traffic',
          threshold: validThreshold(saved.threshold) ? saved.threshold : defaults.threshold,
          pinned: saved.pinned === true,
          x: validAnchor(saved.x, defaults.x),
          y: validAnchor(saved.y, defaults.y)
        };
      }
    } catch { /* The demo can run without storage. */ }
    return null;
  }

  const settings = readSettings() ?? { ...defaults };
  let position = { left: 0, top: 0 };
  let drag = null;
  let justDragged = false;
  let showSpike = false;

  function saveSettings() {
    try { localStorage.setItem(storageKey, JSON.stringify(settings)); }
    catch { /* Settings still work in this page. */ }
  }

  function tell(message, kind = 'info') {
    status.dataset.kind = kind;
    status.textContent = message;
  }

  function axisBounds(stageSize, widgetSize) {
    const remaining = Math.max(0, stageSize - widgetSize);
    const inset = Math.min(12, remaining / 2);
    return { start: inset, span: remaining - 2 * inset };
  }

  function bounds() {
    return {
      x: axisBounds(stage.clientWidth, widget.offsetWidth),
      y: axisBounds(stage.clientHeight, widget.offsetHeight)
    };
  }

  // Store position as a fraction of the available space so it stays visible on resize.
  function placeWidget(space = bounds()) {
    if (widget.hidden) return;
    position = { left: space.x.start + space.x.span * settings.x, top: space.y.start + space.y.span * settings.y };
    widget.style.left = `${position.left}px`;
    widget.style.top = `${position.top}px`;
  }

  function moveWidget(left, top) {
    const space = bounds();
    if (space.x.span) settings.x = clamp((left - space.x.start) / space.x.span, 0, 1);
    if (space.y.span) settings.y = clamp((top - space.y.start) / space.y.span, 0, 1);
    placeWidget(space);
  }

  function sparkline(numbers) {
    const max = Math.max(...numbers) * 1.15;
    return numbers.map((number, i) => {
      const x = 2 + i * 216 / (numbers.length - 1);
      const y = 46 - number / max * 42;
      return `${i ? 'L' : 'M'}${x.toFixed(1)} ${y.toFixed(1)}`;
    }).join(' ');
  }

  function renderWidget() {
    const isPing = settings.mode === 'ping';
    const history = isPing ? (showSpike ? [...basePing.slice(0, -3), ...slowPing] : basePing) : baseTraffic;
    ping.setAttribute('aria-pressed', String(isPing));
    traffic.setAttribute('aria-pressed', String(!isPing));
    widget.dataset.mode = settings.mode;
    widget.dataset.pinned = String(settings.pinned);
    widget.dataset.spike = String(isPing && showSpike);
    pin.setAttribute('aria-pressed', String(settings.pinned));
    pin.textContent = settings.pinned ? 'Открепить' : 'Закрепить';
    reading.textContent = isPing ? 'До роутера' : 'Загрузка';
    unit.textContent = isPing ? 'мс' : 'Мбит/с';
    value.textContent = russianNumber.format(history[history.length - 1]);
    trace.setAttribute('d', sparkline(history));
    placeWidget();
  }

  function changeMode(mode) {
    settings.mode = mode;
    renderWidget();
    saveSettings();
    tell(`Виджет показывает ${mode === 'ping' ? 'пинг до роутера' : 'трафик компьютера'}.`);
  }

  ping.addEventListener('click', () => changeMode('ping'));
  traffic.addEventListener('click', () => changeMode('traffic'));
  pin.addEventListener('click', () => {
    settings.pinned = !settings.pinned;
    renderWidget();
    saveSettings();
    tell(settings.pinned ? 'Виджет закреплён поверх рабочего окна.' : 'Теперь рабочее окно может перекрыть виджет.');
  });

  form.addEventListener('submit', event => {
    event.preventDefault();
    if (!validThreshold(threshold.valueAsNumber)) return;
    settings.threshold = threshold.valueAsNumber;
    saveSettings();
    tell(`Порог пинга сохранён: ${settings.threshold} мс.`);
  });

  spike.addEventListener('click', () => {
    showSpike = true;
    renderWidget();
    if (slowPing.every(sample => sample > settings.threshold)) {
      tell(`Пример уведомления. Пинг трижды был 245 мс. Это выше порога ${settings.threshold} мс.`, 'alert');
    } else {
      tell(`Пинг трижды был 245 мс. Порог ${settings.threshold} мс не превышен.`);
    }
  });

  if (reopen) {
    reopen.addEventListener('click', () => {
      widget.hidden = !widget.hidden;
      reopen.textContent = widget.hidden ? 'Открыть виджет' : 'Закрыть виджет';
      if (widget.hidden) {
        tell('Виджет закрыт. Положение и настройки сохранены.');
      } else {
        threshold.value = settings.threshold;
        showSpike = false;
        renderWidget();
        tell('Виджет открыт. Положение и настройки на месте.');
      }
    });
  }

  handle.addEventListener('pointerdown', event => {
    if (drag || !event.isPrimary || event.button !== 0) return;
    justDragged = false;
    drag = { id: event.pointerId, x: event.clientX, y: event.clientY, position: { ...position }, moved: false };
    handle.setPointerCapture(event.pointerId);
  });

  handle.addEventListener('pointermove', event => {
    if (drag?.id !== event.pointerId) return;
    const dx = event.clientX - drag.x;
    const dy = event.clientY - drag.y;
    if (!drag.moved && Math.hypot(dx, dy) < 3) return;
    drag.moved = true;
    widget.dataset.dragging = 'true';
    moveWidget(drag.position.left + dx, drag.position.top + dy);
  });

  function finishDrag(event) {
    if (drag?.id !== event.pointerId) return;
    justDragged = drag.moved;
    drag = null;
    delete widget.dataset.dragging;
    if (justDragged) {
      saveSettings();
      tell('Положение виджета сохранено.');
    }
  }

  for (const type of ['pointerup', 'pointercancel', 'lostpointercapture']) {
    handle.addEventListener(type, finishDrag);
  }

  handle.addEventListener('click', event => {
    if (!justDragged || !event.detail) tell('Перетащи виджет за эту кнопку или двигай его стрелками.');
    justDragged = false;
  });

  handle.addEventListener('keydown', event => {
    const offset = direction[event.key];
    if (!Array.isArray(offset)) return;
    event.preventDefault();
    const step = event.shiftKey ? 40 : 12;
    moveWidget(position.left + offset[0] * step, position.top + offset[1] * step);
    saveSettings();
    tell('Положение виджета сохранено.');
  });

  threshold.value = settings.threshold;
  const resize = new ResizeObserver(() => placeWidget());
  resize.observe(stage);
  resize.observe(widget);
  renderWidget();
})();

;(()=>{
 const slider=document.getElementById('glassRange'),win=document.getElementById('widgetWindow')
 if(!slider||!win)return
 try{slider.value=localStorage.getItem('pinglo-alpha')||100}catch{}
 function apply(){
  document.getElementById('glassValue').textContent=slider.value+' %'
  win.style.opacity=win.matches(':hover,:focus-within')?1:Number(slider.value)/100
 }
 slider.oninput=()=>{apply();try{localStorage.setItem('pinglo-alpha',slider.value)}catch{}}
 for(const key of ['pointerenter','pointerleave','focusin','focusout'])win.addEventListener(key,()=>requestAnimationFrame(apply))
 apply()
})()
