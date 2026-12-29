const $=id=>document.getElementById(id)
const range=$('pos')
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
const samples=Array.from({length:61},(_,t)=>{
 const spike=Math.exp(-((t-38)**2)/10)
 return {ping:Math.round(11+3*Math.sin(t*.85)+2*Math.cos(t*2.7)+233*spike+66*Math.exp(-((t-15)**2)/13)+36*Math.exp(-((t-51)**2)/4)),
 down:13+5*Math.sin(t*.5)+17*Math.sin(t*.22)**8+10*Math.cos(t*.88)**4+3*Math.sin(t*1.7),up:3+4*Math.sin(t/3)**6+1.6*Math.cos(t*2.7),wifi:Math.round(82-38*spike+Math.sin(t)*3)}
})
const fmt=x=>x.toLocaleString('ru-RU',{maximumFractionDigits:1})
function render(){
 const {ctx:c,w,h}=canvas('wave')
 const t=+range.value,d=samples[t],ms=d.ping
 const time=i=>i===60?'19:42:00':'19:41:'+String(i).padStart(2,'0')
 $('stamp').textContent=time(t)
 $('axis').textContent=ping?'ПК → РОУТЕР · мс':'↓ Загрузка   ↑ Отдача · Мбит/с'
 $('caption').textContent=ping?'ДО РОУТЕРА':'ЗАГРУЗКА'
 $('val').textContent=ping?ms:fmt(d.down);$('unit').textContent=ping?'мс':'Мбит/с'
 $('state').textContent=ping?(ms>100?'Скачок задержки':ms>40?'Выше обычного':'Ровный сигнал'):'↑ '+fmt(d.up)+' Мбит/с'
 $('state').style.color=ping?(ms>40?'#ffc280':'#76e3bd'):'#beafff'
 $('down').textContent=fmt(d.down)+' Мбит/с';$('up').textContent=fmt(d.up)+' Мбит/с';$('wifi').textContent=d.wifi+' %'
 range.setAttribute('aria-valuetext',time(t)+' '+$('val').textContent+' '+$('unit').textContent)
 const l=31,r=w-12,base=h-24,x=i=>l+(r-l)*i/60,y=n=>base-n*(base-17)/(ping?280:50)
 range.style.left=l+'px';range.style.width=(r-l)+'px'
 c.font='11px Consolas, monospace';c.fillStyle='#98a8c0'
 function line(x1,y1,x2,y2,color){c.strokeStyle=color;c.beginPath();c.moveTo(x1,y1);c.lineTo(x2,y2);c.stroke()}
 for(let i=0;i<=60;i++)line(x(i),0,x(i),i%5===0?10:4,'#40506a')
 for(let j=0;j<5;j++){
  let v=(ping?70:12.5)*j
  c.fillText(fmt(v),0,y(v)+3);c.setLineDash([3,5]);line(l,y(v),r,y(v),'#33405a');c.setLineDash([])
  if(w>410||j%2===0)c.fillText(time(j*15),Math.min(w-54,x(j*15)-24),h-4)
 }
 for(let key of ping?['ping']:['down','up']){
  const color=key==='up'?'#ba9bff':'#7adbff'
  c.beginPath();c.moveTo(l,y(samples[0][key]))
  for(let i=1;i<=60;i++){let mid=x(i-.5);c.bezierCurveTo(mid,y(samples[i-1][key]),mid,y(samples[i][key]),x(i),y(samples[i][key]))}
  c.lineWidth=2;c.strokeStyle=color;c.stroke();c.lineTo(r,base);c.lineTo(l,base)
  const g=c.createLinearGradient(0,10,0,base);g.addColorStop(0,color+'66');g.addColorStop(1,color+'04');c.fillStyle=g;c.fill()
 }
 c.lineWidth=1;line(x(t),1,x(t),base,'#9be5ff')
 c.fillStyle='#86efba';c.fillRect(x(t)-4,0,8,7);c.beginPath();c.arc(x(t),y(d[ping?'ping':'down']),4,0,Math.PI*2);c.fill();c.strokeStyle='white';c.stroke()
}
function pause(){
 clearInterval(timer)
 timer=null
 $('play').textContent='▶'
 $('play').setAttribute('aria-label','Воспроизвести демо')
}
function step(n){range.value=Math.max(0,Math.min(60,+range.value+n));render()}
$('play').onclick=()=>{
 if(timer)return pause()
 if(+range.value===60)step(-60)
 $('play').setAttribute('aria-label','Пауза')
 $('play').textContent='Ⅱ';timer=setInterval(()=>{step(1);if(+range.value===60)pause()},325)
}
$('prev').onclick=()=>{pause();step(-1)}
$('next').onclick=()=>{pause();step(1)}
for(const id of ['ping','traffic'])$(id).onclick=()=>{ping=id==='ping';$('ping').setAttribute('aria-pressed',ping);$('traffic').setAttribute('aria-pressed',!ping);render()}
range.oninput=()=>{pause();scheduleRender()}
$('peak').onclick=()=>{
 pause()
 const key=ping?'ping':'down'
 range.value=samples.reduce((best,d,i)=>d[key]>samples[best][key]?i:best,0)
 render()
}

window.addEventListener('resize',scheduleRender)
document.addEventListener('visibilitychange',()=>{if(document.hidden)pause()})
render()

const screenImage=$('screen')
const reduced=matchMedia('(prefers-reduced-motion: reduce)')
document.querySelectorAll('[data-img]').forEach(button=>{
 button.onclick=()=>{
  document.querySelector('[data-img][aria-pressed=true]').setAttribute('aria-pressed','false')
  button.setAttribute('aria-pressed','true')
  screenImage.classList.remove('swap')
  screenImage.src=button.dataset.img+'.png'
  screenImage.alt=button.textContent+' · демо HOP/01'
 }
})
screenImage.onload=()=>screenImage.classList.add('swap')

function showImage(sticker){
 pause()
 $('full').src=sticker?'neko.svg':screenImage.src
 $('full').alt=sticker?'Нэко, хранитель первого хопа':screenImage.alt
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
    $('gift').download='HOP01-neko.png'
   }
  }catch{
   $('gift').href='neko.svg'
   $('gift').download='HOP01-neko.svg'
  }
 }
 $('modal').showModal()
}
$('zoom').onclick=()=>showImage(false)
$('modal').onclick=event=>{if(event.target===$('modal'))$('modal').close()}

const normalHint=$('hint').textContent
function petals(){
 if(reduced.matches)return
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
 $('dev').setAttribute('aria-pressed',String(enabled))
 $('hint').textContent=enabled?'// dev mode · Пока ты искал баг, кот спрятался в зелёной сетке.':normalHint
 if(enabled)petals()
 else $('sakura').replaceChildren()
}
$('cat').onclick=toggleDev
$('dev').onclick=toggleDev
document.addEventListener('keydown',event=>{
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
const palette=['#252d36','#0e4429','#006d32','#26a641','#39d353']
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
if(location.hash==='#check')$('check').open=true

// Two layers of paths are calculated once. Only their transforms animate.
const stage=document.querySelector('.stage')
const ribbon=$('ribbon')
const svgNode=name=>document.createElementNS('http://www.w3.org/2000/svg',name)
for(let layer=0;layer<2;layer++){
 const group=svgNode('g')
 group.setAttribute('fill','none')
 group.setAttribute('stroke','url(#film)')
 for(let i=0;i<38;i++){
  const path=svgNode('path'),k=i/37
  let line=''
  for(let x=0;x<=1200;x+=4){
   const f=x/1200
   const envelope=Math.pow(Math.sin(Math.PI*f),.68)
   const phase=12*f+1.9*k+layer*2.7
   const y=185+.85*envelope*(140*Math.sin(phase)+46*Math.cos(21*f-k*2)+42*(k-.5))
   line+=(x?'L':'M')+x+' '+y.toFixed(1)
  }
  path.setAttribute('d',line)
  path.setAttribute('stroke-opacity',layer?'.34':'.68')
  path.setAttribute('stroke-width',i%9?'.85':'1.6')
  group.append(path)
 }
 ribbon.append(group)
}
stage.onpointermove=e=>{
 if(e.pointerType!=='mouse')return
 const r=stage.getBoundingClientRect()
 ribbon.style.setProperty('--x',((e.clientX-r.left)/r.width-.5)*35+'px')
 ribbon.style.setProperty('--y',((e.clientY-r.top)/r.height-.5)*32+'px')
}
stage.onpointerleave=()=>{ribbon.style.removeProperty('--x');ribbon.style.removeProperty('--y')}
const colors=document.querySelectorAll('.modes button')
colors.forEach((button,i)=>button.onclick=()=>{
 colors.forEach(b=>b.setAttribute('aria-pressed',b===button))
 ribbon.querySelectorAll('g').forEach(g=>g.setAttribute('stroke',['url(#film)','#86efba','#bba3ff'][i]))
})
