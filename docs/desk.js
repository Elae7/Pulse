// Local demo shortcuts. No question is sent over the network.
;(()=>{
 const prompts=[...document.querySelectorAll('#prompts button')]
 const field=$('query')
 const example=lagIncidents[0]
 const peak=example.peak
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
  }else if(/лаг|пинг|тормоз|сбо|пик|плох|вай|wi.?fi|интернет|задерж|почему|длил|карточ|начал/.test(q)){
   mode=0
   answer='Сбой начался в '+time(example.start)+' и длился '+example.duration+' с. Пинг вырос до '+laggy[peak].ping+' мс, а самый слабый сигнал Wi-Fi был '+example.minWifi+' %. На графике открыт нужный участок.'
  }else if(/контроль|подключ|шлюз|dns|днс/.test(q)){
   answer='Открой Инструменты → Подключение. Нажми «Сохранить состояние», затем «Сравнить», чтобы увидеть изменения подключения.'
  }else if(/smartscreen|антивирус|подпис|предупрежд|издател/.test(q)){
   answer='У Pinglo пока нет цифровой подписи. Windows может предупредить о незнакомом файле. Если сомневаешься в источнике файла, оставь его закрытым.'
  }else if(/порт|устройств|сосед/.test(q)){
   answer='В приложении открой Инструменты → Порты ПК. Сними список до и после запуска программы. Изменения появятся со знаками + и −.'
  }else if(/цен|плат|стоит|тариф|pro/.test(q)){
   answer='Все инструменты доступны бесплатно.'
  }else{
   answer='Я разбираю пример на графике. Спроси про пинг, трафик или сравнение со стабильной сетью.'
  }
  if(mode!==-1){
   scenario(mode===1)
   $(mode===2?'traffic':'ping').click()
   if(compare!==(mode===1))$('compare').click()
   if(mode===0)selectIncident(example)
   else{
    range.value=peak
    render()
   }
  }
  prompts.forEach((b,i)=>b.setAttribute('aria-pressed',mode===i))
  $('answer').textContent=answer
  if(!reduced.matches&&!document.body.classList.contains('motion-paused'))$('answer').animate([{opacity:.3,transform:'translateY(3px)'},{opacity:1,transform:'translateY(0)'}],{duration:220})
  field.value=''
 }
 prompts.forEach(b=>b.onclick=()=>ask(b.textContent))
 $('ask').onsubmit=e=>{e.preventDefault();ask(field.value)}
 const project='https://elae7.github.io/Pulse/'
 $('feedback').href+='&body='+encodeURIComponent('Что я хотел проверить?\n\nЧто получилось?\n\nЧто стоит изменить?\n\nНе прикладывайте IP, MAC, список портов или личные данные.')
 $('share').onclick=async()=>{
  const text=$('shareInfo')
  const fallback=$('shareURL')
  fallback.hidden=true
  if(navigator.share){
   try{
    await navigator.share({title:'Pinglo',text:'Монитор сети для Windows',url:project})
    return
   }catch(error){if(error.name==='AbortError')return}
  }
  try{
   await navigator.clipboard.writeText(project)
   text.textContent='Ссылка на проект скопирована.'
  }catch{
   fallback.hidden=false
   fallback.value=project
   fallback.select()
   text.textContent='Скопируй ссылку на проект.'
  }
 }
 // Publish only a verified public collection URL. It never grants any feature.
 const collection=''
 if(/^https:\/\/yoomoney\.ru\//.test(collection)){
  $('tip').href=collection
  $('tip').hidden=false
 }
})()
