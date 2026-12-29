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
const laggy=Array.from({length:61},(_,t)=>{
 const spike=Math.exp(-((t-38)**2)/10)
 return {ping:Math.round(11+3*Math.sin(t*.85)+2*Math.cos(t*2.7)+233*spike+66*Math.exp(-((t-15)**2)/13)+36*Math.exp(-((t-51)**2)/4)),
 down:13+5*Math.sin(t*.5)+17*Math.sin(t*.22)**8+10*Math.cos(t*.88)**4+3*Math.sin(t*1.7),up:3+4*Math.sin(t/3)**6+1.6*Math.cos(t*2.7),wifi:Math.round(82-38*spike+Math.sin(t)*3)}
})
const smooth=laggy.map((d,i)=>({
 ping:Math.round(11+3*Math.sin(i*.85)+2*Math.cos(i*2.7)),
 wifi:Math.round(85+Math.sin(i)*3),down:d.down+3,up:d.up+.5
}))
let samples=laggy,compare=false
function scenario(stable){
 pause()
 samples=stable?smooth:laggy
 $('stable').setAttribute('aria-pressed',stable)
 $('lag').setAttribute('aria-pressed',!stable)
 render()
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
const fmt=x=>x.toLocaleString('ru-RU',{maximumFractionDigits:1})
function render(){
 const {ctx:c,w,h}=canvas('wave')
 const t=+range.value,d=samples[t],ms=d.ping
 document.querySelector('.stage').dataset.ping=ms
 const time=i=>i===60?'19:42:00':'19:41:'+String(i).padStart(2,'0')
 $('stamp').textContent=time(t)
 $('axis').textContent=ping?'ПК → РОУТЕР · мс':'↓ Загрузка   ↑ Отдача · Мбит/с'
 $('caption').textContent=ping?'ДО РОУТЕРА':'ЗАГРУЗКА'
 $('val').textContent=ping?ms:fmt(d.down);$('unit').textContent=ping?'мс':'Мбит/с'
 $('state').textContent=ping?(ms>100?'Скачок задержки':ms>40?'Выше обычного':'Ровный сигнал'):'↑ '+fmt(d.up)+' Мбит/с'
 $('state').style.color=ping?(ms>40?'#ffc280':'#6fdec8'):'#beafff'
 $('down').textContent=fmt(d.down)+' Мбит/с';$('up').textContent=fmt(d.up)+' Мбит/с';$('wifi').textContent=d.wifi+' %'
 range.setAttribute('aria-valuetext',time(t)+' '+$('val').textContent+' '+$('unit').textContent)
 const alt=samples===laggy?smooth:laggy
 if(compare){
  const second=ping?alt[t].ping+' мс':fmt(alt[t].down)+' Мбит/с'
  $('state').textContent=(alt===smooth?'Стабильно':'Сбой Wi-Fi')+' · '+second
  $('state').style.color='#c4ccd7'
 }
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
 if(compare){
  const key=ping?'ping':'down'
  c.save()
  c.strokeStyle='#c2cbd8'
  c.setLineDash([5,4])
  c.beginPath()
  alt.forEach((v,i)=>c.lineTo(x(i),y(v[key])))
  c.stroke()
  c.restore()
 }
 for(let key of ping?['ping']:['down','up']){
  const color=key==='up'?'#ba9bff':'#82beff'
  c.beginPath();c.moveTo(l,y(samples[0][key]))
  for(let i=1;i<=60;i++){let mid=x(i-.5);c.bezierCurveTo(mid,y(samples[i-1][key]),mid,y(samples[i][key]),x(i),y(samples[i][key]))}
  c.lineWidth=2;c.strokeStyle=color;c.stroke();c.lineTo(r,base);c.lineTo(l,base)
  const g=c.createLinearGradient(0,10,0,base);g.addColorStop(0,color+'66');g.addColorStop(1,color+'04');c.fillStyle=g;c.fill()
 }
 c.lineWidth=1;line(x(t),1,x(t),base,'#82beff')
 c.fillStyle='#82beff';c.fillRect(x(t)-4,0,8,7);c.beginPath();c.arc(x(t),y(d[ping?'ping':'down']),4,0,Math.PI*2);c.fill();c.strokeStyle='white';c.stroke()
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
  screenImage.src=button.dataset.img+'.png?v=pinglo260'
  screenImage.alt=button.textContent+' · демо Pinglo'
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
$('modal').onclick=event=>{if(event.target===$('modal'))$('modal').close()}

const comparisonHint='Пунктир показывает второй сценарий. Перетащи маркер для сравнения в одну и ту же секунду.'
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
$('launch').onclick=()=>{
 if(!timer){range.value=28;$('play').click();render()}
}

// Each cross blooms quickly and settles independently after the pointer passes.
const hero=$('grid').parentElement
let field,cellsXY=[],paint=0,lastTick=0,inside=false,shown=true
let x=0,y=0,aimX=0,aimY=0
function scheduleTicks(){
 if(!paint&&shown&&!document.hidden)paint=requestAnimationFrame(drawTicks)
}
function layoutTicks(){
 field=canvas('grid')
 const {w,h}=field,step=w<650?32:47
 cellsXY=[]
 for(let a=w/2%step;a<w;a+=step){
  for(let b=step/2;b<h;b+=step){
   const side=Math.abs(a-w/2)/(w*.5)
   cellsXY.push({a,b,k:0,alpha:.035+.23*side*side})
  }
 }
 scheduleTicks()
}
function drawTicks(now){
 paint=0
 if(!field)return
 const dt=lastTick?Math.min(50,now-lastTick):16
 lastTick=now
 const {ctx,w,h}=field
 const ease=1-Math.exp(-dt/58)
 x+=(aimX-x)*ease
 y+=(aimY-y)*ease
 const radius=w<650?100:195
 let active=false
 ctx.clearRect(0,0,w,h)
 for(const point of cellsXY){
  const {a,b}=point
  const d=((a-x)**2+(b-y)**2)/(radius*radius)
  const target=inside&&!reduced.matches?Math.max(0,1-d)**3:0
  const diff=target-point.k
  if(Math.abs(diff)>.002){
   point.k+=diff*(1-Math.exp(-dt/(diff>0?65:265)))
   active=true
  }else point.k=target
  const k=point.k,angle=k*Math.PI*.42,r=2.65+2.35*k
  const u=Math.cos(angle)*r,v=Math.sin(angle)*r
  ctx.globalAlpha=Math.min(.92,point.alpha+.7*k)
  ctx.strokeStyle='rgb('+Math.round(160-37*k)+','+Math.round(172+25*k)+','+Math.round(199+56*k)+')'
  ctx.lineWidth=1+.55*k
  ctx.beginPath()
  ctx.moveTo(a-u,b-v);ctx.lineTo(a+u,b+v)
  ctx.moveTo(a+v,b-u);ctx.lineTo(a-v,b+u)
  ctx.stroke()
 }
 if(active||inside&&(Math.abs(aimX-x)+Math.abs(aimY-y)>.2))scheduleTicks()
 else lastTick=0
}
function follow(e){
 if(reduced.matches)return
 const box=hero.getBoundingClientRect()
 aimX=e.clientX-box.left;aimY=e.clientY-box.top
 if(!inside){x=aimX;y=aimY}
 inside=true
 scheduleTicks()
}
function releaseTicks(){inside=false;scheduleTicks()}
hero.onpointermove=follow
hero.onpointerdown=follow
hero.onpointerup=e=>{if(e.pointerType!=='mouse')releaseTicks()}
hero.onpointerleave=hero.onpointercancel=releaseTicks
new ResizeObserver(layoutTicks).observe(hero)
new IntersectionObserver(([entry])=>{shown=entry.isIntersecting;if(shown)scheduleTicks();else inside=false}).observe(hero)
reduced.addEventListener('change',layoutTicks)
document.addEventListener('visibilitychange',releaseTicks)

if(location.protocol==='file:'){
 for(const link of document.querySelectorAll('a[href*="/releases/download/"]')){
  link.href='../dist/'+link.href.split('/').pop()
 }
}
