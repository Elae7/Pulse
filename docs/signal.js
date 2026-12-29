// The pulse is an illustration of round-trip time, deliberately slowed for display.
;(()=>{
 const stage=document.querySelector('.stage')
 const canvas=document.getElementById('ribbon')
 const ctx=canvas.getContext('2d')
 const motion=matchMedia('(prefers-reduced-motion: reduce)')
 const palettes=[['#2dffc2','#43cfff','#aa83ff'],['#27e78f','#54f6cb','#78fcea'],['#8674ff','#c896ff','#ff67aa']]
 const buttons=stage.querySelectorAll('.modes button')
 let w,h,edge,half,gap,ink,theme=0
 let raf=0,last=0,phase=.23,clock=0,depth=.9,visible=false
 let pointer=.5,target=.5
 const pi=Math.PI
 function resize(){
  w=stage.clientWidth
  h=stage.clientHeight
  const dpr=Math.min(devicePixelRatio,2)
  canvas.width=Math.round(w*dpr)
  canvas.height=Math.round(h*dpr)
  ctx.setTransform(dpr,0,0,dpr,0,0)
  edge=stage.querySelector('.pc').offsetLeft
  half=w/2-edge
  gap=Math.min(.76,(stage.querySelector('h1').offsetWidth/2+12)/half)
  ink=ctx.createLinearGradient(edge,0,w-edge,0)
  palettes[theme].forEach((color,i)=>ink.addColorStop(i/2,color))
  schedule()
 }
 function schedule(){
  if(!raf&&visible&&!document.hidden)raf=requestAnimationFrame(draw)
 }
 function draw(now){
  raf=0
  const dt=last?Math.min(.05,(now-last)/1000):0
  last=now
  const value=Math.min(1,Number(stage.dataset.ping||0)/245)
  const mix=motion.matches?1:1-Math.exp(-dt*8)
  depth+=(value-depth)*mix
  pointer+=(target-pointer)*mix
  if(!motion.matches){
   clock+=dt
   phase=(phase+dt/(1.55+depth*2.7))%1
  }
  ctx.clearRect(0,0,w,h)
  const mid=h/2
  const amp=h*(.12+depth*.28)
  const steps=Math.max(36,Math.round(half/6))
  const color=palettes[theme]
  function point(u,k){
   const f=Math.min(1,(1-Math.abs(2*u-1))/(1-gap))
   if(f>=1)return mid
   const wave=(u<.5?1:-1)*f
   const angle=wave*5.7-clock*1.52+k*1.38+pointer*2
   return mid+amp*Math.sin(pi*f)*(.75*Math.sin(angle)+.23*Math.sin(2*angle+clock*1.5))
  }
  ctx.strokeStyle=ink
  ctx.lineJoin='round'
  ctx.globalCompositeOperation='lighter'
  for(let n=-8;n<=8;n++){
   const k=n/8
   ctx.beginPath()
   for(let i=0;i<=steps;i++){
    const u=i/steps
    ctx.lineTo(edge+2*half*u,point(u,k))
   }
   if(!n){
    for(const width of [22,11,5]){
     ctx.globalAlpha=.046
     ctx.lineWidth=width
     ctx.stroke()
    }
   }
   ctx.lineWidth=n?.85:1.75
   ctx.globalAlpha=n?.32-.2*Math.abs(k):.9
   ctx.stroke()
  }
  const pos=phase<.5?2*phase:2-2*phase
  const x=edge+pos*2*half,y=point(pos,0)
  ctx.globalAlpha=1
  const glow=ctx.createRadialGradient(x,y,0,x,y,21)
  glow.addColorStop(0,'white')
  glow.addColorStop(.15,color[phase<.5?0:2])
  glow.addColorStop(1,color[phase<.5?0:2]+'00')
  ctx.fillStyle=glow
  ctx.fillRect(x-21,y-21,42,42)
  ctx.globalCompositeOperation='destination-out'
  const fade=ctx.createLinearGradient(0,0,w,0)
  const margin=gap*half
  const feather=Math.min(75,(half-margin)*.42)
  const left=(w/2-margin)/w
  fade.addColorStop(left-feather/w,'transparent')
  fade.addColorStop(left,'black')
  fade.addColorStop(1-left,'black')
  fade.addColorStop(1-left+feather/w,'transparent')
  ctx.fillStyle=fade
  ctx.fillRect(0,0,w,h)
  ctx.globalCompositeOperation='source-over'
  if(!motion.matches)schedule()
 }
 buttons.forEach((b,i)=>b.onclick=()=>{
  theme=i
  buttons.forEach(el=>el.setAttribute('aria-pressed',el===b))
  resize()
 })
 stage.onpointermove=e=>{
  if(motion.matches||e.pointerType!=='mouse')return
  target=(e.clientX-stage.getBoundingClientRect().left)/w
 }
 stage.onpointerleave=()=>{target=.5}
 new ResizeObserver(resize).observe(stage)
 new IntersectionObserver(([entry])=>{visible=entry.isIntersecting;last=0;schedule()}).observe(stage)
 new MutationObserver(schedule).observe(stage,{attributes:true,attributeFilter:['data-ping']})
 document.addEventListener('visibilitychange',()=>{last=0;schedule()})
 motion.addEventListener('change',schedule)
 resize()
})()
