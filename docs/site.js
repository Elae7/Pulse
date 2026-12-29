const $=id=>document.getElementById(id)
const range=$('pos')
let ping=true,timer
function canvas(id){
 const node=$(id),w=node.clientWidth,h=node.clientHeight,r=Math.min(devicePixelRatio,2)
 node.width=w*r;node.height=h*r
 const ctx=node.getContext('2d');ctx.scale(r,r)
 return {ctx,w,h}
}
function lights(){
 const {ctx:c,w,h}=canvas('aurora')
 let seed=127
 const rnd=()=>((seed=seed*16807%2147483647)/2147483647)
 function glow(x,y,a,b,color){
  c.save();c.translate(x*w,y*h);c.scale(w*a,h*b)
  const g=c.createRadialGradient(0,0,0,0,0,1)
  g.addColorStop(0,color);g.addColorStop(1,'transparent')
  c.fillStyle=g;c.fillRect(-1,-1,2,2);c.restore()
 }
 c.globalCompositeOperation='lighter'
 glow(.5,.4,.7,.64,'#152449')
 glow(.1,.47,.29,.45,'#0e4367')
 glow(.94,.5,.31,.4,'#352070')
 for(let j=0;j<175;j++){
  const t=j/174
  c.beginPath();c.moveTo(-2,h*(.18+t*.35))
  c.bezierCurveTo(w*.18,h*(.65-t*.51),w*.24,h*(.55+t*.3),w*.51,h*(.6+t*.22))
  c.bezierCurveTo(w*.72,h*(.82-t*.17),w*.82,h*(.02+t*.6),w*1.04,h*(.48-t*.3))
  const g=c.createLinearGradient(0,0,w,0)
  ;['#35eaea','#5d9bff','#4448db00','#633efa00','#9953fc','#58bdff'].forEach((col,i)=>g.addColorStop([0,.17,.37,.63,.85,1][i],col))
  c.strokeStyle=g;c.lineWidth=.85+2.5*t
  c.globalAlpha=.022+.092*(1-t)**3+.13*t**12
  c.stroke()
 }
 c.globalAlpha=1
 glow(.12,.37,.15,.13,'#2464a7')
 glow(.88,.36,.15,.16,'#55279a')
 for(let i=0;i<190;i++){
  const x=rnd(),y=rnd()*.8;if(Math.abs(x-.5)<.2)continue
  c.fillStyle='rgba(200,231,255,'+(.15+rnd()*.5)+')'
  c.beginPath();c.arc(x*w,y*h,.3+rnd()*.94,0,Math.PI*2);c.fill()
 }
 c.globalCompositeOperation='source-over'
 const g=c.createLinearGradient(0,h*.53,0,h);g.addColorStop(0,'transparent');g.addColorStop(1,'#070a12')
 c.fillStyle=g;c.fillRect(0,0,w,h)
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
 $('caption').textContent=ping?'ДО ШЛЮЗА':'ЗАГРУЗКА'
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
 c.fillStyle='#91e4ff';c.fillRect(x(t)-4,0,8,7);c.beginPath();c.arc(x(t),y(d[ping?'ping':'down']),4,0,Math.PI*2);c.fill();c.strokeStyle='white';c.stroke()
}
function pause(){clearInterval(timer);timer=null;$('play').textContent='▶'}
function step(n){range.value=Math.max(0,Math.min(60,+range.value+n));render()}
$('play').onclick=()=>{
 if(timer)return pause()
 if(+range.value===60)step(-60)
 $('play').textContent='Ⅱ';timer=setInterval(()=>{step(1);if(+range.value===60)pause()},325)
}
$('prev').onclick=()=>{pause();step(-1)}
$('next').onclick=()=>{pause();step(1)}
for(const id of ['ping','traffic'])$(id).onclick=()=>{ping=id==='ping';$('ping').setAttribute('aria-pressed',ping);$('traffic').setAttribute('aria-pressed',!ping);render()}
range.oninput=()=>{pause();render()}
window.addEventListener('resize',()=>{lights();render()})
lights();render()
document.querySelectorAll('[data-img]').forEach(button=>button.onclick=()=>{
 document.querySelector('[data-img][aria-pressed="true"]').setAttribute('aria-pressed','false')
 button.setAttribute('aria-pressed','true')
 $('screen').src=button.dataset.img+'.png'
 $('screen').alt=button.firstChild.textContent+' · демонстрационные данные'
})
if(location.hash==='#check')$('check').open=true
