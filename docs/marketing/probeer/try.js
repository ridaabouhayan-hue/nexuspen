(function(){
var root=document.querySelector('.try');if(!root)return;
var cv=root.querySelector('canvas'),g=cv.getContext('2d'),bar=root.querySelector('.bar'),typ=root.querySelector('.typ'),klok=root.querySelector('.klok'),tip=document.querySelector('.trytip');
var mob=matchMedia('(max-width:767px)'),touch=matchMedia('(pointer:coarse)').matches;
var W=1120,H=630,k=1,img=new Image(),small=null,ready=false;
var KL=['#111111','#2962FF','#FF1F3D','#00C853','#FFD400','#FF7A00','#AA00FF','#FF2D95','#8D5524','#8E8E93','#FFFFFF','#00B8FF','#00BFA5','#1B5E20','#0D2C6C','#8E1B3A'];
var DIK=[3,6,11,18];
var S={tool:touch?'muis':'pen',shape:'rechthoek',stamp:'nummer',next:1,hid:false,board:0,lines:2};
var kleur={markeer:4},dik={markeer:2,laser:1},cur=2,pen=1;
var lagen=[[],[]],oud=[[],[]],lasers=[],nu=null,p=null,over=false,wacht=false;
var PRO={laser:1,tekst:1,stempel:1,focus:1,loep:1,pixel:1,bord:1,timer:1};
var UITLEG={muis:'Pick a tool in the toolbar.',pen:'Circle the +18%, or draw an arrow to the chart.',markeer:'Drag over the sentence under the title.',laser:'Drag to point at something. The line fades by itself.',vormen:'Drag to draw the shape.',tekst:touch?'Tap where the text should go, then type.':'Click where the text should go, then type.',gum:'Drag over a drawing to remove it.',stempel:(touch?'Tap':'Click')+' to place a stamp. The numbers count up by themselves.',focus:touch?'Drag over the slide. Everything else goes dark.':'Move over the slide. Everything else goes dark.',loep:(touch?'Drag':'Move')+' over the small print at the bottom.',pixel:'Drag over the phone number to hide it.',weg:'Everything is hidden. '+(touch?'Tap':'Click')+' the logo to bring it back.',bord:'An empty board. The slide and your drawing come back when you close it.',timer:'Pick a time and press start.'};
function L(){return S.board?1:0}
function kl(t){t=t||S.tool;return KL[t in kleur?kleur[t]:cur]}
function dk(t){t=t||S.tool;return DIK[t in dik?dik[t]:pen]*(mob.matches?.7:1)}
function mw(w){return w*3+8}
function q(s){return root.querySelector(s)}
function qa(s){return [].slice.call(root.querySelectorAll(s))}
/* tekenen */
function lijn(c,a){c.beginPath();c.moveTo(a[0].x,a[0].y);if(a.length<3){c.lineTo(a[a.length-1].x+.01,a[a.length-1].y)}else{for(var i=1;i<a.length-1;i++)c.quadraticCurveTo(a[i].x,a[i].y,(a[i].x+a[i+1].x)/2,(a[i].y+a[i+1].y)/2);c.lineTo(a[a.length-1].x,a[a.length-1].y)}}
function rr(c,x,y,w,h,r){r=Math.min(r,w/2,h/2);c.beginPath();c.moveTo(x+r,y);c.arcTo(x+w,y,x+w,y+h,r);c.arcTo(x+w,y+h,x,y+h,r);c.arcTo(x,y+h,x,y,r);c.arcTo(x,y,x+w,y,r);c.closePath()}
function vak(s){return{x:Math.min(s.a.x,s.b.x),y:Math.min(s.a.y,s.b.y),w:Math.abs(s.a.x-s.b.x),h:Math.abs(s.a.y-s.b.y)}}
function ding(c,s,fade){
  c.save();c.lineCap=c.lineJoin='round';c.strokeStyle=c.fillStyle=s.c;c.lineWidth=s.w;
  if(s.t==='pen'){lijn(c,s.p);c.stroke()}
  else if(s.t==='markeer'){var h=mw(s.w),n=Math.max(3,h*.24)/h;c.globalAlpha=110/255;c.scale(n,1);lijn(c,s.p.map(function(q){return{x:q.x/n,y:q.y}}));c.lineWidth=h;c.stroke()}
  else if(s.t==='laser'){lijn(c,s.p);var o=s.w*4+14,b=s.w+3;for(var i=0;i<9;i++){c.globalAlpha=(8+10*i/8)/255*fade;c.lineWidth=o+(b-o)*i/8;c.stroke()}c.globalAlpha=fade;c.lineWidth=s.w+1.5;c.stroke();c.globalAlpha=.92*fade;c.strokeStyle='#fff';c.lineWidth=Math.max(1.2,s.w*.45);c.stroke()}
  else if(s.t==='rechthoek'){var r=vak(s);c.strokeRect(r.x,r.y,r.w,r.h)}
  else if(s.t==='cirkel'){var e=vak(s);c.beginPath();c.ellipse(e.x+e.w/2,e.y+e.h/2,e.w/2,e.h/2,0,0,7);c.stroke()}
  else if(s.t==='lijn'){c.beginPath();c.moveTo(s.a.x,s.a.y);c.lineTo(s.b.x,s.b.y);c.stroke()}
  else if(s.t==='pijl'){var dx=s.b.x-s.a.x,dy=s.b.y-s.a.y,l=Math.hypot(dx,dy);if(l>2){var ux=dx/l,uy=dy/l,hd=Math.min(l,Math.max(14,s.w*4)),hw=hd*.6;c.beginPath();c.moveTo(s.a.x,s.a.y);c.lineTo(s.b.x-ux*hd*.6,s.b.y-uy*hd*.6);c.stroke();var x=s.b.x-ux*hd,y=s.b.y-uy*hd;c.beginPath();c.moveTo(s.b.x,s.b.y);c.lineTo(x-uy*hw,y+ux*hw);c.lineTo(x+uy*hw,y-ux*hw);c.fill()}}
  else if(s.t==='tekst'){c.font=s.f+'px Andika,sans-serif';c.textBaseline='middle';c.strokeStyle=s.r;c.lineWidth=s.f/7.5;var ty=s.y+s.f*.14;c.strokeText(s.s,s.x,ty);c.fillText(s.s,s.x,ty)}
  else if(s.t==='stempel')stempel(c,s);
  else if(s.t==='pixel'){c.imageSmoothingEnabled=false;c.drawImage(s.i,s.x,s.y,s.bw,s.bh)}
  c.restore()}
function stempel(c,s){var d=s.f,x=s.x-d/2,y=s.y-d/2,u=d/24;
  if(s.k==='nummer'){c.fillStyle='#1F1F23';c.beginPath();c.arc(s.x,s.y,d/2,0,7);c.fill();c.strokeStyle='rgba(255,255,255,.8)';c.lineWidth=Math.max(1.5,d/22);c.stroke();c.fillStyle='#fff';c.font='800 '+d*.52+'px Nunito,sans-serif';c.textAlign='center';c.textBaseline='middle';c.fillText(s.n,s.x,s.y+d*.03);return}
  c.translate(x,y);c.scale(u,u);
  if(s.k==='ster'){var t=new Path2D('M12 2l3.1 6.3 6.9 1-5 4.9 1.2 6.8L12 17.8 5.8 21 7 14.2 2 9.3l6.9-1z');c.fillStyle='#FFD400';c.fill(t);c.strokeStyle='rgba(90,60,0,.63)';c.lineWidth=1.4;c.stroke(t);return}
  var m=new Path2D(s.k==='vink'?'M20 6 9 17l-5-5':'M18 6 6 18M6 6l12 12');c.strokeStyle='#fff';c.lineWidth=5.4;c.stroke(m);c.strokeStyle=s.k==='vink'?'#00C853':'#FF1F3D';c.lineWidth=3.4;c.stroke(m)}
function onder(c){
  if(!S.board){if(ready)c.drawImage(img,0,0,W,H);else{c.fillStyle='#FBF9F6';c.fillRect(0,0,W,H)}return}
  var gr=S.board===2;c.fillStyle=gr?'#24453A':'#fff';c.fillRect(0,0,W,H);if(!S.lines)return;
  c.strokeStyle=gr?'rgba(255,255,255,.15)':'rgba(120,160,220,.35)';c.lineWidth=1;c.beginPath();var st=mob.matches?24:32,i;
  for(i=st;i<H;i+=st){if(S.lines===1&&i<96)continue;c.moveTo(0,i);c.lineTo(W,i)}
  if(S.lines===2)for(i=st;i<W;i+=st){c.moveTo(i,0);c.lineTo(i,H)}c.stroke()}
function scene(c){onder(c);if(S.hid)return;var a=lagen[L()],i;for(i=0;i<a.length;i++)if(a[i].t==='pixel')ding(c,a[i]);for(i=0;i<a.length;i++)if(a[i].t!=='pixel')ding(c,a[i]);if(nu&&nu.t!=='pixel')ding(c,nu,1)}
function teken(){
  wacht=false;g.setTransform(k,0,0,k,0,0);g.imageSmoothingQuality='high';scene(g);if(S.hid)return;
  var t=performance.now(),x,m=mob.matches;
  lasers=lasers.filter(function(s){return t-s.at<1500});
  lasers.forEach(function(s){var o=t-s.at;ding(g,s,o<825?1:1-(o-825)/675)});if(lasers.length)vraag();
  if(nu&&nu.t==='pixel'){x=vak(nu);g.fillStyle='rgba(128,128,128,.24)';g.fillRect(x.x,x.y,x.w,x.h);g.setLineDash([8,6]);g.lineWidth=2;g.strokeStyle='#fff';g.strokeRect(x.x,x.y,x.w,x.h);g.setLineDash([]);g.lineWidth=1;g.strokeStyle='rgba(0,0,0,.6)';g.strokeRect(x.x-1.5,x.y-1.5,x.w+3,x.h+3)}
  if(S.tool==='focus'){var f=p||{x:W/2,y:H*.45},r=m?62:120;g.beginPath();g.rect(0,0,W,H);g.moveTo(f.x+r,f.y);g.arc(f.x,f.y,r,0,Math.PI*2,true);g.fillStyle='rgba(0,0,0,.725)';g.fill('evenodd');g.beginPath();g.arc(f.x,f.y,r,0,7);g.strokeStyle='rgba(255,255,255,.35)';g.lineWidth=1.5;g.stroke()}
  if(S.tool==='loep'){var o=p||{x:W*.3,y:H*.55},w=m?230:440,h=m?110:200,z=m?2.4:2.5,lx=Math.max(w/2+8,Math.min(W-w/2-8,o.x)),ly=Math.max(h/2+8,Math.min(H-h/2-8,m&&p?o.y-20:o.y));g.save();rr(g,lx-w/2,ly-h/2,w,h,16);g.save();g.clip();g.translate(lx,ly);g.scale(z,z);g.translate(-o.x,-o.y);g.fillStyle='#000';g.fillRect(-W,-H,3*W,3*H);scene(g);g.restore();rr(g,lx-w/2,ly-h/2,w,h,16);g.strokeStyle='#FF8000';g.lineWidth=3;g.stroke();g.restore()}
  if(over&&p&&!touch)wijzer()}
function wijzer(){var c=S.tool,w=dk();g.save();
  if(c==='pen'||c==='laser'||c==='vormen'){g.beginPath();g.arc(p.x,p.y,Math.max(2.5,(c==='laser'?9:w)/2),0,7);g.fillStyle=kl();g.fill();g.strokeStyle='rgba(255,255,255,.9)';g.lineWidth=1;g.stroke()}
  else if(c==='markeer'){var h=mw(w),n=Math.max(3,h*.24);rr(g,p.x-n/2,p.y-h/2,n,h,n/2);g.globalAlpha=.5;g.fillStyle=kl();g.fill();g.globalAlpha=1;g.strokeStyle='rgba(0,0,0,.45)';g.lineWidth=1;g.stroke()}
  else if(c==='gum'){g.beginPath();g.arc(p.x,p.y,16,0,7);g.fillStyle='rgba(255,255,255,.27)';g.fill();g.strokeStyle='rgba(0,0,0,.65)';g.lineWidth=1.2;g.stroke()}
  else if(c==='stempel'){g.globalAlpha=.6;stempel(g,nieuwStempel(p))}
  g.restore()}
function vraag(){if(!wacht){wacht=true;requestAnimationFrame(teken)}}
/* handelingen */
function bewaar(){var u=oud[L()];u.push({a:lagen[L()].slice(),n:S.next});if(u.length>60)u.shift()}
function erbij(s){bewaar();var a=lagen[L()];a.push(s);if(a.length>250)a.shift()}
function nieuwStempel(q){return{t:'stempel',k:S.stamp,n:S.next,x:q.x,y:q.y,f:mob.matches?30:44}}
function pixel(s){var r=vak(s);r.x=Math.max(0,r.x);r.y=Math.max(0,r.y);r.w=Math.min(W-r.x,r.w);r.h=Math.min(H-r.y,r.h);if(r.w<8||r.h<8)return;
  var c=document.createElement('canvas');c.width=Math.ceil(r.w);c.height=Math.ceil(r.h);var x=c.getContext('2d');x.translate(-r.x,-r.y);onder(x);var d=x.getImageData(0,0,c.width,c.height).data;
  var cel=Math.max(mob.matches?9:14,Math.min(40,Math.round(Math.min(r.w,r.h)/5))),nx=Math.max(1,Math.floor(c.width/cel)),ny=Math.max(1,Math.floor(c.height/cel)),o=document.createElement('canvas');o.width=nx;o.height=ny;var oc=o.getContext('2d');
  for(var j=0;j<ny;j++)for(var i=0;i<nx;i++){var x0=Math.floor(i*c.width/nx),x1=Math.floor((i+1)*c.width/nx),y0=Math.floor(j*c.height/ny),y1=Math.floor((j+1)*c.height/ny),R=0,G=0,B=0,n=0;for(var yy=y0;yy<y1;yy++)for(var xx=x0;xx<x1;xx++){var q=(yy*c.width+xx)*4;R+=d[q];G+=d[q+1];B+=d[q+2];n++}oc.fillStyle='rgb('+[R/n,G/n,B/n].map(Math.round)+')';oc.fillRect(i,j,1,1)}
  erbij({t:'pixel',i:o,x:r.x,y:r.y,bw:r.w,bh:r.h})}
function punten(s){if(s.p)return s.p;var o=[],i,r;if(s.t==='lijn'||s.t==='pijl'){for(i=0;i<=30;i++)o.push({x:s.a.x+(s.b.x-s.a.x)*i/30,y:s.a.y+(s.b.y-s.a.y)*i/30});return o}
  r=vak(s);for(i=0;i<60;i++){if(s.t==='cirkel')o.push({x:r.x+r.w/2+Math.cos(i/9.55)*r.w/2,y:r.y+r.h/2+Math.sin(i/9.55)*r.h/2});else{var u=i%15/15;o.push(i<15?{x:r.x+r.w*u,y:r.y}:i<30?{x:r.x+r.w,y:r.y+r.h*u}:i<45?{x:r.x+r.w*(1-u),y:r.y+r.h}:{x:r.x,y:r.y+r.h*(1-u)})}}return o}
function raak(s,q){if(s.t==='stempel')return Math.hypot(s.x-q.x,s.y-q.y)<s.f/2+14;if(s.t==='tekst')return q.x>s.x-14&&q.x<s.x+s.b+14&&Math.abs(q.y-s.y)<s.f*.7+14;if(s.t==='pixel')return q.x>s.x&&q.x<s.x+s.bw&&q.y>s.y&&q.y<s.y+s.bh;
  var a=punten(s),r=16+(s.t==='markeer'?mw(s.w):s.w)/2;for(var i=0;i<a.length;i++){if(Math.hypot(a[i].x-q.x,a[i].y-q.y)<r)return true;if(i){var A=a[i-1],D=a[i],l=Math.hypot(D.x-A.x,D.y-A.y);if(l>r){var u=Math.max(0,Math.min(1,((q.x-A.x)*(D.x-A.x)+(q.y-A.y)*(D.y-A.y))/(l*l)));if(Math.hypot(A.x+u*(D.x-A.x)-q.x,A.y+u*(D.y-A.y)-q.y)<r)return true}}}return false}
var gumt=false;
function gum(q){var a=lagen[L()],b=a.filter(function(s){return!raak(s,q)});if(b.length<a.length){if(!gumt){bewaar();gumt=true}lagen[L()]=b}}
/* typen */
var tp=null;
function typKlaar(){if(!tp)return;var t=tp;tp=null;typ.classList.remove('open');var s=typ.value.trim();if(s){g.font=t.f+'px Andika,sans-serif';erbij({t:'tekst',s:s,x:t.x,y:t.y,c:t.c,f:t.f,b:g.measureText(s).width,r:rand(t.c)})}typ.value='';typ.blur();vraag()}
function rand(c){var n=parseInt(c.slice(1),16),l=(.299*(n>>16)+.587*(n>>8&255)+.114*(n&255))/255;return l<.2?'#FFFFFF':'#111111'}
function breed(){g.font=tp.f+'px Andika,sans-serif';typ.style.width=Math.min((W-tp.x),g.measureText(typ.value||' ').width+tp.f*.8)*cv.clientWidth/W+'px'}
function typOpen(q){typKlaar();var f=mob.matches?22:34,z=cv.clientWidth/W;tp={x:q.x,y:q.y,c:kl(),f:f};typ.style.cssText='left:'+q.x*z+'px;top:'+(q.y-f*.75)*z+'px;font-size:'+Math.max(16,f*z)+'px;height:'+f*1.5*z+'px;color:'+tp.c+';caret-color:'+tp.c+';paint-order:stroke;-webkit-text-stroke:'+f*z/7.5+'px '+rand(tp.c);typ.value='';typ.classList.add('open');breed();typ.focus({preventScroll:true})}
typ.addEventListener('input',function(){if(tp)breed()});
typ.addEventListener('keydown',function(e){e.stopPropagation();if(e.key==='Enter'||e.key==='Escape'){e.preventDefault();typKlaar()}});
typ.addEventListener('blur',typKlaar);
/* muis en vinger */
function plek(e){var r=cv.getBoundingClientRect();return{x:(e.clientX-r.left)*W/r.width,y:(e.clientY-r.top)*H/r.height}}
cv.addEventListener('pointerdown',function(e){if(e.button||!e.isPrimary)return;dicht();if(S.hid||S.tool==='muis')return;p=plek(e);over=true;var t=S.tool;
  if(t==='tekst'){e.preventDefault();var al=!!tp;typKlaar();if(!al||touch)typOpen(p);return}
  try{cv.setPointerCapture(e.pointerId)}catch(x){}
  if(t==='pen'||t==='markeer'||t==='laser')nu={t:t,c:kl(),w:dk(),p:[p]};
  else if(t==='vormen')nu={t:S.shape,c:kl(),w:dk(),a:p,b:p};
  else if(t==='pixel')nu={t:t,a:p,b:p};
  else if(t==='gum'){gumt=false;nu={t:'gum'};gum(p)}
  else if(t==='stempel'){erbij(nieuwStempel(p));if(S.stamp==='nummer')S.next=S.next%99+1}
  vraag()});
cv.addEventListener('mousedown',function(e){if(S.tool==='tekst')e.preventDefault()});
cv.addEventListener('pointermove',function(e){if(!e.isPrimary)return;var a=e.getCoalescedEvents?e.getCoalescedEvents():[];p=plek(e);over=true;if(nu){if(nu.p)(a.length?a:[e]).forEach(function(x){var q=plek(x),l=nu.p[nu.p.length-1];if(nu.p.length<4000&&Math.hypot(q.x-l.x,q.y-l.y)>1.2)nu.p.push(q)});else if(nu.t==='gum')gum(p);else nu.b=p}if(S.tool!=='muis')vraag()});
function los(e){if(!nu)return;var s=nu;nu=null;if(s.t==='gum'){}else if(s.t==='laser'){s.at=performance.now();lasers.push(s)}else if(s.t==='pixel')pixel(s);else if(s.p||Math.hypot(s.a.x-s.b.x,s.a.y-s.b.y)>4)erbij(s);vraag()}
cv.addEventListener('pointerup',los);cv.addEventListener('pointercancel',los);
cv.addEventListener('pointerleave',function(){over=false;vraag()});
/* werkbalk */
function dicht(){qa('.pop.open').forEach(function(x){x.classList.remove('open')});qa('[aria-expanded=true]').forEach(function(x){x.setAttribute('aria-expanded','false')})}
function open(n,b){var x=q('.pop.'+n),was=x.classList.contains('open');dicht();if(was)return;x.classList.add('open');b.setAttribute('aria-expanded','true');var R=root.getBoundingClientRect(),r=b.getBoundingClientRect(),w=x.offsetWidth;x.style.left=Math.max(6,Math.min(R.width-w-6,r.left-R.left+r.width/2-w/2))+'px';x.style.top=bar.offsetTop+bar.offsetHeight+6+'px'}
function kies(t){typKlaar();S.tool=t;p=null;over=false}
function zeg(t){t=t||(S.hid?'weg':S.tool);tip.innerHTML='<span>'+UITLEG[t]+'</span>'+(PRO[t]?'<span class="text-primary">Pro, free to try for 14 days</span>':'')}
function bij(){
  qa('[data-t]').forEach(function(b){var t=b.dataset.t;b.setAttribute('aria-pressed',t==='bord'?!!S.board:t==='timer'?klok.classList.contains('open'):t===S.tool)});
  qa('[data-s]').forEach(function(b){b.setAttribute('aria-pressed',S.tool==='vormen'&&b.dataset.s===S.shape)});
  qa('[data-z]').forEach(function(b){b.setAttribute('aria-pressed',b.dataset.z===S.stamp)});
  qa('[data-k]').forEach(function(b){b.setAttribute('aria-pressed',KL[b.dataset.k]===kl())});
  qa('[data-d]').forEach(function(b){b.setAttribute('aria-pressed',+b.dataset.d===(S.tool in dik?dik[S.tool]:pen))});
  qa('[data-b]').forEach(function(b){b.setAttribute('aria-pressed',+b.dataset.b===S.board)});
  qa('[data-l]').forEach(function(b){b.setAttribute('aria-pressed',+b.dataset.l===S.lines)});
  qa('.stip').forEach(function(i){i.style.background=kl()});
  var m=q('[data-a=meer]');if(m)m.setAttribute('aria-pressed',['tekst','gum','laser','stempel','focus','loep','pixel'].indexOf(S.tool)>=0);
  bar.classList.toggle('dicht',S.hid);klok.style.visibility=S.hid?'hidden':'';
  root.classList.toggle('rust',S.hid||S.tool==='muis');
  cv.style.cursor=S.hid||S.tool==='muis'||S.tool==='focus'?'default':S.tool==='tekst'?'text':S.tool==='pixel'?'crosshair':'none';
  vraag()}
root.addEventListener('click',function(e){var b=e.target.closest('button');if(!b||!root.contains(b))return;var d=b.dataset;
  if(d.a==='logo'){typKlaar();dicht();S.hid=!S.hid;nu=null;b.setAttribute('aria-label',S.hid?'Show NexusPen':'Hide everything');zeg()}
  else if(d.t){var t=d.t;if(t==='bord'){typKlaar();if(!S.board){S.board=S.laatst||1;zeg('bord');open('bd',b.offsetParent&&!b.closest('.pop')?b:q('[data-a=meer]'))}else{dicht();S.laatst=S.board;S.board=0;zeg()}}
    else if(t==='timer'){dicht();var aan=klok.classList.toggle('open');if(!aan)stop();zeg(aan?'timer':'')}
    else{kies(t);if(t==='vormen')open('vm',b);else if(t==='stempel')open('st',b.closest('.pop')?q('[data-a=meer]'):b);else dicht();zeg()}}
  else if(d.a==='meer')open('meer',b);
  else if(d.a==='kleur')open('kl',b);
  else if(d.a==='undo'){typKlaar();dicht();var u=oud[L()].pop();if(u){lagen[L()]=u.a;S.next=u.n}}
  else if(d.a==='wis'){typKlaar();dicht();if(lagen[L()].length){bewaar();lagen[L()]=[];S.next=1}}
  else if(d.s){S.shape=d.s;dicht()}
  else if(d.z){S.stamp=d.z;dicht()}
  else if(d.k){if(S.tool in kleur)kleur[S.tool]=+d.k;else cur=+d.k}
  else if(d.d){if(S.tool in dik)dik[S.tool]=+d.d;else pen=+d.d}
  else if(d.b){S.board=+d.b}
  else if(d.l){S.lines=+d.l}
  else if(d.c)klokje(d.c);
  bij()});
document.addEventListener('pointerdown',function(e){if(!root.contains(e.target))dicht()});
document.addEventListener('keydown',function(e){if(!root.contains(document.activeElement)&&!over)return;if(/INPUT|TEXTAREA/.test(e.target.tagName))return;if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='z'&&!e.shiftKey){e.preventDefault();var u=oud[L()].pop();if(u){lagen[L()]=u.a;S.next=u.n}vraag()}else if(e.key==='Escape')dicht()});
/* timer */
var tk={set:300,left:300,run:0,end:0};
function toon(){var s=Math.max(0,Math.ceil(tk.left));klok.querySelector('b').textContent=('0'+Math.floor(s/60)).slice(-2)+':'+('0'+s%60).slice(-2);klok.classList.toggle('klaar',tk.left<=0);var b=klok.querySelector('.start');b.classList.toggle('loopt',!!tk.run);b.setAttribute('aria-label',tk.run?'Pause':'Start');b.children[0].style.display=tk.run?'none':'';b.children[1].style.display=tk.run?'':'none'}
function stop(){clearInterval(tk.run);tk.run=0;toon()}
function start(){if(tk.left<=0)tk.left=tk.set;tk.end=performance.now()+tk.left*1000;tk.run=setInterval(function(){tk.left=(tk.end-performance.now())/1000;if(tk.left<=0){tk.left=0;stop()}toon()},200);toon()}
function klokje(c){if(c==='start')tk.run?stop():start();else if(c==='reset'){stop();tk.left=tk.set;toon()}else if(c==='dicht'){stop();klok.classList.remove('open');zeg()}else{stop();tk.set=c[0]==='+'||c[0]==='-'?Math.max(60,Math.min(5940,tk.set+60*c)):60*c;tk.left=tk.set;toon()}}
/* maat */
function maat(){var m=mob.matches,w=cv.clientWidth;if(!w)return;var nw=m?343:1120,nh=m?420:630;if(nw!==W||!img.src){W=nw;H=nh;lagen=[[],[]];oud=[[],[]];ready=false;img=new Image();img.onload=function(){ready=true;vraag()};img.src=root.dataset[m?'m':'d']}
  var dpr=Math.min(3,Math.max(1,window.devicePixelRatio||1));k=Math.max(1,w*dpr/W);cv.width=Math.round(W*k);cv.height=Math.round(H*k);teken()}
var klaar=false;function begin(){if(klaar)return;klaar=true;maat();new ResizeObserver(function(){typKlaar();dicht();maat()}).observe(root);if(document.fonts&&document.fonts.load)document.fonts.load('30px Andika').catch(function(){});toon();zeg();bij()}
if('IntersectionObserver' in window)new IntersectionObserver(function(a,o){if(a.some(function(x){return x.isIntersecting})){o.disconnect();begin()}},{rootMargin:'600px'}).observe(root);else begin();
})();
