const $=id=>document.getElementById(id)
const root=document.documentElement
const tabs=[...document.querySelectorAll('[data-mode]')]
const data=[['Steam',31.4,.8],['Edge',2.1,.2],['Discord',.4,1.3],['Spotify',.1,.01]]
const items=[['19:41:35','Пик пинга','245 мс'],['19:41:30','Запись LAN','192.0.2.24'],['19:40:00','Сеть подключена','Wi-Fi']]
const devices=[['Телевизор','24','19:41:30'],['Принтер','36','19:40:00'],['Планшет','61','19:40:00']]
let mode=5,upload=false,vpn=false,alpha=60,fold=false,onlyNew=false,selected=-1,tick=0,filter=false
const time=()=>new Date((19*3600+41*60+35+4*++tick)*1000).toISOString().slice(11,19)
function add(name,value){items.unshift([time(),name,value]);items.length=Math.min(items.length,40)}
function toggleVPN(){
 vpn=!vpn
 add('VPN / туннель',vpn?'Home VPN':'Отключён')
 add('DNS',vpn?'192.0.2.53':'192.0.2.1')
}
function action(id,text,on=false){return '<button id="'+id+'" class="action" aria-pressed="'+on+'">'+text+'</button>'}
const samples=[8,9,10,8,7,9,10,12,8,8,12,9,8,9,8,7,10,9,11,8,7,10,9,11,9,8,7,8,12,8,10,9,14,9,12,16,24,55,172,245,156,194,88,48,20,12,10,9,12,8,9,7,8,9,10,7,9,8,10,9,9]
const peak=samples.indexOf(Math.max(...samples))
let point=peak
// Horizontal handles keep the interpolated curve within each pair of measurements.
const path=samples.map((v,i)=>{
 const y=138-v*.49,x=i*10
 return i?'C'+(x-5)+' '+(138-samples[i-1]*.49)+' '+(x-5)+' '+y+' '+x+' '+y:'M0 '+y
}).join(' ')
function inspect(n){
 point=n
 const chart=$('chart')
 chart.value=n
 chart.parentElement.style.setProperty('--pos',n/60*100+'%')
 chart.parentElement.style.setProperty('--level',(138-samples[n]*.49)/160*100+'%')
 const stamp='19:'+ (n===60?'42:00':'41:'+String(n).padStart(2,'0'))
 const wifi=n>=37&&n<=44?42:84
 const plot=chart.parentElement
 const tip=plot.querySelector('.probe-tip')
 const x=plot.clientWidth*n/60,y=plot.clientHeight*(138-samples[n]*.49)/160
 tip.textContent=stamp+' · '+samples[n]+' мс'
 tip.style.transform='translate3d('+Math.min(Math.max(0,x-64),Math.max(0,plot.clientWidth-128))+'px,'+(y<36?y+12:y-34)+'px,0)'
 $('console').dataset.health=wifi<50?'attention':'ok'
 $('reading').textContent=samples[n]+' мс'
 $('stamp').textContent=stamp+' · Wi-Fi '+wifi+'%'
 chart.setAttribute('aria-valuetext',stamp+', '+samples[n]+' мс, Wi-Fi '+wifi+'%')
 $('jump').textContent=n===peak?'Сейчас →':'К пику ↑'
 $('hint').textContent=n>=37&&n<=44?'Пинг вырос, Wi-Fi ослаб. Проверь ближе к роутеру.':'До роутера меньше 50 мс.'
}
function render(){
 tabs.forEach((b,i)=>b.setAttribute('aria-pressed',String(+b.dataset.mode===mode)))
 document.querySelector('.cap span').textContent='ДЕМО / '+['FEED','FLOW','DNS','GLASS','LAN','PING'][mode]
 const screen=$('screen')
 $('console').dataset.health='ok'
 const focus=screen.contains(document.activeElement)?document.activeElement.id:null
 let title='',tools='',body='',hint=''
 if(mode===5){
  title='Пинг до роутера'
  tools='<button id="jump" class="action"></button>'
  body=`<div class="readout"><strong id="reading"></strong><code id="stamp"></code></div>
  <div class="plot">
  <svg viewBox="0 0 600 160" preserveAspectRatio="none" aria-hidden="true">
   <defs>
    <linearGradient id="ink" x2="0" y2="1"><stop stop-color="#bc92ff"/><stop offset="1" stop-color="#39d5ea"/></linearGradient>
    <linearGradient id="shade" x2="0" y2="1"><stop stop-color="#a691ff" stop-opacity=".7"/><stop offset="1" stop-color="#39d5ea" stop-opacity="0"/></linearGradient>
   </defs>
   <path d="${path} V160 H0Z" fill="url(#shade)"/>
   <path d="${path}" fill="none" stroke="url(#ink)" stroke-width="3" vector-effect="non-scaling-stroke" stroke-linejoin="round"/>
  </svg>
  <span class="probe-tip" aria-hidden="true"></span><input id="chart" type="range" min="0" max="60" aria-label="Секунда на графике пинга">
  </div><div class="axis"><span>19:41</span><span>↔ Проведи по графику</span><span>19:42</span></div>`
 }else if(mode===0){
  title='Лента событий'
  tools=action('event','+ Событие')+action('filter','Privacy',filter)
  const visible=items.filter(e=>!filter||['VPN / туннель','DNS','Шлюз'].includes(e[1]))
  body=visible.slice(0,5).map(e=>'<div class="row"><small>'+e[0]+'</small><b>'+e[1]+'</b><code>'+e[2]+'</code></div>').join('')||'<p>Нажми «+ Событие», чтобы увидеть смену DNS.</p>'
  hint='Смоделируй событие. Лента обновится сразу.'
 }else if(mode===1){
  title='Скорость сейчас'
  tools=action('down','↓ Загрузка',!upload)+action('up','↑ Отдача',upload)
  const k=upload?2:1,rows=[...data].sort((a,b)=>b[k]-a[k])
  body=rows.map(e=>'<div class="row flow"><b>'+e[0]+'</b><div class="track"><div style="width:'+100*e[k]/rows[0][k]+'%"></div></div><code>'+e[k]+' Мбит/с</code></div>').join('')
  hint=rows[0][0]+(upload?' отправляет':' загружает')+' больше всех. Включая обмен в сети.'
 }else if(mode===2){
  title='Настройки сети'
  tools=action('vpn',vpn?'Убрать VPN':'Имитировать VPN',vpn)
  body=[['DNS',vpn?'192.0.2.53':'192.0.2.1'],['Шлюз','192.0.2.1'],['Туннель',vpn?'Home VPN':'—']].map(e=>'<div class="row pair"><b>'+e[0]+'</b><code>'+e[1]+'</code></div>').join('')+'<p>Изменения видны во вкладке «Лента».</p>'
  hint='Только имитация. Настройки компьютера не меняются.'
 }else if(mode===3){
  title='Непрозрачность'
  tools='<code id="pct">'+alpha+' %</code>'
  body='<input id="alpha" aria-label="Непрозрачность" type="range" min="35" max="100" step="5" value="'+alpha+'"><div class="wall"><img id="glass" tabindex="0" style="opacity:'+alpha/100+'" alt="Виджет Pinglo" src="mini-strip.png?v=2241"></div>'
  hint='Двигай ползунок. Наведи курсор на виджет.'
 }else{
  title='Устройства'
  tools=action('new',onlyNew?'Все':'Новые +1',onlyNew)+action('fold',fold?'Развернуть':'Свернуть',fold)
  body=fold?'<button class="strip" id="expand">LAN 03　 +1　 192.0.2.24 ▾</button>':devices.slice(0,onlyNew?1:3).map((e,i)=>'<button class="row host" id="host'+i+'"><b>'+(i?'':'+ ')+e[0]+'</b><code>192.0.2.'+e[1]+'</code><small>'+e[2]+'</small></button>').join('')+(selected>=0?'<p>'+devices[selected][0]+' · MAC 02:00:00:00:00:'+devices[selected][1]+' · Впервые в '+devices[selected][2]+'</p>':'')
  hint='Новым может быть и знакомое устройство.'
 }
 screen.innerHTML='<div class="tools"><h3>'+title+'</h3><div>'+tools+'</div></div>'+body
 $('hint').textContent=hint
 if(mode===5)inspect(point)
 if(focus&&$(focus))$(focus).focus({preventScroll:true})
}
tabs.forEach(b=>b.onclick=()=>{if(mode===+b.dataset.mode)return;mode=+b.dataset.mode;render();window.pingloReveal?.($('screen'))})
$('screen').onclick=e=>{
 const b=e.target.closest('button');if(!b)return
 switch(b.id){
  case 'jump':inspect(point===peak?60:peak);return
  case 'vpn':case 'event':toggleVPN();break
  case 'filter':filter=!filter;break
  case 'down':case 'up':upload=b.id==='up';break
  case 'new':onlyNew=!onlyNew;selected=-1;fold=false;break
  case 'fold':case 'expand':fold=!fold;break
  default:if(b.id.startsWith('host'))selected=Number(b.id.slice(4))
 }
 render()
}
$('screen').oninput=e=>{
 if(e.target.id==='chart'){inspect(+e.target.value);return}
 alpha=Number(e.target.value);$('pct').textContent=alpha+' %';$('glass').style.opacity=alpha/100
}
function theme(){
 const light=root.dataset.theme==='light'
 $('theme').textContent=light?'☾':'☼'
 $('theme').setAttribute('aria-label',light?'Тёмная тема':'Светлая тема')
}
$('theme').onclick=()=>{
 root.dataset.theme=root.dataset.theme==='light'?'dark':'light'
 try{localStorage.setItem('pinglo-console-theme',root.dataset.theme)}catch{}
 theme()
}
$('screen').onpointermove=e=>{
 if(e.target.id==='chart'&&e.pointerType==='mouse'&&!e.buttons){
  const box=e.target.getBoundingClientRect()
  inspect(Math.max(0,Math.min(60,Math.round((e.clientX-box.left)*60/box.width))))
 }
}
const plotChoices=[...document.querySelectorAll('[data-plot]')]
const metricHints={ping:'Пинг до роутера',receive:'Скорость загрузки',send:'Скорость отдачи',wifi:'Сигнал Wi-Fi'}
function previewPlot(name){
 plotChoices.forEach(el=>el.setAttribute('aria-pressed',String(el.dataset.plot===name)))
 $('shot').src=name+'.png?v=2241'
 $('shot').alt=metricHints[name]+' в Pinglo'
 $('galleryHint').textContent=metricHints[name]+''
}
plotChoices.forEach((b,i)=>{
 b.onclick=()=>previewPlot(b.dataset.plot)
 b.onkeydown=e=>{
  if(!['ArrowLeft','ArrowRight'].includes(e.key))return
  const next=plotChoices[(i+(e.key==='ArrowRight'?1:3))%4]
  e.preventDefault();next.focus();next.click()
 }
})
const gallery=[...document.querySelectorAll('#gallery button')]
gallery.forEach(b=>b.onclick=()=>{
 gallery.forEach(a=>a.setAttribute('aria-pressed',String(a===b)))
 $('chartChoice').hidden=b.dataset.img!=='ping'
 if(b.dataset.img==='ping'){previewPlot('ping');return}
 $('galleryHint').textContent='Нажми на снимок, чтобы увеличить.'
 $('shot').src=b.dataset.img+'.png?v=2241';$('shot').alt=b.textContent+' в Pinglo'
})
const dialog=document.querySelector('dialog')
$('zoom').onclick=()=>{
 const img=dialog.querySelector('img');img.src=$('shot').src;img.alt=$('shot').alt;dialog.showModal()
}
dialog.onclick=()=>dialog.close()
gallery[0].click();theme();render()
const miniKeys=[...document.querySelectorAll('.miniTabs button')]
const miniPanels=['feed','flow','privacy','stealth','lan']
const notes=['Последние три события сети.','Три приложения с самым большим трафиком за сутки.','DNS, шлюз и обнаруженный туннель.','В приложении ползунок меняет прозрачность окна.','Записи из кэша Windows и время первого появления.']
let selectedTab=0,traffic=false
function miniPreview(){
 miniKeys.forEach((b,i)=>b.setAttribute('aria-pressed',String(selectedTab===i)))
 $('miniShot').src='mini-'+miniPanels[selectedTab]+(traffic?'-traffic':'')+'.png?v=2241'
 $('miniShot').alt='Pinglo · '+miniKeys[selectedTab].ariaLabel
 $('miniNote').textContent=notes[selectedTab]
 $('metric').setAttribute('aria-label',traffic?'Переключить график на пинг':'Переключить график на трафик')
}
miniKeys.forEach((b,i)=>{
 b.onclick=()=>{selectedTab=i;miniPreview()}
 b.onkeydown=e=>{
  if(!['ArrowLeft','ArrowRight'].includes(e.key))return
  e.preventDefault()
  const key=miniKeys[(i+(e.key==='ArrowRight'?1:4))%5]
  key.focus();key.click()
 }
})
$('metric').onclick=()=>{traffic=!traffic;miniPreview()}
miniPreview()
const dock=$('dockBtn'),panel=$('dockPanel')
const pin=$('samplePin'),more=$('sampleMore'),sheet=$('sampleSettings'),opacity=$('sampleOpacity')
function menu(open){
 sheet.hidden=!open
 more.setAttribute('aria-expanded',String(open))
 if(open)opacity.focus({preventScroll:true})
}
opacity.oninput=()=>{
 $('alphaValue').textContent=opacity.value+' %'
 panel.style.setProperty('--visibility',opacity.value/100)
}
more.onclick=()=>menu(sheet.hidden)
$('sampleDone').onclick=()=>{menu(false);more.focus({preventScroll:true})}
pin.onclick=()=>{pinned=!pinned;showPanel(true);if(!pinned)pin.blur()}
$('sampleClose').onclick=()=>{pinned=false;showPanel(false);dock.focus({preventScroll:true})}
let pinned=false,delay
function showPanel(show){
 clearTimeout(delay)
 if(!show)menu(false)
 pin.setAttribute('aria-pressed',String(pinned))
 pin.setAttribute('aria-label',pinned?'Открепить виджет':'Закрепить виджет')
 panel.inert=!show
 dock.setAttribute('aria-expanded',String(show))
 dock.setAttribute('aria-label',pinned?'Свернуть виджет':show?'Закрепить виджет':'Раскрыть виджет')
 if(show)miniPreview()
 else $('miniNote').textContent='9 мс — задержка до роутера. Клик по значку закрепит окно.'
}
function hideLater(){
 clearTimeout(delay)
 delay=setTimeout(()=>{if(!pinned&&!panel.contains(document.activeElement))showPanel(false)},340)
}
dock.onpointerenter=e=>{if(e.pointerType==='mouse')showPanel(true)}
dock.onpointerleave=hideLater
panel.onpointerenter=()=>clearTimeout(delay)
panel.onpointerleave=e=>{if(e.pointerType==='mouse'&&!pinned&&sheet.hidden){if(panel.contains(document.activeElement))document.activeElement.blur();hideLater()}}
panel.onfocusout=hideLater
dock.onclick=()=>{pinned=!pinned;showPanel(pinned)}
dock.parentElement.onkeydown=e=>{if(e.key==='Escape'){if(!sheet.hidden){menu(false);more.focus();return}pinned=false;showPanel(false);dock.focus()}}
showPanel(false)
