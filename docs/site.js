const $=id=>document.getElementById(id)
const range=$('pos')
const incidentList=$('incidentList')
const incidentReset=$('incidentReset')
const incidentStatus=$('incidentStatus')
const time=i=>i===60?'19:42:00':'19:41:'+String(i).padStart(2,'0')
const fmt=x=>x.toLocaleString('ru-RU',{maximumFractionDigits:1})
let ping=true,timer
let frame=0
function scheduleRender(){
 if(frame)return
 frame=requestAnimationFrame(()=>{frame=0;render()})
}
function canvas(id){
 const node=$(id),w=node.clientWidth,h=node.clientHeight,r=Math.min(devicePixelRatio,2)
 if(node.width!==Math.floor(w*r)||node.height!==Math.floor(h*r)){
  node.width=w*r;node.height=h*r
 }
 const ctx=node.getContext('2d');ctx.setTransform(r,0,0,r,0,0);ctx.clearRect(0,0,w,h);ctx.lineWidth=1
 return {ctx,w,h}
}
const laggy=Array.from({length:61},(_,t)=>{
 const spike=Math.exp(-((t-38)**2)/10)
 return {ping:t===40?null:Math.round(11+3*Math.sin(t*.85)+2*Math.cos(t*2.7)+233*spike+66*Math.exp(-((t-15)**2)/13)+36*Math.exp(-((t-51)**2)/4)),
 down:13+5*Math.sin(t*.5)+17*Math.sin(t*.22)**8+10*Math.cos(t*.88)**4+3*Math.sin(t*1.7),up:3+4*Math.sin(t/3)**6+1.6*Math.cos(t*2.7),wifi:Math.round(82-38*spike+Math.sin(t)*3)}
})
const smooth=laggy.map((d,i)=>({
 ping:Math.round(11+3*Math.sin(i*.85)+2*Math.cos(i*2.7)),
 wifi:Math.round(85+Math.sin(i)*3),down:d.down+3,up:d.up+.5
}))
function findIncidents(series){
 const incidents=[]
 let incident=null
 for(let i=0;i<series.length;i++){
  const {ping:latency,wifi}=series[i]
  if(latency===null||latency>=100){
   if(!incident)incident={start:i,peak:null,minWifi:null}
   if(latency!==null&&(incident.peak===null||latency>series[incident.peak].ping))incident.peak=i
   if(Number.isFinite(wifi)&&(incident.minWifi===null||wifi<incident.minWifi))incident.minWifi=wifi
  }else if(incident){
   incidents.push({...incident,end:i,duration:i-incident.start})
   incident=null
  }
 }
 if(incident)incidents.push({...incident,end:series.length-1,duration:series.length-1-incident.start,ongoing:true})
 return incidents
}
const lagIncidents=findIncidents(laggy)
const stableIncidents=findIncidents(smooth)
let samples=laggy,compare=false,activeIncident=null
let incidents=lagIncidents
function viewBounds(){
 const last=samples.length-1
 if(!activeIncident)return [0,last]
 return [Math.max(0,activeIncident.start-2),Math.min(last,activeIncident.end+2)]
}
function makeIncidentCard(incident){
 const card=document.createElement('button')
 card.type='button'
 card.className='incident-card'
 card.setAttribute('aria-controls','pos')
 card.setAttribute('aria-pressed','false')
 const label=document.createElement('span')
 label.className='incident-card-title'
 label.textContent='Сбой'
 const fields=document.createElement('span')
 fields.className='incident-card-fields'
 let age=incident.duration===0?'Меньше 1 с':incident.duration+' с'
 if(incident.ongoing)age+=' · ещё идёт'
 const latency=incident.peak===null?'Нет ответа':fmt(samples[incident.peak].ping)+' мс'
 const wifi=incident.minWifi===null?'Нет данных':incident.minWifi+' %'
 for(const [name,value] of [['Начало',time(incident.start)],['Длился',age],['Пик пинга',latency],['Мин. Wi-Fi',wifi]]){
  const field=document.createElement('span')
  field.className='incident-field'
  const caption=document.createElement('span')
  caption.className='incident-field-label'
  caption.textContent=name
  if(name==='Мин. Wi-Fi')caption.title='Самый слабый сигнал Wi-Fi во время сбоя'
  const reading=document.createElement('strong')
  reading.textContent=value
  field.append(caption,reading)
  fields.append(field)
 }
 const action=document.createElement('span')
 action.className='incident-arrow'
 action.textContent='На график ↗'
 card.append(label,fields,action)
 card.addEventListener('click',()=>{
  const next=activeIncident===incident?null:incident
  selectIncident(next)
  if(next)range.parentElement.scrollIntoView({block:'nearest',behavior:reduced.matches||document.body.classList.contains('motion-paused')?'instant':'smooth'})
 })
 return card
}
function refreshIncidentCards(){
 if(!incidentList)return
 incidentList.replaceChildren(...incidents.map(makeIncidentCard))
 updateIncidentControls()
}
function updateIncidentControls(){
 if(!incidentList||!incidentReset||!incidentStatus)return
 incidentReset.hidden=!activeIncident
 $('demo').classList.toggle('incident-focused',Boolean(activeIncident))
 for(const [i,card] of [...incidentList.children].entries()){
  const selected=activeIncident===incidents[i]
  card.setAttribute('aria-pressed',String(selected))
  card.querySelector('.incident-arrow').textContent=selected?'На графике ✓':'На график ↗'
 }
 if(activeIncident){
  const through=activeIncident.ongoing?' по ':' до '
  incidentStatus.textContent='На графике сбой с '+time(activeIncident.start)+through+time(activeIncident.end)+'.'+(activeIncident.peak===null?'':' Маркер на пике.')
 }else{
  incidentStatus.textContent=incidents.length?'':'За эту минуту сбоев не было.'
 }
}
function selectIncident(incident){
 pause()
 activeIncident=incident
 const [start,end]=viewBounds()
 range.min=start
 range.max=end
 if(incident){
  setMetric(true)
  range.value=incident.peak??incident.start
 }
 updateIncidentControls()
 render()
}
if(incidentReset)incidentReset.addEventListener('click',()=>{
 const card=incidentList?.querySelector('[aria-pressed="true"]')
 selectIncident(null)
 card?.focus({preventScroll:true})
})
function scenario(stable){
 samples=stable?smooth:laggy
 incidents=stable?stableIncidents:lagIncidents
 $('stable').setAttribute('aria-pressed',stable)
 $('lag').setAttribute('aria-pressed',!stable)
 activeIncident=null
 refreshIncidentCards()
 selectIncident(null)
}
$('stable').onclick=()=>scenario(true)
$('lag').onclick=()=>scenario(false)
$('compare').onclick=()=>{
 compare=!compare
 $('compare').setAttribute('aria-pressed',compare)
 $('compare').textContent=compare?'Скрыть':'Сравнить'
 if(!document.body.classList.contains('secret'))$('hint').textContent=compare?comparisonHint:normalHint
 render()
}
function render(){
 const {ctx:c,w,h}=canvas('wave')
 const t=+range.value,d=samples[t],ms=d.ping
 $('stamp').textContent=time(t)
 $('axis').textContent=ping?'ПК → РОУТЕР · мс':'↓ Загрузка   ↑ Отдача · Мбит/с'
 $('caption').textContent=ping?'ДО РОУТЕРА':'ЗАГРУЗКА'
 $('val').textContent=ping?ms??'—':fmt(d.down);$('unit').textContent=ping?'мс':'Мбит/с'
 $('state').textContent=ping?(ms===null?'Нет ответа':ms>=100?'Скачок задержки':ms>40?'Выше обычного':'Связь стабильна'):'↑ '+fmt(d.up)+' Мбит/с'
 $('state').style.color=ping?(ms===null||ms>40?'#ffc280':'#6fdec8'):'#beafff'
 $('down').textContent=fmt(d.down)+' Мбит/с';$('up').textContent=fmt(d.up)+' Мбит/с';$('wifi').textContent=d.wifi+' %'
 range.setAttribute('aria-valuetext',time(t)+', '+(ping&&ms===null?'нет ответа от роутера':$('val').textContent+' '+$('unit').textContent))
 const alt=samples===laggy?smooth:laggy
 if(compare){
  let second=fmt(alt[t].down)+' Мбит/с'
  if(ping)second=alt[t].ping===null?'нет ответа':alt[t].ping+' мс'
  $('state').textContent=(alt===smooth?'Стабильно':'Сбой Wi-Fi')+' · '+second
  $('state').style.color='#c4ccd7'
 }
 const [start,end]=viewBounds()
 const l=31,r=w-12,base=h-24
 const x=i=>l+(r-l)*(i-start)/Math.max(1,end-start)
 const y=n=>base-n*(base-17)/(ping?280:50)
 range.style.left=l+'px';range.style.width=(r-l)+'px'
 c.font='11px Consolas, monospace';c.fillStyle='#98a8c0'
 function line(x1,y1,x2,y2,color){c.strokeStyle=color;c.beginPath();c.moveTo(x1,y1);c.lineTo(x2,y2);c.stroke()}
 for(const incident of incidents){
  if(incident.end<start||incident.start>end)continue
  const selected=incident===activeIncident
  const first=x(Math.max(start,incident.start)),last=x(Math.min(end,incident.end))
  c.fillStyle=selected?'#bf9df92b':'#bf9df91a'
  c.fillRect(first,0,Math.max(2,last-first),base)
  c.setLineDash([3,5])
  for(const boundary of [first,last])line(boundary,0,boundary,base,selected?'#c3a9ed':'#977bb578')
  c.setLineDash([])
 }
 for(let i=start;i<=end;i++)line(x(i),0,x(i),i%5===0?10:4,'#40506a')
 c.fillStyle='#98a8c0'
 for(let j=0;j<5;j++){
  const v=(ping?70:12.5)*j
  c.fillText(fmt(v),0,y(v)+3);c.setLineDash([3,5]);line(l,y(v),r,y(v),'#33405a');c.setLineDash([])
 }
 const labelGaps=Math.min(end-start,w>410?4:2)
 for(let j=0;j<=labelGaps;j++){
  const i=start+Math.round((end-start)*j/Math.max(1,labelGaps))
  c.textAlign=j===0?'left':j===labelGaps?'right':'center'
  c.fillText(time(i),x(i),h-4)
 }
 c.textAlign='left'
 function drawSeries(values,key,color,dashed=false){
  c.strokeStyle=color
  c.lineWidth=dashed?1.2:2
  c.setLineDash(dashed?[5,4]:[])
  const gradient=c.createLinearGradient(0,10,0,base)
  gradient.addColorStop(0,color+'66')
  gradient.addColorStop(1,color+'04')
  for(let first=start;first<=end;first++){
   if(values[first][key]===null)continue
   let last=first
   c.beginPath()
   c.moveTo(x(first),y(values[first][key]))
   while(last<end&&values[last+1][key]!==null){
    const mid=x(last+.5)
    c.bezierCurveTo(mid,y(values[last][key]),mid,y(values[last+1][key]),x(last+1),y(values[last+1][key]))
    last++
   }
   c.stroke()
   if(!dashed){
    c.lineTo(x(last),base)
    c.lineTo(x(first),base)
    c.fillStyle=gradient
    c.fill()
   }
   first=last
  }
  c.setLineDash([])
 }
 if(compare)drawSeries(alt,ping?'ping':'down','#c2cbd8',true)
 for(const key of ping?['ping']:['down','up'])drawSeries(samples,key,key==='up'?'#ba9bff':'#82beff')
 if(ping){
  for(let i=start;i<=end;i++){
   if(samples[i].ping!==null)continue
   const px=x(i)
   c.lineWidth=1.5
   line(px-3,base-10,px+3,base-4,'#ffb989')
   line(px+3,base-10,px-3,base-4,'#ffb989')
  }
 }
 c.lineWidth=1;line(x(t),1,x(t),base,'#82beff')
 c.fillStyle='#82beff';c.fillRect(x(t)-4,0,8,7)
 if(!ping||ms!==null){
  c.beginPath();c.arc(x(t),y(ping?ms:d.down),4,0,Math.PI*2);c.fill();c.strokeStyle='white';c.stroke()
 }
}
function pause(){
 clearInterval(timer)
 timer=null
 $('play').textContent='▶'
 $('play').setAttribute('aria-label','Воспроизвести демо')
}
function step(n){range.value=Math.max(+range.min,Math.min(+range.max,+range.value+n));render()}
$('play').onclick=()=>{
 if(timer)return pause()
 if(+range.value===+range.max){range.value=range.min;render()}
 $('play').setAttribute('aria-label','Пауза')
 $('play').textContent='Ⅱ';timer=setInterval(()=>{step(1);if(+range.value===+range.max)pause()},325)
}
$('prev').onclick=()=>{pause();step(-1)}
$('next').onclick=()=>{pause();step(1)}
function setMetric(showPing){
 ping=showPing
 $('ping').setAttribute('aria-pressed',ping)
 $('traffic').setAttribute('aria-pressed',!ping)
}
for(const id of ['ping','traffic'])$(id).onclick=()=>{setMetric(id==='ping');render()}
range.oninput=()=>{pause();scheduleRender()}
$('peak').onclick=()=>{
 pause()
 const key=ping?'ping':'down'
 const [start,end]=viewBounds()
 let best=start
 for(let i=start+1;i<=end;i++){
  if((samples[i][key]??-Infinity)>(samples[best][key]??-Infinity))best=i
 }
 range.value=best
 render()
}

window.addEventListener('resize',scheduleRender)
document.addEventListener('visibilitychange',()=>{if(document.hidden)pause()})
refreshIncidentCards()
render()

const screenImage=$('screen')
const reduced=matchMedia('(prefers-reduced-motion: reduce)')
document.querySelectorAll('[data-img]').forEach(button=>{
 button.onclick=()=>{
  document.querySelector('[data-img][aria-pressed=true]').setAttribute('aria-pressed','false')
  button.setAttribute('aria-pressed','true')
  screenImage.classList.remove('swap')
  screenImage.src=button.dataset.img+'.png?v=227web'
  screenImage.alt=button.textContent+' · демо Pinglo'
  const screenCaption=$('screenCaption')
  if(screenCaption)screenCaption.textContent=button.dataset.description||screenImage.alt
 }
})
screenImage.onload=()=>screenImage.classList.add('swap')

function showImage(sticker,source=screenImage.src,description=screenImage.alt){
 pause()
 $('full').src=sticker?'neko.svg':source
 $('full').alt=sticker?'Нэко, хранитель первого хопа':description
 $('full').style.width=sticker?'240px':'auto'
 $('gift').hidden=!sticker
 if(sticker){
  const image=$('cat').querySelector('img')
  const stickerCanvas=document.createElement('canvas')
  stickerCanvas.width=800
  stickerCanvas.height=740
  try{
   if(image.naturalWidth){
    stickerCanvas.getContext('2d').drawImage(image,0,0,800,740)
    $('gift').href=stickerCanvas.toDataURL('image/png')
    $('gift').download='Pinglo-neko.png'
   }
  }catch{
   $('gift').href='data:image/svg+xml;charset=utf-8,'+encodeURIComponent("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 160 148\" fill=\"none\" stroke=\"#10161e\" stroke-width=\"5\" stroke-linecap=\"round\" stroke-linejoin=\"round\">\n<defs><path id=\"cat\" d=\"M22 68Q17 31 25 17Q30 11 61 34Q79 30 95 34Q126 10 131 17Q139 36 134 65C163 116 116 130 78 130S-2 112 22 68Z\"/></defs>\n<use href=\"#cat\" fill=\"white\" stroke=\"white\" stroke-width=\"17\"/>\n<use href=\"#cat\" fill=\"#fafafa\"/>\n<path d=\"M30 46L31 29L46 39M111 39L125 29L126 47\" fill=\"#ff91b6\" stroke-width=\"3\"/>\n<path d=\"M13 68Q80 49 143 68L136 94Q130 105 93 98L80 85L67 98Q28 105 21 93Z\" fill=\"#10161e\"/>\n<path d=\"M35 79H45L51 67M49 85L57 69M56 85L64 70H72M100 77L110 70L119 77\" stroke=\"#77f6ac\" stroke-width=\"5\"/>\n<path d=\"M70 110Q76 116 80 108Q84 116 90 110\" stroke-width=\"3\"/>\n<path d=\"M36 107H47M111 107H122\" stroke=\"#ff4d8d\"/>\n<path d=\"M65 36L72 45M80 34L85 42M94 37L97 42\" stroke-width=\"4\"/>\n<path d=\"M140 25Q141 12 148 11Q141 8 140 3Q137 10 131 11Q139 14 140 25Z\" fill=\"#ff4d8d\" stroke=\"#ff4d8d\" stroke-width=\"2\"/>\n</svg>")
   $('gift').download='Pinglo-neko.svg'
  }
 }
 $('modal').showModal()
}
$('zoom').onclick=()=>showImage(false)
document.querySelectorAll('button[data-preview]').forEach(button=>{
 button.onclick=()=>showImage(false,button.dataset.preview,button.dataset.previewAlt||'Демонстрационный снимок Pinglo')
})
$('modal').onclick=event=>{if(event.target===$('modal'))$('modal').close()}

const comparisonHint='Пунктир показывает второй сценарий. Перетащи маркер для сравнения в одну и ту же секунду.'
const normalHint=$('hint').textContent
function petals(){
 if(reduced.matches||document.body.classList.contains('motion-paused'))return
 const layer=$('sakura')
 layer.replaceChildren()
 for(let n=0;n<28;n++){
  const petal=document.createElement('span')
  petal.style.left=Math.random()*110+'%'
  petal.style.animationDelay=Math.random()*1.5+'s'
  petal.onanimationend=()=>petal.remove()
  layer.append(petal)
 }
}
function toggleDev(){
 const enabled=document.body.classList.toggle('secret')
 $('cat').setAttribute('aria-pressed',String(enabled))
 $('dev').setAttribute('aria-pressed',String(enabled))
 $('hint').textContent=enabled?'// dev mode · Пока ты искал баг, кот спрятался в синей сетке.':compare?comparisonHint:normalHint
 if(enabled)petals()
 else $('sakura').replaceChildren()
}
$('cat').onclick=toggleDev
$('dev').onclick=toggleDev
document.addEventListener('keydown',event=>{
 if(event.target.tagName==='INPUT'&&event.target.type==='text')return
 if(event.repeat||event.ctrlKey||event.metaKey||event.altKey||$('modal').open)return
 if(event.key==='/'||event.code==='Slash'){
  event.preventDefault()
  toggleDev()
 }
})
const notes=[
 'Кот лёг на роутер. Сигнал тёплый.',
 'У меня всё работало. Потом я нажал «Сохранить».',
 'Рекорд дня — 0 мс. Замер был на паузе.',
 'Пинг прыгнул. Кот тоже.',
 'Починил баг. Теперь он появляется по расписанию.',
 'Один пиксель вправо. Ещё один. Верни как было.',
 'Сегодня без релиза. Кот занял кресло.',
 'Сделал тёмную тему. Встал за кофе в 04:12.',
 'За пять минут до демо Windows вспомнила про обновление.',
 'Кабель лежал в коробке с надписью «Точно не кабели».'
]
const cells=$('cells')
const secret=73
const palette=['#242937','#253858','#42588f','#6684d9','#93c3ff']
let gridSeed=73
for(let i=0;i<110;i++){
 const cell=document.createElement('button')
 const text=i===secret?'にゃん！ Нажми, чтобы забрать стикер.':notes[(i*7+Math.floor(i/9))%notes.length]
 gridSeed=gridSeed*16807%2147483647
 const tone=Math.floor(5*Math.pow(gridSeed/2147483647,1.8))
 cell.style.setProperty('--tone',palette[tone])
 cell.tabIndex=i===0?0:-1
 cell.setAttribute('aria-label',text)
 if(i===secret)cell.className='key'
 function reveal(){
  $('note').textContent=text
 }
 cell.onpointerenter=reveal
 cell.onfocus=()=>{
  cells.querySelector('[tabindex="0"]').tabIndex=-1
  cell.tabIndex=0
  reveal()
 }
 cell.onclick=()=>{
  reveal()
  if(i===secret)showImage(true)
 }
 cell.onkeydown=e=>{
  const columns=getComputedStyle(cells).gridTemplateColumns.split(' ').length
  const offset={ArrowLeft:-1,ArrowRight:1,ArrowUp:-columns,ArrowDown:columns}[e.key]
  if(offset){
   e.preventDefault()
   cells.children[i+offset]?.focus()
  }
 }
 cells.append(cell)
}
if(location.protocol==='file:'){
 for(const link of document.querySelectorAll('a[href*="/releases/download/"]')){
  link.href='../dist/'+link.href.split('/').pop()
 }
}

;document.querySelectorAll("[data-gallery-target]").forEach(link=>link.addEventListener("click",()=>{
 document.querySelector('.views [data-img="'+link.dataset.galleryTarget+'"]')?.click()
}))
