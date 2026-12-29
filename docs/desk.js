// Local demo shortcuts. No question is sent over the network.
;(()=>{
 const prompts=[...document.querySelectorAll('#prompts button')]
 const field=$('query')
 const peak=laggy.reduce((a,b,i)=>b.ping>laggy[a].ping?i:a,0)
 const stamp='19:41:'+String(peak).padStart(2,'0')
 function ask(question){
  pause()
  const q=question.trim().toLowerCase()
  let mode=-1,answer
  if(/без сб|норм|стабил|лучше|сравн|после/.test(q)){
   mode=1
   answer='В ту же секунду пинг до роутера был бы '+smooth[peak].ping+' мс вместо '+laggy[peak].ping+' мс. Пунктиром показан сбой.'
  }else if(/скач|траф|загр|скорост|отдач|мбит/.test(q)){
   mode=2
   answer='В момент скачка ПК принимал '+fmt(laggy[peak].down)+' Мбит/с. Это текущий трафик компьютера, а не предел тарифа.'
  }else if(/лаг|пинг|тормоз|сбо|пик|плох|вай|wi.?fi|интернет|задерж|почему/.test(q)){
   mode=0
   answer='В '+stamp+' пинг до роутера вырос до '+laggy[peak].ping+' мс. Сигнал Wi-Fi упал до '+laggy[peak].wifi+'%. Проверь связь поближе к роутеру.'
  }else if(/порт|устройств|сосед/.test(q)){
   answer='В приложении открой Pro β → Порты ПК. Сними список до и после запуска программы. Изменения появятся со знаками + и −.'
  }else if(/цен|плат|стоит|тариф|pro/.test(q)){
   answer='В этой версии Pro β доступна бесплатно. Списаний нет.'
  }else{
   answer='Я разбираю пример на графике. Спроси про пинг, трафик или сравнение со стабильной сетью.'
  }
  if(mode!==-1){
   scenario(mode===1)
   $(mode===2?'traffic':'ping').click()
   if(compare!==(mode===1))$('compare').click()
   range.value=peak
   render()
  }
  prompts.forEach((b,i)=>b.setAttribute('aria-pressed',mode===i))
  $('answer').textContent=answer
  if(!reduced.matches)$('answer').animate([{opacity:.3,transform:'translateY(3px)'},{opacity:1,transform:'translateY(0)'}],{duration:220})
  field.value=''
 }
 prompts.forEach(b=>b.onclick=()=>ask(b.textContent))
 $('ask').onsubmit=e=>{e.preventDefault();ask(field.value)}
 // Publish only a verified public collection URL. It never grants any feature.
 const collection=''
 if(/^https:\/\/yoomoney\.ru\//.test(collection)){
  $('tip').href=collection
  $('support').hidden=false
 }
})()