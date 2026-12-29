import {total,winning,path,validate,backtest,tickets,randomCoverage,disjointCoverage} from './model.js';
const el=id=>document.getElementById(id);
const fmt=n=>n.toLocaleString('ko-KR');
const pct=n=>(100*n).toFixed(4)+'%';
const delta=n=>(n>0?'+':'')+(100*n).toFixed(4)+'%p';
const word=n=>String(n).padStart(2,'0');
const cache='lotto-path-v1-draws';
let data=[], first=1,last=0,states,weighted=true, result=[],job=0,worker,animation;
function announce(message){
  el('notice').hidden=!message;el('notice').textContent=message;
}
function drawChart(replay=false){
  const graph=el('graph');
  const xx=states.map(p=>p.x), yy=states.map(p=>p.y);
  const xMin=Math.min(...xx),yMin=Math.min(...yy);
  const dx=Math.max(1,Math.max(...xx)-xMin),dy=Math.max(1,Math.max(...yy)-yMin);
  const x=v=>+(18+324*(v-xMin)/dx).toFixed(2);
  const y=v=>+(184-168*(v-yMin)/dy).toFixed(2);
  const end=states[states.length-1],a=x(0),b=y(0);
  const parts=['<path d="M0 '+b+'H360 M'+a+' 0V200" stroke="#61808b" stroke-dasharray="4 4"/>'];
  const colors=['#5484ab','#569ec2','#4db5bf','#51cbb3','#68dcb4','#98e99f','#bbf67d','#cdfc71'];
  const group=Math.ceil((states.length-1)/colors.length);
  for(let i=0;i<states.length-1;i+=group){
    const coords=states.slice(i,i+group+1).map(p=>x(p.x)+','+y(p.y)).join(' ');
    parts.push('<polyline class="trace" stroke="'+colors[Math.floor(i/group)]+'" points="'+coords+'"/>');
  }
  parts.push('<circle cx="'+a+'" cy="'+b+'" r="4.4" fill="white" stroke="#142732" stroke-width="2"/>');
  parts.push('<g id="endpoint" transform="translate('+x(end.x)+','+y(end.y)+')"><circle r="12" fill="#c7fc75" opacity=".24"/><circle r="6" stroke="#142732" stroke-width="2" fill="#c7fc75"/></g>');
  graph.innerHTML=parts.join('');
  if(animation) clearTimeout(animation);
  if(replay && !matchMedia('(prefers-reduced-motion: reduce)').matches){
    const lines=graph.querySelectorAll('.trace');
    lines.forEach((line,i)=>{
      const len=line.getTotalLength();
      if(len>0) line.animate([{strokeDasharray:len+' '+len,strokeDashoffset:len},{strokeDasharray:len+' '+len,strokeDashoffset:0}],
        {duration:200,delay:i*190,fill:'backwards'});
    });
    el('endpoint').style.opacity=0;
    animation=setTimeout(()=>{el('endpoint').style.opacity=1;},lines.length*190);
  }
  el('range').textContent=fmt(first)+'~'+fmt(last)+'회 누적 경로';
  const bias=[];
  if(Math.abs(end.x)>1e-9) bias.push(end.x>0?'작은 수':'큰 수');
  if(Math.abs(end.y)>1e-9) bias.push(end.y>0?'짝수':'홀수');
  el('direction').textContent=!weighted?'균등 무작위는 그림과 관계없이 모든 조합을 같은 확률로 뽑아요.':
    end.rate && bias.length?'이 구간에서는 '+bias.join('와 ')+'에 조금 더 가중치를 줍니다.':'이 구간에서는 모든 조합의 가중치가 같습니다.';
}
function setRange(start,stop){
  first=start;last=stop;
  el('first').value=start;el('last').value=stop;
  states=path(data.slice(first-1,last));
  drawChart();
}
function useData(rows){
  const follow=last===data.length;
  data=rows;
  el('first').max=el('last').max=data.length;
  el('latest').textContent='동행복권 '+fmt(data.length)+'회까지  ·  '+data[data.length-1][1].replaceAll('-','.');
  setRange(first,follow?data.length:last);
  const p=backtest(data,first===1&&last===data.length?states:path(data));
  el('backtest').textContent='1~'+fmt(data.length)+'회 전체에서 경로 추천 '+pct(p)+', 균등 추첨 '+pct(winning/total)+'로 차이는 '+delta(p-winning/total)+'입니다.';
}
function countChanged(){
  const n=el('count').valueAsNumber;
  const valid=Number.isInteger(n)&&n>=1&&n<=100;
  el('minus').disabled=n<=1;el('plus').disabled=n>=100;
  el('spread').disabled=!valid||n<2||n>7;
  if(el('spread').disabled) el('spread').checked=false;
  el('draw').textContent=valid?n+'게임 뽑기':'번호 뽑기';
  el('jackpot').textContent=valid?n+'게임 1등 확률  '+(100*n/total).toFixed(8)+'%  ·  한 게임의 '+n+'배':'1~100 사이의 정수를 입력하세요.';
}
function showChance(id,wins){
  if(id!==job) return;
  const p=wins/total,n=result.length;
  el('chance').textContent=pct(p);
  const d=p-randomCoverage(n);
  el('comparison').textContent=n===1?'한 게임은 모든 조합의 확률이 같습니다.':
    '무작위 '+n+'게임 평균 '+pct(randomCoverage(n))+' 대비 '+delta(d)+'.';
}
async function fallback(id,rows) {
  if(id!==job) return;
  const {countWins}=await import('./coverage.js');
  showChance(id,countWins(rows));
}
function calculate(spread){
  const id=++job, n=result.length;
  el('chance').textContent='계산 중';
  el('comparison').textContent='';
  if(spread || n===1){ showChance(id,Math.round(disjointCoverage(n)*total));return; }
  try{
    if(!worker){
      worker=new Worker(new URL('./worker.js',import.meta.url),{type:'module'});
      worker.onmessage=e=>showChance(e.data.id,e.data.wins);
      worker.onerror=()=>{worker.terminate();worker=null;fallback(job,result);};
    }
    worker.postMessage({id,rows:result});
  }catch{ fallback(id,result); }
}
function generate(){
  const n=el('count').valueAsNumber;
  if(!data.length||!el('drawForm').reportValidity()) return;
  const spread=el('spread').checked&&!el('spread').disabled;
  result=tickets(weighted?states[states.length-1]:null,n,spread);
  el('rows').innerHTML=result.map((row,i)=>'<div class="ticket"><small>'+word(i+1)+'</small>'+
    row.map(v=>'<b class="c'+Math.floor((v-1)/10)+'">'+v+'</b>').join('')+'</div>').join('');
  el('rows').scrollTop=0;
  el('resultTitle').textContent=(weighted?first+'~'+last+'회 경로':'균등 무작위')+(spread?' · 분산':'')+' · '+n+'게임';
  el('backup').hidden=true;
  el('copy').disabled=false;
  el('copy').querySelector('span').textContent='전체 복사';
  calculate(spread);
}
async function copy(text,button,done){
  try{await navigator.clipboard.writeText(text);button.textContent=done;}
  catch{
    el('backup').hidden=false;el('backup').value=text;el('backup').select();
    el('backup').setSelectionRange(0,text.length);
  }
}
async function refresh(){
  const btn=el('refresh');btn.disabled=true;
  announce('동행복권에서 최신 기록을 확인하고 있습니다.');
  const controller=new AbortController(),timer=setTimeout(()=>controller.abort(),12000);
  try{
    const latest=1+Math.floor((Date.now()+9*3600000-Date.UTC(2002,11,7))/604800000);
    const url='https://www.dhlottery.co.kr/lt645/selectPstLt645Info.do?srchStrLtEpsd='+data.length+'&srchEndLtEpsd='+Math.max(latest,data.length);
    const r=await fetch(url,{signal:controller.signal,credentials:'omit',cache:'no-store',referrerPolicy:'no-referrer'});
    if(!r.ok)throw Error();
    const list=(await r.json()).data.list;
    const more=list.map(d=>[Number(d.ltEpsd),String(d.ltRflYmd).replace(/^(\d{4})(\d{2})(\d{2})$/,'$1-$2-$3'),
      [1,2,3,4,5,6].map(i=>Number(d['tm'+i+'WnNo'])).sort((a,b)=>a-b),Number(d.bnsWnNo)]).sort((a,b)=>a[0]-b[0]);
    const full=validate(data.slice(0,-1).concat(more),data);
    if(full.length>Math.max(latest,data.length)) throw Error();
    if(full.length===data.length) announce('공식 기록과 일치합니다. 현재 제'+fmt(data.length)+'회까지 반영되어 있습니다.');
    else{
      useData(full);
      let msg=fmt(full.length)+'회까지 갱신했습니다. 새 기록을 적용하려면 다시 뽑아 주세요.';
      try{localStorage.setItem(cache,JSON.stringify(full));}catch{msg+=' 이 창에서만 유지됩니다.';}
      announce(msg);
    }
  }catch{announce('동행복권에 연결하지 못했습니다. 기존 '+fmt(data.length)+'회까지의 기록을 유지합니다.');}
  finally{clearTimeout(timer);btn.disabled=false;}
}
el('count').oninput=countChanged;
for(const [key,step] of [['minus',-1],['plus',1]]) el(key).onclick=()=>{
  el('count').value=Math.max(1,Math.min(100,Math.trunc(Number(el('count').value)||1)+step));countChanged();
};
for(const id of ['path','uniform']) el(id).onclick=()=>{
  weighted=id==='path';
  el('path').setAttribute('aria-pressed',weighted);el('uniform').setAttribute('aria-pressed',!weighted);
  if(states)drawChart();
};
el('rangeBtn').onclick=()=>{
  const box=el('rangeBox');box.hidden=!box.hidden;el('rangeBtn').setAttribute('aria-expanded',!box.hidden);
  el('first').value=first;el('last').value=last;el('rangeError').textContent='';
};
el('all').onclick=()=>{el('first').value=1;el('last').value=data.length;};
el('apply').onclick=()=>{
  const a=el('first').valueAsNumber,b=el('last').valueAsNumber;
  if(!Number.isInteger(a)||!Number.isInteger(b)||a<1||b>data.length||a>b){
    el('rangeError').textContent='1~'+fmt(data.length)+'회 안에서 시작 회차를 끝 회차 이하로 입력하세요.';return;
  }
  setRange(a,b);el('rangeBtn').click();
};
el('replay').onclick=()=>drawChart(true);
el('drawForm').onsubmit=e=>{e.preventDefault();generate();};
el('copy').onclick=()=>copy(result.map(r=>r.map(word).join(' ')).join('\n'),el('copy').querySelector('span'),'복사 완료');
el('share').onclick=async()=>{
  const url=location.origin+location.pathname;
  if(navigator.share){try{await navigator.share({title:document.title,url});return;}catch(e){if(e.name==='AbortError')return;}}
  await copy(url,el('share'),'링크 복사됨');
};
el('refresh').onclick=refresh;
async function start(){
  countChanged();
  try{
    const r=await fetch('./data/draws.json');
    if(!r.ok)throw Error();
    let rows=validate((await r.json()).draws);
    try{const saved=JSON.parse(localStorage.getItem(cache));if(saved&&saved.length>rows.length)rows=validate(saved,rows);}catch{}
    useData(rows);
    for(const key of ['refresh','rangeBtn','replay','draw'])el(key).disabled=false;
    generate();
  }catch{announce('기록을 불러오지 못했습니다. 인터넷 연결을 확인하고 새로고침해 주세요.');}
}
start();
