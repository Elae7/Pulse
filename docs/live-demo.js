(() => {
 const en=document.documentElement.lang==='en';
 const t=(ru,enText)=>en?enText:ru;
 const section=document.createElement('section');
 section.className='live-demo';
 section.setAttribute('aria-label',t('Возможности Pinglo 2.22','Pinglo 2.22 features'));
 section.innerHTML='<h2>'+t('Кто занят сетью?','Who is using the network?')+'</h2>'+
 '<div class="live-tabs" role="group"><button aria-pressed="true" data-live="traffic">'+t('Трафик','Traffic')+'</button><button aria-pressed="false" data-live="devices">'+t('Устройства','Devices')+'</button><button aria-pressed="false" data-live="wifi">'+t('Знакомый Wi-Fi','Familiar Wi-Fi')+'</button></div>'+
 '<div class="live-surface"></div><small>'+t('Демоданные · Pinglo 2.22.2','Sample data · Pinglo 2.22.2')+'</small>';
 document.querySelector('.graph-first').after(section);
 let view='traffic',tick=0;
 const surface=section.querySelector('.live-surface');
 const apps=[['Steam',31.4,.8],['Discord',.4,1.3],['Edge',2.1,.2]];
 function render(){
  if(view==='traffic'){
   const current=apps.map((app,i)=>({name:app[0],down:app[1]*(1+.17*Math.sin(tick+i)),up:app[2]})).sort((a,b)=>b.down+b.up-a.down-a.up);
   surface.innerHTML=current.map((app,i)=>'<div class="live-row '+(i===0?'leader':'')+'"><strong>'+(i===0?'★ ':'')+app.name+'</strong><div class="live-meter"><i style="width:'+Math.max(3,app.down/40*100)+'%"></i></div><code>↓ '+app.down.toFixed(1)+'　↑ '+app.up.toFixed(1)+'</code></div>').join('')+
   '<p>'+t('Мбит/с · Включая локальный обмен. В приложении — по кнопке с разрешением Windows.','Mbps · Includes local traffic. In the app, start with Windows permission.')+'</p>';
  }else if(view==='devices'){
   surface.innerHTML='<div class="live-row"><strong>'+t('Роутер','Router')+'</strong><span>'+t('Отвечает','Responding')+'</span></div><div class="live-row"><strong>'+t('Телевизор','TV')+'</strong><span>'+t('Недавно в сети','Recently active')+'</span></div><div class="live-row leader"><strong>'+t('Принтер','Printer')+'</strong><span>'+t('Новое устройство','New device')+'</span></div><details><summary>'+t('Видели раньше · 3','Seen before · 3')+'</summary><p>'+t('Планшет · Телефон · Ноутбук','Tablet · Phone · Laptop')+'</p></details><p>'+t('Из данных Windows. Новая запись может принадлежать знакомому устройству.','From Windows records. A new entry may be a familiar device.')+'</p>';
  }else{
   surface.innerHTML='<div class="live-wifi"><button data-network="home">'+t('Дом','Home')+'</button><button data-network="work">'+t('Работа','Work')+'</button><button data-network="vpn">VPN</button><button data-network="change">'+t('Изменение дома','Change at home')+'</button></div><div class="live-note" role="status">'+t('Выбери пример подключения.','Choose a connection example.')+'</div><p>'+t('Изменения подтверждаются тремя замерами.','Changes are confirmed across three readings.')+'</p>';
  }
 }
 section.querySelectorAll('[data-live]').forEach(button=>button.onclick=()=>{
  view=button.dataset.live;
  section.querySelectorAll('[data-live]').forEach(item=>item.setAttribute('aria-pressed',String(item===button)));
  render();
 });
 surface.onclick=event=>{
  const button=event.target.closest('[data-network]');
  if(!button)return;
  surface.querySelectorAll('[data-network]').forEach(item=>item.setAttribute('aria-pressed',String(item===button)));
  surface.querySelector('.live-note').textContent=button.dataset.network==='change'?
   t('Изменился роутер. Если ты ничего не менял, проверь эту сеть.','Router changed. Check this network if the change was unexpected.'):
   t('Знакомое подключение. Тихо работаем дальше.','Familiar connection. No alert needed.');
 };
 render();
 let timer=null,visible=false;
 const reduced=matchMedia('(prefers-reduced-motion: reduce)');
 const sync=()=>{
  clearInterval(timer);timer=null;
  if(visible&&!document.hidden&&!reduced.matches&&document.documentElement.dataset.motion!=='reduce')
   timer=setInterval(()=>{if(view==='traffic'){tick++;render();}},1600);
 };
 new IntersectionObserver(entries=>{visible=entries[0].isIntersecting;sync();}).observe(section);
 document.addEventListener('visibilitychange',sync);reduced.addEventListener('change',sync);
 new MutationObserver(sync).observe(document.documentElement,{attributes:true,attributeFilter:['data-motion']});
})();
