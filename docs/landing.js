const byId=id=>document.getElementById(id)
const root=document.documentElement
const steps=[...document.querySelectorAll('.steps button')]
const shot=byId('shot'),play=byId('play'),theme=byId('theme')
const dialog=document.querySelector('dialog')
const frames=[
 ['dark','Пинг, Wi-Fi и трафик в главном окне'],
 ['lab','Выбираем карточку сбоя в 15:39:52'],
 ['incident','Пик 245 мс · Wi-Fi 44 % · Сбой длился 8 секунд'],
 ['week','Смотрим, в какие часы росла задержка за неделю']
]
let index=0,timer=null
function draw(i){
 index=i
 const dark=root.dataset.theme==='dark'
 theme.textContent=dark?'☾':'☼'
 theme.setAttribute('aria-label',dark?'Включить светлую тему':'Включить тёмную тему')
 shot.src=(i===0&&!dark?'light':frames[i][0])+'.png?v=264'
 shot.alt=frames[i][1]
 byId('caption').textContent='Пример · '+shot.alt
 steps.forEach((s,j)=>s.setAttribute('aria-pressed',String(i===j)))
 if(!matchMedia('(prefers-reduced-motion: reduce)').matches)shot.animate([{opacity:.55},{opacity:1}],{duration:280})
}
function stop(){
 clearInterval(timer);timer=null
 play.textContent='▶';play.setAttribute('aria-label','Запустить показ')
}
steps.forEach((s,i)=>s.onclick=()=>{stop();draw(i)})
play.onclick=()=>{
 if(timer)return stop()
 draw((index+1)%frames.length)
 play.textContent='Ⅱ';play.setAttribute('aria-label','Приостановить показ')
 timer=setInterval(()=>draw((index+1)%frames.length),4200)
}
document.addEventListener('visibilitychange',()=>{if(document.hidden)stop()})
theme.onclick=()=>{
 root.dataset.theme=root.dataset.theme==='dark'?'light':'dark'
 try{localStorage.setItem('pinglo-theme',root.dataset.theme)}catch{}
 draw(index)
}
byId('show').onclick=()=>{
 stop()
 const img=dialog.querySelector('img')
 img.src=shot.src;img.alt=shot.alt;dialog.showModal()
}
dialog.onclick=()=>dialog.close()
draw(0)
