// Small games. The panel fetches this file when the Games page is opened for the first time.
// They run on the device only; nothing runs while another page is open. ES5 only, for Safari 9.
window.deckGames=function(h){
'use strict';
var el=h.el, key=h.key, tap=h.tap, box=h.box, now=null, picked=h.load('game')||'ttt', size=300;
var css=el('style');
css.textContent='#games .gb{position:absolute;left:0;right:0;top:0;padding:16px 10px 0;text-align:center;font-size:0;white-space:nowrap}'
+'#games .gb .key{display:inline-block;width:23%;max-width:140px;height:40px;margin:0 1%;border-radius:20px;color:#d9d5cc;font-size:15px;line-height:40px}#games .gb .key.sel{color:#14181d}'
+'#gB{position:absolute;left:50%;-ms-touch-action:none;touch-action:none}#gF{position:absolute;left:24px;right:16px;bottom:16px;height:40px}'
+'#gF span{position:absolute;left:0;right:124px;top:0;font-size:16px;line-height:40px;color:#d9d5cc;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}#gF .key{position:absolute;right:0;top:0;width:112px;height:40px;border-radius:20px;font-size:15px;line-height:40px}'
+'#gB .c{position:absolute;overflow:hidden;border-radius:12%;background:rgba(255,255,255,.07);text-align:center}#gB .c.on{background:rgba(255,255,255,.16)}#gB .c.win{background:var(--s);box-shadow:inset 0 0 0 2px var(--a)}'
+'#gB .c i{position:absolute;top:0;right:0;bottom:0;left:0;background:var(--a)}#gB .c b{position:relative;font-weight:600}#gB .c svg{position:absolute;left:22%;top:22%;width:56%;height:56%;color:var(--a)}#gB .c.gone{opacity:.35}'
+'#gB canvas{display:block;width:100%;height:100%;border-radius:14px;background:rgba(255,255,255,.05)}'
+'@media (max-width:699px),(max-height:660px){#games .gb{padding-top:10px}#games .gb .key{height:36px;border-radius:18px;font-size:13px;line-height:36px}#gF{left:14px;right:10px;bottom:10px;height:36px}#gF span,#gF .key{font-size:13px;line-height:36px}#gF .key{width:92px;height:36px;border-radius:18px}#gF span{right:100px}}';
document.head.appendChild(css);
var bar=el('div','gb'), board=el('div'), foot=el('div'), line=el('span'), again=key('New game'), chips={};
board.id='gB';foot.id='gF';foot.appendChild(line);foot.appendChild(again);box.appendChild(bar);box.appendChild(board);box.appendChild(foot);
function say(t){line.textContent=t}
function best(id,n,low){var b=Number(h.load('best-'+id))||0;if(n&&(!b||(low?n<b:n>b))){b=n;h.save('best-'+id,n)}return b}
// n x n squares; every square knows its place.
function squares(n,fn){
  var l=[],i,c;board.innerHTML='';
  for(i=0;i<n*n;i++){c=el('div','c');board.appendChild(c);l.push(c);if(fn)(function(k){tap(c,function(){fn(k)})})(i)}
  return l;
}
function place(l,n){
  var gap=Math.max(4,Math.round(size*.022)),w=Math.floor((size-gap*(n-1))/n);
  l.forEach(function(c,i){c.style.width=c.style.height=w+'px';c.style.left=i%n*(w+gap)+'px';c.style.top=Math.floor(i/n)*(w+gap)+'px';c.style.lineHeight=w+'px'});
  return w;
}

// ----- tic-tac-toe -----
var LINES=[[0,1,2],[3,4,5],[6,7,8],[0,3,6],[1,4,7],[2,5,8],[0,4,8],[2,4,6]], MARK={X:'M5 5l14 14M19 5L5 19',O:'M12 4.5a7.5 7.5 0 1 0 0 15a7.5 7.5 0 1 0 0-15'};
function ttt(){
  var cells=squares(3,play),b=[],over=false,wait=0,first='X';
  function won(p){return LINES.filter(function(l){return l.every(function(i){return b[i]===p})})[0]}
  function free(){return [0,1,2,3,4,5,6,7,8].filter(function(i){return !b[i]})}
  function finish(p){return free().filter(function(i){b[i]=p;var w=won(p);b[i]='';return w})[0]}
  function put(i,p){
    b[i]=p;cells[i].appendChild(h.draw(MARK[p]));if(p==='O')cells[i].firstChild.style.color='#d9d5cc';
    var w=won(p);
    if(w){over=true;w.forEach(function(k){cells[k].classList.add('win')});h.save('ttt-'+p,(Number(h.load('ttt-'+p))||0)+1)}
    else if(!free().length)over=true;
    say((w?(p==='X'?'You win':'The device wins'):over?'A draw':p==='X'?'…':'Your turn')+'  ·  You '+(Number(h.load('ttt-X'))||0)+' : '+(Number(h.load('ttt-O'))||0)+' Device');
  }
  // Wins and blocks when it can, but lets a move slip now and then, so it can be beaten.
  function answer(){
    wait=0;if(over)return;
    var f=free(),i=finish('O');
    if(i===undefined&&Math.random()<.85)i=finish('X');
    if(i===undefined&&!b[4]&&Math.random()<.7)i=4;
    put(i===undefined?f[Math.floor(Math.random()*f.length)]:i,'O');
  }
  function play(i){if(over||wait||b[i])return;put(i,'X');if(!over)wait=setTimeout(answer,350)}
  function start(){clearTimeout(wait);wait=0;b=['','','','','','','','',''];over=false;cells.forEach(function(c){c.innerHTML='';c.className='c'});say('You are X. Tap a square');if(first==='O')wait=setTimeout(answer,350);first=first==='X'?'O':'X'}
  start();
  return {start:start,fit:function(){place(cells,3)},stop:function(){}};
}

// ----- 2048 -----
function g2048(){
  var cells=squares(4),v,score,over,w=60;
  function add(){var f=[];v.forEach(function(n,i){if(!n)f.push(i)});if(f.length)v[f[Math.floor(Math.random()*f.length)]]=Math.random()<.9?2:4}
  function draw(){
    v.forEach(function(n,i){
      var c=cells[i],p=n?Math.log(n)/Math.LN2:0,b;c.innerHTML='';if(!n)return;
      b=el('i');b.style.opacity=Math.min(1,.06+p*.09);c.appendChild(b);b=el('b','',''+n);b.style.color=p>=6?'#14181d':'#f4f1ea';b.style.fontSize=Math.round(w*(n<100?.42:n<1000?.36:.29))+'px';c.appendChild(b);
    });
    say((over?'No moves left  ·  ':'')+score+' points  ·  Best '+best('2048',score));
  }
  // One row or column, seen from the side it moves to.
  function lineOf(d,k){return [0,1,2,3].map(function(j){return d==='l'?k*4+j:d==='r'?k*4+3-j:d==='u'?j*4+k:(3-j)*4+k})}
  function slide(d,test){
    var moved=false,k,ix,a,out,j;
    for(k=0;k<4;k++){
      ix=lineOf(d,k);a=ix.map(function(i){return v[i]}).filter(Boolean);out=[];
      for(j=0;j<a.length;j++)if(a[j]===a[j+1]){out.push(a[j]*2);if(!test)score+=a[j]*2;j++}else out.push(a[j]);
      while(out.length<4)out.push(0);
      ix.forEach(function(i,n){if(v[i]!==out[n]){moved=true;if(!test)v[i]=out[n]}});
    }
    return moved;
  }
  function keep(){h.save('2048',JSON.stringify({v:v,s:score}))}
  function move(d){if(over||!slide(d))return;add();over=!['l','r','u','d'].some(function(x){return slide(x,true)});draw();keep()}
  function start(){v=[];while(v.length<16)v.push(0);score=0;over=false;add();add();draw();say('Swipe to join equal numbers  ·  Best '+best('2048',0));keep()}
  try{var old=JSON.parse(h.load('2048'));if(old.v.length===16&&old.v.some(Boolean)){v=old.v;score=Number(old.s)||0;over=!['l','r','u','d'].some(function(x){return slide(x,true)})}}catch(e){}
  if(!v)start();
  return {start:start,move:move,fit:function(){w=place(cells,4);draw()},stop:function(){}};
}

// ----- snake -----
function snake(){
  var N=16,c=el('canvas'),g=c.getContext('2d'),body,dir,turns,food,timer=0,over,dots=1,accent;
  board.innerHTML='';board.appendChild(c);
  function score(){return body.length-3}
  function feed(){do{food=[Math.floor(Math.random()*N),Math.floor(Math.random()*N)]}while(body.some(function(p){return p[0]===food[0]&&p[1]===food[1]}))}
  function draw(){
    var s=c.width/N;g.clearRect(0,0,c.width,c.height);
    body.forEach(function(p,i){g.fillStyle=i?accent:'#f4f1ea';g.globalAlpha=over?.4:i?.9:1;g.fillRect(p[0]*s+dots,p[1]*s+dots,s-2*dots,s-2*dots)});
    g.globalAlpha=1;g.fillStyle='#f0705a';g.beginPath();g.arc((food[0]+.5)*s,(food[1]+.5)*s,s*.36,0,7);g.fill();
  }
  function status(t){say(t+score()+' points  ·  Best '+best('snake',score()))}
  function step(){
    var t=turns.shift(),p;if(t)dir=t;
    p=[body[0][0]+dir[0],body[0][1]+dir[1]];
    var eats=p[0]===food[0]&&p[1]===food[1];
    if(p[0]<0||p[1]<0||p[0]>=N||p[1]>=N||body.slice(0,eats?body.length:-1).some(function(q){return q[0]===p[0]&&q[1]===p[1]})){over=true;stop();draw();status('Game over  ·  ');return}
    body.unshift(p);if(eats)feed();else body.pop();
    draw();status('');
  }
  function stop(){clearInterval(timer);timer=0}
  function start(){stop();body=[[8,8],[7,8],[6,8]];dir=[1,0];turns=[];over=false;feed();accent=getComputedStyle(document.documentElement).getPropertyValue('--a').trim()||'#f2b04e';draw();say('Swipe to start  ·  Best '+best('snake',0))}
  function move(d){
    if(over)return;
    var n={l:[-1,0],r:[1,0],u:[0,-1],d:[0,1]}[d],last=turns[turns.length-1]||dir;
    if(n[0]!==-last[0]||n[1]!==-last[1]){if((n[0]!==last[0]||n[1]!==last[1])&&turns.length<2)turns.push(n)}else return;
    if(!timer)timer=setInterval(function(){if(h.active())step();else pause()},170);
  }
  function pause(){if(timer){stop();status('Paused, swipe to go on  ·  ')}}
  start();
  return {start:start,move:move,stop:pause,fit:function(){c.width=c.height=Math.round(size*Math.min(2,window.devicePixelRatio||1)/N)*N;dots=Math.max(1,c.width/N*.05);draw()}};
}

// ----- memory -----
function memory(){
  var PICS=['bright','sleep','files','lock','volume','tools','folder','theme'],cells=squares(4,open),deck,up,moves,left,wait=0;
  function face(i,on){cells[i].innerHTML='';if(on)cells[i].appendChild(h.pic(deck[i]))}
  function status(){say(left?moves+' moves  ·  Best '+(best('memory',0)||'–'):'Done in '+moves+' moves  ·  Best '+best('memory',moves,true))}
  function back(){clearTimeout(wait);wait=0;up.forEach(function(i){face(i,false)});up=[]}
  function open(i){
    if(cells[i].classList.contains('gone')||(!wait&&up.indexOf(i)>=0))return;
    if(wait)back();
    face(i,true);up.push(i);if(up.length<2)return;
    moves++;
    if(deck[up[0]]===deck[up[1]]){up.forEach(function(k){cells[k].classList.add('gone')});up=[];left--}
    else wait=setTimeout(back,900);
    status();
  }
  function start(){
    var i,j,t;clearTimeout(wait);wait=0;up=[];moves=0;left=8;deck=PICS.concat(PICS);
    for(i=15;i>0;i--){j=Math.floor(Math.random()*(i+1));t=deck[i];deck[i]=deck[j];deck[j]=t}
    cells.forEach(function(c,k){c.className='c';face(k,false)});say('Find the pairs  ·  Best '+(best('memory',0)||'–'));
  }
  start();
  return {start:start,fit:function(){place(cells,4)},stop:function(){}};
}

var ALL=[['ttt','Tic-tac-toe',ttt],['2048','2048',g2048],['snake','Snake',snake],['memory','Memory',memory]];
function fit(){
  if(!now||!box.clientWidth)return;
  var top=bar.offsetHeight+10,room=foot.offsetTop-10-top;
  size=Math.floor(Math.min(box.clientWidth-28,room,620));if(size<80)return;
  board.style.width=board.style.height=size+'px';board.style.marginLeft=-size/2+'px';board.style.top=top+Math.max(0,Math.floor((room-size)/2))+'px';
  now.fit();
}
function choose(id){
  var g=ALL.filter(function(a){return a[0]===id})[0]||ALL[0];
  if(now)now.stop();
  picked=g[0];h.save('game',picked);
  ALL.forEach(function(a){chips[a[0]].classList[a[0]===picked?'add':'remove']('sel')});
  now=g[2]();fit();
}
ALL.forEach(function(a){var b=key(a[1]);chips[a[0]]=b;bar.appendChild(b);tap(b,function(){if(picked!==a[0])choose(a[0])})});
tap(again,function(){now.start();fit()});
// A swipe on the board belongs to the game, not to the pages.
var from=null;
function begin(x,y){from=now.move?[x,y]:null}
function drag(x,y){
  if(!from)return;
  var dx=x-from[0],dy=y-from[1];if(Math.max(Math.abs(dx),Math.abs(dy))<24)return;
  from=null;now.move(Math.abs(dx)>Math.abs(dy)?dx<0?'l':'r':dy<0?'u':'d');
}
board.addEventListener('touchstart',function(e){if(now.move)e.stopPropagation();begin(e.touches[0].clientX,e.touches[0].clientY)});
board.addEventListener('touchmove',function(e){
  if(!now.move)return;
  drag(e.touches[0].clientX,e.touches[0].clientY);
  if(!from&&picked==='snake')begin(e.touches[0].clientX,e.touches[0].clientY); // several turns in one stroke
});
board.addEventListener('mousedown',function(e){begin(e.clientX,e.clientY)});
document.addEventListener('mousemove',function(e){if(e.buttons)drag(e.clientX,e.clientY)});
document.addEventListener('keydown',function(e){
  var d={37:'l',38:'u',39:'r',40:'d'}[e.keyCode];
  if(d&&h.active()&&now.move){e.preventDefault();now.move(d)}
});
choose(picked);
return {fit:fit,stop:function(){now.stop()}};
};
