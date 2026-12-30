(()=>{
const el=id=>document.getElementById(id)
const tabs=[...document.querySelectorAll('[data-pro]')]
let tab='radar',host=0,scanned=false,blocked=false,armed=false,triggered=false,vpn=false,cut=false,hold=false,cycle=0
const button=(id,label)=>'<button data-pro-action="'+id+'">'+label+'</button>'
const row=(a,b)=>'<div class="row pair"><b>'+a+'</b><code>'+b+'</code></div>'
function draw(){
 tabs.forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.pro===tab)))
 let body='',hint='',title=''
 if(tab==='radar'){
 title='Знакомые устройства'
 const names=['Телевизор','Принтер','Телефон'],brands=['Samsung','HP','Локальный MAC']
 body='<div class="radarBoard">'+names.map((n,i)=>'<button data-pro-action="host'+i+'" aria-label="'+n+'" aria-pressed="'+(host===i)+'">'+['📺','🖨','📱'][i]+'</button>').join('')+'</div><div class="proRead">'+names[host]+' · '+brands[host]+'</div>'+row('IP / MAC','192.0.2.'+(24+host)+' / '+['00:07:AB:00:00:01','00:01:E6:00:00:02','02:00:00:00:00:03'][host])
 hint='Кэш Windows. Расстояние условное. Онлайн и сигнал не определяются.'
 }else if(tab==='peers'){
 title='Куда подключаются программы'
 body=[['Edge [7280]','192.0.2.80:443'],['Discord [8412]','192.0.2.42:443'],...(cycle%2?[['Steam [3240]','192.0.2.71:443']]:[])].map(r=>row(...r)).join('')+'<div class="proActions">'+button('pause',hold?'▶ Продолжить':'Ⅱ Пауза')+'</div><div class="proRead">'+(hold?'Снимок на паузе':'● Обновляется каждые 2 с')+'</div>'
 hint='Активные TCP · IP и порт. Содержимое сообщений не читается.'
 }else if(tab==='ports'){
 title='Какие порты слушают на ПК?'
 body='<div>'+[22,80,443,445,3389].map(n=>'<span class="proPort '+(scanned&&n===445?'open':'')+'">'+n+'</span>').join('')+'</div><div class="proActions">'+button('scan',scanned?'Повторить':'Снять список')+'</div><div class="proRead">'+(scanned?'445 · слушает на этом ПК':'Нажми «Снять список»')+'</div>'
 hint='Локальный снимок. Доступность из сети и уязвимости не проверяются.'
 }else if(tab==='lock'){
 title='Замок для программы'
 body='<div class="proRead">'+(blocked?'🧱 Запрет исходящих':'↔ Доступ разрешён')+'</div>'+row('Программа','ExampleApp.exe')+'<div class="proActions">'+button('lock',blocked?'Снять запрет':'Запретить выход')+'</div>'
 hint='В приложении нужны права администратора и подтверждение. Правило остаётся после выхода.'
 }else if(tab==='canary'){
 title='Кто-то постучался?'
 body='<div class="proRead">'+(triggered?'🔔 Подключение с 192.0.2.24':armed?'● Ждём один контакт · 15 минут':'○ Canary выключен')+'</div>'+row('Тестовый порт',armed?'192.0.2.18:51927':'Закрыт')+'<div class="proActions">'+button('arm',armed?'Остановить':'Запустить приманку')+(armed?button('contact','Имитировать подключение'):'')+'</div>'
 hint=triggered?'Событие записано. Порт закрыт. Контакт сам по себе не доказывает взлом.':'Один случайный порт в частной сети. Брандмауэр может не пропустить контакт.'
 }else{
 title='Если VPN отключится'
 body='<div class="proRead">'+(cut?'🛑 Добавлен запрет':vpn?'● Следим за адаптером':'○ Защита выключена')+'</div>'+row('Основной адаптер','Wi-Fi')+'<div class="proActions">'+button('vpn',vpn||cut?'Снять защиту и правило':'Включить слежение')+(vpn?button('drop','Имитировать обрыв VPN'):'')+'</div>'
 hint='В приложении нужны права администратора. Возможна утечка до блокировки. Правило сохраняется.'
 }
 el('proScreen').innerHTML='<h3>'+title+'</h3>'+body
 el('proHint').textContent=hint
}
tabs.forEach(b=>b.onclick=()=>{tab=b.dataset.pro;draw()})
el('proScreen').onclick=e=>{
 const b=e.target.closest('[data-pro-action]');if(!b)return
 const id=b.dataset.proAction
 if(id.startsWith('host'))host=+id.slice(4)
 if(id==='scan')scanned=true
 if(id==='pause')hold=!hold
 if(id==='lock')blocked=!blocked
 if(id==='arm'){armed=!armed;triggered=false}
 if(id==='contact'){armed=false;triggered=true}
 if(id==='vpn'){vpn=!(vpn||cut);cut=false}
 if(id==='drop'){vpn=false;cut=true}
 draw()
}
setInterval(()=>{if(tab==='peers'&&!hold&&!document.hidden&&el('pro').getBoundingClientRect().bottom>0&&el('pro').getBoundingClientRect().top<innerHeight){cycle++;draw()}},2000)
draw()
})()
