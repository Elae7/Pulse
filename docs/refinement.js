(() => {
 const en=document.documentElement.lang==='en';
 const shot=document.getElementById('heroShot');
 if(!shot)return;
 const buttons=[...document.querySelectorAll('[data-preview]')];
 const caption=document.querySelector('.preview-description');
 const labels={
  ping:en?'Latency, traffic and Wi-Fi on one chart.':'Пинг, трафик и Wi-Fi на одном графике.',
  health:en?'Recent readings, separate internet check and local advice.':'Недавние замеры, отдельная проверка интернета и локальные советы.',
  network:en?'Windows records and on-demand local discovery.':'Записи Windows и ручной поиск в локальной сети.'
 };
 function show(button){
  const key=button.dataset.preview;
  if(!Object.prototype.hasOwnProperty.call(labels,key))return;
  buttons.forEach(b=>b.setAttribute('aria-pressed',String(b===button)));
  const source=key+(en?'-en':'')+'.png?v=226web';
  if(shot.getAttribute('src')===source)return;
  shot.src=source;
  shot.alt=(en?'Pinglo screenshot: ':'Снимок Pinglo: ')+button.textContent.trim();
  caption.textContent=labels[key];
  if(window.pingloMotion?.()){
   shot.getAnimations().filter(animation=>animation.id==='preview').forEach(animation=>animation.cancel());
   shot.animate([{opacity:.76},{opacity:1}],{id:'preview',duration:180,easing:'ease-out'});
  }
 }
 for(const button of buttons){
  button.addEventListener('click',()=>show(button));
  button.addEventListener('keydown',event=>{
   if(!['ArrowLeft','ArrowRight','Home','End'].includes(event.key))return;
   const i=event.key==='Home'?0:event.key==='End'?buttons.length-1:(buttons.indexOf(button)+(event.key==='ArrowRight'?1:-1)+buttons.length)%buttons.length;
   event.preventDefault();buttons[i].focus();show(buttons[i]);
  });
 }
 // Existing deep links can still reach folded demos, even before expanding them manually.
 function revealHash(){
  let target;try{target=document.getElementById(decodeURIComponent(location.hash.slice(1)));}catch{return}
  if(!target)return;
  for(let parent=target.parentElement;parent;parent=parent.parentElement)if(parent.tagName==='DETAILS')parent.open=true;
  if(target.closest('details.advanced-play'))target.scrollIntoView({block:'start'});
 }
 window.addEventListener('hashchange',revealHash);revealHash();
})();
