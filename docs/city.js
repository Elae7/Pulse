// Procedural cityscape. Draw once per theme or viewport change.
function drawCity(){
 const {ctx:c,w,h}=canvas('aurora')
 const night=document.body.classList.contains('night'), mobile=w<680
 let seed=501
 const rand=()=>((seed=seed*16807%2147483647)/2147483647)
 function rect(x,y,width,height,color){
  c.fillStyle=color;c.fillRect(x,y,width,height)
 }
 function line(x,y,endX,endY,color,width=1){
  c.beginPath();c.moveTo(x,y);c.lineTo(endX,endY)
  c.strokeStyle=color;c.lineWidth=width;c.stroke()
 }
 const sky=c.createLinearGradient(0,0,0,h)
 const colors=night?['#060a21','#15265b','#515cc1','#77e2fe']:['#101133','#423686','#d05a99','#ffae79']
 ;[0,.34,.65,.82].forEach((stop,i)=>sky.addColorStop(stop,colors[i]))
 rect(0,0,w,h,sky)
 for(let i=0;i<165;i++){
  const r=rand()*1.7
  rect(rand()*w,rand()*h*.58,r,r,'#ffffff95')
 }
 const x=w*(mobile?.14:.155),y=h*(mobile?.63:.45),radius=Math.min(w*.085,h*.192)
 const glow=c.createRadialGradient(x,y,0,x,y,3.3*radius)
 glow.addColorStop(0,night?'#b8e4ff99':'#ffb16abc')
 glow.addColorStop(1,'transparent')
 rect(0,0,w,h,glow)
 c.save()
 c.beginPath();c.arc(x,y,radius,0,Math.PI*2);c.clip()
 const sun=c.createLinearGradient(0,y-radius,0,y+radius)
 sun.addColorStop(0,night?'#fff':'#fff4bf');sun.addColorStop(1,night?'#93daff':'#ff688b')
 for(let j=0;j<2*radius;j+=7)rect(x-radius,y-radius+j,2*radius,Math.min(7,10-j/radius*3),sun)
 c.restore()
 for(let j=0;j<44;j++){
  const left=rand()*w,top=h*(.36+rand()*.36)
  rect(left,top,rand()*w*.125,rand()*2.5,'#ffecff28')
 }
 const shade=c.createRadialGradient(w/2,h*.45,0,w/2,h*.45,w*(mobile?.52:.355))
 shade.addColorStop(0,'#100d32ee');shade.addColorStop(.64,'#14103388');shade.addColorStop(1,'transparent')
 rect(0,0,w,h,shade)
 const horizon=h*.87
 function blocks(level){
  const tone=['#453464','#241d49','#100f2a','#080a1b'][level]
  let a=-3
  while(a<w){
   const side=Math.abs(a/w-.5)*2
   const width=(14+rand()*39)*(mobile?.48:1)
   const height=(.08+rand()*.13+side**3*rand()*.25)*(mobile?.59:1)
   const b=horizon-h*height+level*h*.039
   rect(a,b,width,h,tone)
   rect(a+width*.21,b-6,width*.37,7,tone)
   if(rand()>.5){
    const len=rand()*30
    line(a+5,b,a+5,b-len,tone)
    rect(a+4,b-len,2,2,'#ff8baf')
   }
   for(let r=b+7;r<h;r+=8)for(let k=a+4;k<a+width-4;k+=6){
    if(rand()>.59)rect(k,r,3,rand()*3+1,['#746bb5','#ff97bd','#72cef0','#ffdbb0'][Math.floor(rand()*4)])
   }
   if(level===2&&width>31&&rand()>.42)rect(a+1,b+3,2,39,night?'#66eaff':'#ff739b')
   a+=width+rand()*4
  }
 }
 blocks(0)
 // Lattice tower with two illuminated observation decks.
 c.save();c.translate(w*.86,horizon);const scale=mobile?.51:Math.min(1.25,h/500);c.scale(scale,scale)
 const neon=night?'#75e4ff':'#ff907a'
 function towerWidth(j){return 2+41*Math.pow(j/12,3)}
 for(let j=0;j<12;j++){
  const a=towerWidth(j),b=towerWidth(j+1),top=-270+19*j
  for(const sign of [-1,1]){
   line(sign*a,top,sign*b,top+19,'#35172f',5)
   line(sign*a,top,sign*b,top+19,neon,2)
   line(-sign*a,top,sign*b,top+19,neon,1.4)
  }
  line(-a,top,a,top,neon,2)
 }
 for(let [top,width] of [[-232,18],[-139,38]]){
  rect(-width/2,top,width,12,'#20152b')
  rect(-width/2,top+3,width,4,'#ffe7bb')
 }
 line(0,-267,0,-331,neon,3);rect(-2,-332,4,4,'white')
 c.restore()
 blocks(1);blocks(2);blocks(3)
 for(let sign of [1,-1]){
  c.save();if(sign<0){c.translate(w,0);c.scale(-1,1)}
  const pole=w*.044,top=h*(mobile?.59:sign===1?.26:.34)
  const ink='#0b0b20'
  rect(pole,top,6,h,ink)
  for(let j=0;j<3;j++){
   const k=top+10+15*j
   rect(pole-19,k,43,3,ink)
   for(let a of [-14,12]){
    rect(pole+a,k-5,4,6,ink)
    c.beginPath();c.moveTo(-2,k-24+j*7);c.lineTo(pole+a+2,k-3)
    c.quadraticCurveTo(w*.14,k+h*.32,w*.34,h*(.78+j*.027))
    c.lineWidth=j===1?1.6:.8;c.strokeStyle=ink;c.stroke()
   }
  }
  c.restore()
 }
 const fade=c.createLinearGradient(0,.71*h,0,h)
 fade.addColorStop(0,'transparent');fade.addColorStop(1,'#090917')
 rect(0,0,w,h,fade)
}