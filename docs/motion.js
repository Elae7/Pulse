// Decorative motion stays local and sleeps whenever the hero is out of view.
;(()=>{
 const field=document.getElementById('grid')
 const stage=field?.closest('.stage')
 const toggle=document.getElementById('motionToggle')
 const reduced=matchMedia('(prefers-reduced-motion: reduce)')
 const preferenceKey='pinglo.decorative-motion'
 let enabled=true
 try{enabled=localStorage.getItem(preferenceKey)!=='off'}catch{}

 let context=field?.getContext('2d'),width=0,height=0,points=[]
 let shown=false,frame=0,lastPaint=0,lastStep=0,nextWave=0
 let initialWave=true,waves=[]
 let pointerInside=false,pointerX=0,pointerY=0,targetX=0,targetY=0
 const active=()=>enabled&&!reduced.matches
 const visible=()=>shown&&!document.hidden
 const running=()=>active()&&visible()

 function updateButton(){
  if(!toggle)return
  toggle.setAttribute('aria-pressed',String(enabled))
  toggle.textContent=enabled?'Анимация включена':'Анимация выключена'
  toggle.setAttribute('aria-label',(enabled?'Выключить':'Включить')+' декоративную анимацию')
  toggle.title=reduced.matches?'Системная настройка уменьшения движения остаётся включённой.':'Движение логотипа и фоновой сетки'
 }
 function stop(){
  cancelAnimationFrame(frame);frame=0
  clearTimeout(nextWave);nextWave=0
  lastPaint=lastStep=0
 }
 function requestPaint(){
  if(!frame&&context&&running())frame=requestAnimationFrame(paint)
 }
 function queueWave(){
  clearTimeout(nextWave);nextWave=0
  if(!running())return
  nextWave=setTimeout(()=>{
   nextWave=0
   if(!running())return
   waves.push({kind:'sweep',start:performance.now(),duration:(width+height*.18+160)/.54+450})
   requestPaint();queueWave()
  },10500)
 }
 function resetPoints(){
  waves=[];pointerInside=false
  for(const point of points)point.strength=0
 }
 function sync(){
  document.body.classList.add('motion-ready')
  document.body.classList.toggle('motion-paused',!enabled)
  document.body.classList.toggle('motion-reduced',reduced.matches)
  document.body.classList.toggle('motion-dormant',document.hidden)
  updateButton();stop()
  if(!running()){
   resetPoints();drawStatic();return
  }
  if(initialWave&&width&&height){
   initialWave=false
   waves.push({kind:'sweep',start:performance.now()+180,duration:(width+height*.18+160)/.54+450})
  }
  requestPaint();queueWave()
 }
 function resize(){
  if(!field||!context)return
  const box=field.getBoundingClientRect()
  const nextWidth=Math.round(box.width),nextHeight=Math.round(box.height)
  if(nextWidth===width&&nextHeight===height)return
  width=nextWidth;height=nextHeight
  const ratio=Math.min(window.devicePixelRatio||1,2)
  field.width=Math.max(1,Math.round(width*ratio))
  field.height=Math.max(1,Math.round(height*ratio))
  context.setTransform(ratio,0,0,ratio,0,0)
  points=[]
  const step=width<600?34:46
  for(let x=(width%step)/2;x<width;x+=step){
   for(let y=22;y<height;y+=step){
    const side=Math.abs(x-width/2)/Math.max(width/2,1)
    points.push({x,y,strength:0,alpha:.12+.15*side})
   }
  }
  drawStatic();requestPaint()
 }
 function cross(point,strength,wave){
  const radius=2.35*(1+1.8*strength)
  const angle=strength*.63+wave*.3
  const dx=Math.cos(angle)*radius,dy=Math.sin(angle)*radius
  const lilac=Math.min(1,wave*.8)
  const red=Math.round(103+strength*(43+50*lilac))
  const green=Math.round(133+strength*(76-45*lilac))
  const blue=Math.round(176+strength*79)
  context.globalAlpha=Math.min(.94,point.alpha+strength*.67)
  context.strokeStyle='rgb('+red+','+green+','+blue+')'
  context.lineWidth=1+strength*.65
  context.beginPath()
  context.moveTo(point.x-dx,point.y-dy);context.lineTo(point.x+dx,point.y+dy)
  context.moveTo(point.x+dy,point.y-dx);context.lineTo(point.x-dy,point.y+dx)
  context.stroke()
 }
 function drawStatic(){
  if(!context||!width||!height)return
  context.clearRect(0,0,width,height)
  for(const point of points)cross(point,0,0)
  context.globalAlpha=1
 }
 function paint(now){
  frame=0
  if(!running())return
  // Event-driven while settled; at most 30 fps while a wave or pointer is moving.
  if(lastPaint&&now-lastPaint<32){requestPaint();return}
  lastPaint=now
  const elapsed=lastStep?Math.min(64,now-lastStep):33
  lastStep=now
  const follow=1-Math.exp(-elapsed/78)
  pointerX+=(targetX-pointerX)*follow
  pointerY+=(targetY-pointerY)*follow
  let unsettled=pointerInside&&(Math.abs(targetX-pointerX)+Math.abs(targetY-pointerY)>.12)
  waves=waves.filter(wave=>now-wave.start<wave.duration)
  context.clearRect(0,0,width,height)
  const radius=width<600?118:185
  for(const point of points){
   const distanceSquared=(point.x-pointerX)**2+(point.y-pointerY)**2
   const proximity=pointerInside?Math.max(0,1-distanceSquared/(radius*radius))**2:0
   let crest=0
   for(const wave of waves){
    const age=now-wave.start
    if(age<0)continue
    if(wave.kind==='sweep'){
     const distance=point.x+point.y*.18+75-age*.54
     crest=Math.max(crest,Math.exp(-distance*distance/(2*68*68))*.87)
    }else{
     const distance=Math.hypot(point.x-wave.x,point.y-wave.y)-age*.52
     const fade=Math.max(0,1-age/wave.duration)
     crest=Math.max(crest,Math.exp(-distance*distance/(2*43*43))*fade)
    }
   }
   const target=Math.max(proximity,crest)
   const difference=target-point.strength
   if(Math.abs(difference)>.0015){
    point.strength+=difference*(1-Math.exp(-elapsed/(difference>0?65:180)))
    unsettled=true
   }else point.strength=target
   cross(point,point.strength,crest)
  }
  context.globalAlpha=1
  if(unsettled||waves.length)requestPaint()
  else lastStep=lastPaint=0
 }
 function followPointer(event){
  if(!running()||event.pointerType==='touch')return
  const box=field.getBoundingClientRect()
  targetX=event.clientX-box.left;targetY=event.clientY-box.top
  if(!pointerInside){pointerX=targetX;pointerY=targetY}
  pointerInside=true;requestPaint()
 }
 function leavePointer(){pointerInside=false;requestPaint()}
 if(stage&&context){
  stage.addEventListener('pointermove',followPointer,{passive:true})
  stage.addEventListener('pointerleave',leavePointer,{passive:true})
  stage.addEventListener('pointercancel',leavePointer,{passive:true})
  stage.addEventListener('pointerdown',event=>{
   if(!running())return
   const box=field.getBoundingClientRect()
   waves.push({kind:'ring',start:performance.now(),duration:1650,x:event.clientX-box.left,y:event.clientY-box.top})
   if(waves.length>5)waves.shift()
   requestPaint()
  },{passive:true})
  new ResizeObserver(resize).observe(field)
  new IntersectionObserver(([entry])=>{
   const next=entry.isIntersecting
   if(next===shown)return
   shown=next;sync()
  }).observe(stage)
  resize()
 }
 if(toggle)toggle.addEventListener('click',()=>{
  enabled=!enabled
  try{localStorage.setItem(preferenceKey,enabled?'on':'off')}catch{}
  sync()
  document.dispatchEvent(new CustomEvent('pinglo:motionchange',{detail:{enabled:active()}}))
 })
 reduced.addEventListener('change',sync)
 document.addEventListener('visibilitychange',sync)
 sync()
})()
