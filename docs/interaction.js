(() => {
 const en=document.documentElement.lang==='en';
 const reduce=matchMedia('(prefers-reduced-motion: reduce)');
 window.pingloMotion=()=>!reduce.matches&&document.documentElement.dataset.motion!=='reduce';
 window.pingloReveal=el=>{
  if(!window.pingloMotion())return;
  el.getAnimations().filter(a=>a.id==='reveal').forEach(a=>a.cancel());
  el.animate([{opacity:.55,transform:'translateY(4px)'},{opacity:1,transform:'none'}],
   {id:'reveal',duration:255,easing:'cubic-bezier(.22,1,.36,1)'});
 };
 for(const group of document.querySelectorAll('#console .tabs,.live-tabs,.diagnosis-actions,.miniTabs,.live-wifi')){
  const buttons=[...group.querySelectorAll('button')];
  const move=(from,step)=>{
   const next=buttons[(buttons.indexOf(from)+step+buttons.length)%buttons.length];
   next.focus({preventScroll:true});next.click();
  };
  if(!group.matches('.miniTabs'))group.addEventListener('keydown',e=>{
   if(!['ArrowLeft','ArrowRight'].includes(e.key)||!buttons.includes(e.target))return;
   e.preventDefault();move(e.target,e.key==='ArrowRight'?1:-1);
  });
  let start;
  group.style.touchAction='pan-y';
  group.addEventListener('pointerdown',e=>{if(e.pointerType==='touch')start=e});
  group.addEventListener('pointercancel',()=>start=null);
  group.addEventListener('pointerup',e=>{
   if(!start||start.pointerId!==e.pointerId)return;
   const dx=e.clientX-start.clientX,dy=e.clientY-start.clientY;start=null;
   if(Math.abs(dx)<Math.max(45,Math.abs(dy)*1.5))return;
   move(buttons.find(b=>b.ariaPressed==='true')||buttons[0],dx<0?1:-1);
   const block=ev=>{ev.preventDefault();ev.stopImmediatePropagation()};
   group.addEventListener('click',block,{capture:true,once:true});
   setTimeout(()=>group.removeEventListener('click',block,true),300);
  });
 }
 const chart=document.querySelector('#screen');
 if(chart)new ResizeObserver(()=>{
  const active=chart.querySelector('#chart');
  if(active)active.dispatchEvent(new Event('input',{bubbles:true}));
 }).observe(chart);
 const toast=document.querySelector('#feedback');
 let timer;
 function confirmAction(button,text){
  clearTimeout(timer);
  document.querySelectorAll('.confirmed').forEach(b=>b.classList.remove('confirmed'));
  button.classList.add('confirmed');toast.textContent=text;toast.classList.add('visible');
  timer=setTimeout(()=>{toast.classList.remove('visible');button.classList.remove('confirmed')},2000);
 }
 for(const button of document.querySelectorAll('a.primary,.share-case')){
  const share=button.matches('.share-case');
  const icon=button.querySelector('svg');
  const slot=document.createElement('span');
  slot.className='ack';slot.ariaHidden='true';
  slot.innerHTML='<span class="before">↗</span><span class="tick">✓</span>';
  if(icon){icon.replaceWith(slot);slot.firstChild.replaceChildren(icon)}
  else{button.textContent=button.textContent.replace('↗','');button.append(slot)}
  if(share)button.closest('[data-diagnostics]').addEventListener('pinglo-copy',()=>confirmAction(button,en?'Link copied':'Ссылка скопирована'));
  else button.addEventListener('click',()=>confirmAction(button,en?'Download requested':'Запрос на скачивание отправлен'));
 }
})();