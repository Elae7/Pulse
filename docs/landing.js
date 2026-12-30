const $=id=>document.getElementById(id)
const root=document.documentElement
const tabs=[...document.querySelectorAll('.tabs button')]
const data=[['Steam',2290,38],['Edge',506,15],['Discord',257,178],['Spotify',89,8]]
const items=[['19:41:35','Пик пинга','245 мс'],['19:41:30','Запись LAN','192.0.2.24'],['19:40:00','Сеть подключена','Wi-Fi']]
const devices=[['Телевизор','24','19:41:30'],['Принтер','36','19:40:00'],['Планшет','61','19:40:00']]
let mode=0,upload=false,vpn=false,alpha=60,fold=false,onlyNew=false,selected=-1,tick=0,filter=false
const time=()=>new Date((19*3600+41*60+35+4*++tick)*1000).toISOString().slice(11,19)
function add(name,value){items.unshift([time(),name,value]);items.length=Math.min(items.length,40)}
function toggleVPN(){
 vpn=!vpn
 add('VPN / туннель',vpn?'Home VPN':'Отключён')
 add('DNS',vpn?'192.0.2.53':'192.0.2.1')
}
function action(id,text,on=false){return '<button id="'+id+'" class="action" aria-pressed="'+on+'">'+text+'</button>'}
function render(){
 tabs.forEach((b,i)=>b.setAttribute('aria-pressed',String(i===mode)))
 document.querySelector('.cap span').textContent='DEMO / 0'+(mode+1)
 const screen=$('screen')
 const focus=screen.contains(document.activeElement)?document.activeElement.id:null
 let title='',tools='',body='',hint=''
 if(mode===0){
  title='Лента событий'
  tools=action('event','+ Событие')+action('filter','Privacy',filter)
  const visible=items.filter(e=>!filter||['VPN / туннель','DNS','Шлюз'].includes(e[1]))
  body=visible.slice(0,5).map(e=>'<div class="row"><small>'+e[0]+'</small><b>'+e[1]+'</b><code>'+e[2]+'</code></div>').join('')||'<p>Нажми «+ Событие», чтобы увидеть смену DNS.</p>'
  hint='Смоделируй событие. Лента обновится сразу.'
 }else if(mode===1){
  title='За 24 часа'
  tools=action('down','↓ Загрузка',!upload)+action('up','↑ Отдача',upload)
  const k=upload?2:1,rows=[...data].sort((a,b)=>b[k]-a[k])
  body=rows.map(e=>'<div class="row flow"><b>'+e[0]+'</b><div class="track"><div style="width:'+100*e[k]/rows[0][k]+'%"></div></div><code>'+e[k]+' МБ</code></div>').join('')
  hint='Смени сортировку и найди самое активное приложение.'
 }else if(mode===2){
  title='Изменения'
  tools=action('vpn',vpn?'Отключить VPN':'Включить VPN',vpn)
  body=[['DNS',vpn?'192.0.2.53':'192.0.2.1'],['Шлюз','192.0.2.1'],['Туннель',vpn?'Home VPN':'—']].map(e=>'<div class="row pair"><b>'+e[0]+'</b><code>'+e[1]+'</code></div>').join('')+'<p>Пример подключения. Изменения попадают в Net Feed.</p>'
  hint='Только имитация. Настройки компьютера не меняются.'
 }else if(mode===3){
  title='Непрозрачность'
  tools='<code id="pct">'+alpha+' %</code>'
  body='<input id="alpha" aria-label="Непрозрачность" type="range" min="35" max="100" step="5" value="'+alpha+'"><div class="wall"><img id="glass" tabindex="0" style="opacity:'+alpha/100+'" alt="Виджет Pinglo" src="mini-strip.png?v=280"></div>'
  hint='Двигай ползунок. Наведи курсор на виджет.'
 }else{
  title='Кэш Windows'
  tools=action('new',onlyNew?'Все':'Новые +1',onlyNew)+action('fold',fold?'Развернуть':'Свернуть',fold)
  body=fold?'<button class="strip" id="expand">LAN 03　 +1　 192.0.2.24 ▾</button>':devices.slice(0,onlyNew?1:3).map((e,i)=>'<button class="row host" id="host'+i+'"><b>'+(i?'':'+ ')+e[0]+'</b><code>192.0.2.'+e[1]+'</code><small>'+e[2]+'</small></button>').join('')+(selected>=0?'<p>'+devices[selected][0]+' · MAC 02:00:00:00:00:'+devices[selected][1]+' · Впервые в '+devices[selected][2]+'</p>':'')
  hint='Нажми запись для деталей или сверни LAN в строку.'
 }
 screen.innerHTML='<div class="tools"><h3>'+title+'</h3><div>'+tools+'</div></div>'+body
 $('hint').textContent='Пример · '+hint
 if(focus&&$(focus))$(focus).focus({preventScroll:true})
}
tabs.forEach((b,i)=>b.onclick=()=>{mode=i;render()})
$('screen').onclick=e=>{
 const b=e.target.closest('button');if(!b)return
 switch(b.id){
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
const gallery=[...document.querySelectorAll('#gallery button')]
gallery.forEach(b=>b.onclick=()=>{
 gallery.forEach(a=>a.setAttribute('aria-pressed',String(a===b)))
 $('shot').src=b.dataset.img+'.png?v=280';$('shot').alt=b.textContent+' в Pinglo'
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
 $('miniShot').src='mini-'+miniPanels[selectedTab]+(traffic?'-traffic':'')+'.png?v=280'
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
let pinned=false,delay
function showPanel(show){
 clearTimeout(delay)
 panel.inert=!show
 dock.setAttribute('aria-expanded',String(show))
 dock.setAttribute('aria-label',pinned?'Свернуть виджет':show?'Закрепить виджет':'Раскрыть виджет')
 if(show)miniPreview()
 else $('miniNote').textContent='В Pinglo нажми «Строка» и перетащи её в свободное место на панели задач.'
}
function hideLater(){
 clearTimeout(delay)
 delay=setTimeout(()=>{if(!pinned&&!panel.contains(document.activeElement))showPanel(false)},340)
}
dock.onpointerenter=e=>{if(e.pointerType==='mouse')showPanel(true)}
dock.onpointerleave=hideLater
panel.onpointerenter=()=>clearTimeout(delay)
panel.onpointerleave=hideLater
panel.onfocusout=hideLater
dock.onclick=()=>{pinned=!pinned;showPanel(pinned)}
dock.parentElement.onkeydown=e=>{if(e.key==='Escape'){pinned=false;showPanel(false);dock.focus()}}
showPanel(false)
