const el=id=>document.getElementById(id)
const canvas=document.querySelector('canvas'), ctx=canvas.getContext('2d')
const range=el('pos')
function delay(t){
  return Math.round(11+3*Math.sin(t*.85)+2*Math.cos(t*2.7)+233*Math.exp(-((t-38)**2)/11)+66*Math.exp(-((t-15)**2)/13)+36*Math.exp(-((t-51)**2)/4))
}
function render(){
  const ratio=Math.min(2,window.devicePixelRatio||1)
  const w=canvas.clientWidth,h=canvas.clientHeight
  canvas.width=w*ratio;canvas.height=h*ratio;ctx.scale(ratio,ratio)
  const t=+range.value,ms=delay(t)
  el('val').textContent=ms
  el('time').textContent=t===60?'СЕЙЧАС':'−'+(60-t)+' СЕК'
  el('state').textContent=ms>100?'Скачок задержки':ms>40?'Выше обычного':'Ровный сигнал'
  el('state').style.color=ms>40?'#ff825f':'#c6ebae'
  range.setAttribute('aria-valuetext',el('time').textContent+', '+ms+' мс')
  function point(x,z){
    const value=delay(x)*(.53+.47*Math.cos((z-.47)*4)**2)
    return [w*(.18+.79*x/60-.15*z),h*(.58+.365*z-.0021*value+.025*Math.sin(x*.48+z*8)+.012*Math.cos(x*1.07-z*7))]
  }
  ctx.lineWidth=1;ctx.strokeStyle='#ffffff0b'
  for(let i=0;i<20;i++){ctx.beginPath();ctx.moveTo(i*w/16,0);ctx.lineTo(i*w/16-w*.15,h);ctx.stroke()}
  for(let j=0;j<=42;j++){
    const z=j/42;ctx.beginPath()
    for(let i=0;i<=300;i++){let p=point(i/5,z);ctx.lineTo(...p)}
    ctx.lineTo(point(60,z)[0],h);ctx.lineTo(point(0,z)[0],h);ctx.closePath()
    ctx.fillStyle='#171817';ctx.fill()
    ctx.beginPath()
    for(let i=0;i<=300;i++)ctx.lineTo(...point(i/5,z))
    ctx.strokeStyle=j===20?'#ff5a2c':'rgba(237,241,226,'+(.34+.47*Math.sin(z*3))+')'
    ctx.lineWidth=j===20?2.3:1;ctx.stroke()
  }
  let p=point(t,20/42)
  ctx.strokeStyle='#ff5a2c';ctx.lineWidth=1.6;ctx.beginPath()
  for(let i=0;i<=42;i++)ctx.lineTo(...point(t,i/42))
  ctx.stroke();ctx.beginPath();ctx.arc(...p,6,0,Math.PI*2);ctx.fillStyle='#ff5026';ctx.fill();ctx.strokeStyle='white';ctx.stroke()
}
range.oninput=render;window.addEventListener('resize',render);render()
document.querySelectorAll('[data-img]').forEach(button=>button.onclick=()=>{
  document.querySelector('[aria-pressed="true"]').setAttribute('aria-pressed','false')
  button.setAttribute('aria-pressed','true')
  el('screen').src=button.dataset.img+'.png'
  el('screen').alt=button.firstChild.textContent+' · демонстрационные данные'
})
el('check').open=location.hash==='#check'
document.querySelector('.verify').onclick=()=>el('check').open=true
