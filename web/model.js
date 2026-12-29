export const total = 8145060, winning = 194130;
const nums = Array.from({length:45}, (_,i)=>i+1);
const sdX = Math.sqrt(897), meanY = 6*23/45, sdY = Math.sqrt(6*23/45*22/45*39/44);
export const dayOf = n => new Date(Date.UTC(2002,11,7 + 7*(n-1))).toISOString().slice(0,10);
export function validate(rows, previous=[]) {
  if (!Array.isArray(rows) || !rows.length || rows.length < previous.length) throw Error('누락된 회차');
  rows.forEach((row,i)=>{
    const [n,date,main,bonus] = row, balls = [...main,bonus];
    if (n!==i+1 || date!==dayOf(n) || main.length!==6 || new Set(balls).size!==7 ||
        balls.some(x=>!Number.isInteger(x) || x<1 || x>45) || main.some((v,j)=>j && v<=main[j-1]) ||
        (i<previous.length && JSON.stringify(previous[i])!==JSON.stringify(row))) throw Error('기록 불일치');
  });
  return rows;
}

export function path(rows) {
  let x=0,y=0,toward=0,r2=0;
  const out=[{x,y,rate:0}];
  for(const [,,balls] of rows){
    const dx=(balls.reduce((s,v)=>s+v,0)-138)/sdX;
    const dy=(balls.filter(v=>v%2).length-meanY)/sdY;
    toward-=x*dx+y*dy;
    r2+=x*x+y*y;
    x+=dx; y+=dy;
    out.push({x,y,rate:r2 ? Math.max(0,toward/r2) : 0});
  }
  return out;
}
function weights({x,y,rate}) {
  const size = Math.sqrt(x*x+y*y)*rate;
  const r = size>.35 ? rate*.35/size : rate;
  return nums.map(v=>Math.exp(-r*(x*(v-23)/sdX + y*(v%2-meanY/6)/sdY)));
}
function add(a,w){ for(let j=6;j>0;j--) a[j]+=a[j-1]*w; }
const empty=()=>[1,0,0,0,0,0,0];
function suffix(w){
  const t = Array(w.length+1);
  t[w.length]=empty();
  for(let i=w.length-1;i>=0;i--){t[i]=t[i+1].slice(); add(t[i],w[i]);}
  return t;
}
const limit=4294967296;
function pick(pool,w,t,next) {
  if(!w){
    const a=pool.slice();
    for(let i=0;i<6;i++){
      const size=a.length-i, cutoff=Math.floor(limit/size)*size;
      let word;
      do {word=next();} while(word>=cutoff);
      const j=i+word%size;
      [a[i],a[j]]=[a[j],a[i]];
    }
    return a.slice(0,6).sort((a,b)=>a-b);
  }
  const a=[];
  for(let i=0;i<pool.length && a.length<6;i++){
    const left=6-a.length;
    if(left===pool.length-i || next()/limit < w[i]*t[i+1][left-1]/t[i][left]) a.push(pool[i]);
  }
  return a;
}
export function tickets(state,count,spread=false,randomWord){
  if(!Number.isInteger(count) || count<1 || count>100 || (spread && count>7)) throw Error('게임 수 범위');
  const words=new Uint32Array(256);
  let cursor=words.length;
  const next=randomWord || (()=>{
    if(cursor===words.length){ crypto.getRandomValues(words); cursor=0; }
    return words[cursor++];
  });
  const all=state ? weights(state) : null, rows=[], seen=new Set();
  let pool=nums,w=all,t=w && suffix(w);
  while(rows.length<count){
    const row=pick(pool,w,t,next), key=row.join(',');
    if(seen.has(key)) continue;
    rows.push(row); seen.add(key);
    if(spread && rows.length<count){
      pool=pool.filter(v=>!row.includes(v));
      if(all){ w=pool.map(n=>all[n-1]); t=suffix(w); }
    }
  }
  return rows;
}

// Probability mass over all six-ball subsets, with the path frozen BEFORE each draw.
export function backtest(rows,states){
  let p=0;
  rows.forEach(([,,balls],i)=>{
    const yes=empty(),no=empty();
    weights(states[i]).forEach((w,j)=>add(balls.includes(j+1)?yes:no,w));
    const mass=yes.map((v,k)=>v*no[6-k]);
    p+=mass.slice(3).reduce((a,b)=>a+b)/mass.reduce((a,b)=>a+b);
  });
  return p/rows.length;
}
export function randomCoverage(count){
  let miss=1;
  for(let i=0;i<count;i++) miss*=(total-winning-i)/(total-i);
  return 1-miss;
}
export function disjointCoverage(count){
  if(!Number.isInteger(count) || count<1 || count>7) throw Error('분산 범위');
  return (count*winning - count*(count-1)/2*400) / total;
}
