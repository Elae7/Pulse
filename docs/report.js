(() => {
  const el = id => document.getElementById(id);
  const en = document.documentElement.lang === 'en';
  const text = (ru, english) => en ? english : ru;
  const demo = [9,11,9,8,7,8,12,8,10,9,14,9,12,16,24,55,172,245,156,194,88,48,20,12,10,9,12,8,9,7,8,9,10,7,9,8,10,9,9]
    .map((ping,i) => ({time:i===38 ? '19:42:00' : '19:41:'+(i+22), ping, wifi:i>=15 && i<=22 ? 42 : 84}));
  const from = el('fromPoint'), to = el('toPoint');
  let readings, focusedPeak = false, revision = 0;
  function atMoment(rows) {
    const peak = rows.filter(row => row.ping !== null).reduce((best,row) =>
      !best || row.ping > best.ping ? row : best, null);
    el('insight').textContent = peak && peak.ping >= 100 && peak.wifi !== null && peak.wifi < 45
      ? text('В момент скачка Wi‑Fi был слабым. Сравните с замером ближе к роутеру.',
             'Wi-Fi was weak at the peak. Compare with a reading closer to your router.') : '';
    return peak ? text('Пик задержки до роутера · ','Router delay peaked · ') +
      peak.time + ' · ' + peak.ping + text(' мс',' ms') :
      text('Нет замеров до роутера','No router readings');
  }
  function refresh() {
    const first = Number(from.value), last = Number(to.value);
    const rows = readings.slice(first,last+1);
    el('resetReport').hidden = readings === demo && (focusedPeak || first === 0 && last === readings.length - 1);
    el('resetReport').textContent = readings === demo ? text('Сбросить период','Reset range') : text('Вернуть пример','Return to sample');
    el('selectPeak').textContent = focusedPeak ? text('Весь период','Show full range') : text('Показать пик','Show peak');
    el('peakHint').textContent = focusedPeak
      ? text('Сейчас видны замеры рядом с пиком.','Showing the readings around the peak.')
      : el('selectPeak').disabled
        ? text('Для сравнения нужны хотя бы два замера и одно значение задержки.','To compare, provide at least two samples and one latency reading.')
        : text('Сравните замеры до и после пика.','Compare the readings just before and after the peak.');
    const valid = rows.filter(r => r.ping !== null);
    const signals = rows.filter(r => r.wifi !== null);
    const peak = valid.reduce((v,r) => Math.max(v,r.ping),0);
    const low = signals.reduce((v,r) => Math.min(v,r.wifi),100);
    el('period').textContent = rows[0].time+' — '+rows[rows.length-1].time;
    el('reportMoment').textContent = atMoment(rows);
    from.setAttribute('aria-valuetext',rows[0].time);
    to.setAttribute('aria-valuetext',rows[rows.length-1].time);
    el('maximum').textContent = valid.length ? peak + text(' мс',' ms') : '—';
    el('minimum').textContent = signals.length ? low+'%' : '—';
    el('count').textContent = rows.length;
    const missing = rows.length-valid.length;
    el('coverage').textContent = missing ? text('Без замера пинга — ','Missing readings — ')+missing : '';
    el('coverage').hidden = !missing;
    // Keep the maximum in each column, including isolated spikes.
    const bins = Array(Math.min(120,rows.length)).fill(null);
    rows.forEach((r,i) => {
      const col = Math.floor(i*bins.length/rows.length);
      if (r.ping !== null) bins[col] = Math.max(bins[col] || 0,r.ping);
    });
    const width = 480/bins.length;
    const previous=Array.from(el('trend').children,b=>{
      const transform=getComputedStyle(b).transform;
      const scale=transform==='none'?1:new DOMMatrixReadOnly(transform).d;
      return Number(b.getAttribute('height'))*scale;
    });
    el('trend').replaceChildren(...bins.map((v,i) => {
      const bar = document.createElementNS('http://www.w3.org/2000/svg','rect');
      const height = v === null ? 0 : 3 + v*88/Math.max(1,peak);
      bar.setAttribute('x',width*i);
      bar.setAttribute('y',94-height);
      bar.setAttribute('width',width*.82);
      bar.setAttribute('height',height);
      bar.setAttribute('fill',v === peak ? '#414af1' : '#3180c3');
      const from=previous[Math.floor(i*previous.length/bins.length)]||0;
      if(height && window.pingloMotion?.()){
        bar.style.transformOrigin='0 94px';
        bar.animate([{transform:'scaleY('+from/height+')'},{transform:'scaleY(1)'}],
         {duration:270,easing:'cubic-bezier(.22,1,.36,1)'});
      }
      return bar;
    }));
  }
  function display(rows) {
    readings = rows;
    focusedPeak = false;
    el('selectPeak').disabled = rows.length < 2 || !rows.some(row => row.ping !== null);
    el('reportError').textContent = '';
    el('source').textContent = rows === demo ? text('ПРИМЕР','DEMO') : 'PINGLO / CSV';
    from.max = to.max = rows.length-1;
    from.value = 0;
    to.value = rows.length-1;
    refresh();
  }
  function parse(csv) {
    const lines = csv.replace(/^\uFEFF/,'').trim().split(/\r?\n/);
    if (lines.shift() !== '"Время";"Загрузка Мбит/с";"Отдача Мбит/с";"До шлюза мс";"Сигнал %"' || !lines.length || lines.length>50000) throw Error();
    const number = s => {
      if (s === '—') return null;
      if (!/^\d{1,9}([,.]\d{1,2})?$/.test(s)) throw Error();
      return Number(s.replace(',','.'));
    };
    return lines.map(line => {
      const cells = line.split(';');
      if (cells.length !== 5 || !cells.every(c => /^"[^"]*"$/.test(c))) throw Error();
      const [stamp,down,up,delay,signal] = cells.map(c => c.slice(1,-1));
      if (!/^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d$/.test(stamp) || !Number.isFinite(Date.parse(stamp))) throw Error();
      number(down); number(up);
      const wifi = number(signal);
      if (wifi > 100) throw Error();
      return {time:stamp.replace('T',' '),ping:number(delay),wifi};
    });
  }
  from.oninput = () => { focusedPeak = false; if (+from.value > +to.value) to.value = from.value; refresh(); };
  to.oninput = () => { focusedPeak = false; if (+to.value < +from.value) from.value = to.value; refresh(); };
  el('openMetrics').onclick = () => el('metricsFile').click();
  el('metricsFile').onchange = async event => {
    const file = event.target.files[0];
    if (!file) return;
    event.target.value = '';
    const request = ++revision;
    try {
      if (file.size > 4000000) throw Error();
      const data = await file.text();
      if (revision === request) display(parse(data));
    } catch {
      if (revision !== request) return;
      display(demo);
      el('reportError').textContent = text('Файл не принят, показан пример. Нужен Pinglo-metrics.csv до 4 МБ и 50 000 строк.','File not loaded; showing the sample. Choose a Pinglo-metrics.csv file up to 4 MB and 50,000 rows.');
    }
  };
  el('selectPeak').onclick = () => {
    if (focusedPeak) {
      focusedPeak = false;
      from.value = 0;
      to.value = readings.length - 1;
      refresh();
      return;
    }
    let peak = -1;
    readings.forEach((row, i) => {
      if (row.ping !== null && (peak < 0 || row.ping > readings[peak].ping)) peak = i;
    });
    if (peak < 0) return;
    const radius = Math.min(8, Math.floor((readings.length - 1) / 3));
    from.value = Math.max(0, peak - radius);
    to.value = Math.min(readings.length - 1, peak + radius);
    focusedPeak = true;
    refresh();
  };
  el('resetReport').onclick = () => { revision++; display(demo); };
  el('printReport').onclick = () => window.print();
  display(demo);
  el('reportControls').hidden = false;
  el('staticReport').hidden = true;
})();
