// Reproduce with "node analysis/compare.mjs" from the repository root.
import fs from 'node:fs';
import {validate} from '../web/model.js';
const rows=validate(JSON.parse(fs.readFileSync('data/draws.json')).draws).slice(0,1256);
const n=rows.length, trials=100000;
const sx=Math.sqrt(897), sy=Math.sqrt(6*23/45*22/45*39/44);
const xs=new Int32Array(n),ys=new Int32Array(n),freq=new Int32Array(46);
const bins=new Int32Array(512*512);
const offset=256*512+256;
const names=['maxRadius','gyration','occupied','elongation','reversal','energy','frequency'];
function summary(tag) {
  let x=0,y=0,px=0,py=0,X=0,Y=0,XX=0,YY=0,XY=0,max=0,cells=0,turns=0,energy=0;
  for(let i=0;i<n;i++){
    const dx=xs[i]/sx,dy=ys[i]/(45*sy);
    turns+=+(px*dx+py*dy<0);px=dx;py=dy;
    energy+=dx*dx+dy*dy;
    x+=xs[i];y+=ys[i];
    const u=x/sx,v=y/(45*sy);
    X+=u;Y+=v;XX+=u*u;YY+=v*v;XY+=u*v;
    max=Math.max(max,u*u+v*v);
    // 2-by-2 bins anchored at the origin, in standardized coordinates.
    const col=Math.round(u/2),row=Math.round(v/2);
    if(Math.abs(col)>255 || Math.abs(row)>255)throw Error('grid overflow');
    const k=offset+row*512+col;
    if(bins[k]!==tag){cells++;bins[k]=tag;}
  }
  const a=XX/n-(X/n)**2,b=YY/n-(Y/n)**2,c=XY/n-X*Y/n/n;
  const avg=6*n/45;
  let chi=0;for(let i=1;i<=45;i++)chi+=(freq[i]-avg)**2/avg;
  return [Math.sqrt(max),Math.sqrt(a+b),cells,Math.sqrt((a-b)**2+4*c*c)/(a+b),turns/(n-1),energy/n,chi];
}
for(let i=0;i<n;i++){
  xs[i]=-138;ys[i]=-138;
  for(const v of rows[i][2]){xs[i]+=v;ys[i]+=45*(v%2);freq[v]++;}
}
const actual=summary(-1),origX=xs.slice(),origY=ys.slice();
const seeds=[20261229,859829,2731001,624273];
let [a,b,c,d]=seeds;
function rot(x,k){return (x<<k)|(x>>>(32-k));}
function next(){ // xoshiro128**
  const r=Math.imul(rot(Math.imul(b,5),7),9)>>>0,t=b<<9;
  c^=a;d^=b;b^=c;a^=d;c^=t;d=rot(d,11);return r;
}
const limits=Array.from({length:n+1},(_,i)=>Math.floor(2**32/i)*i);
function below(size){let r;do{r=next();}while(r>=limits[size]);return r%size;}
const pool=Int32Array.from({length:45},(_,i)=>i+1);
function simulate(shuffle){
  const matrix=names.slice(0,shuffle?5:7).map(()=>new Float64Array(trials));
  for(let t=1;t<=trials;t++){
    if(shuffle){
      xs.set(origX);ys.set(origY);
      for(let i=n-1;i>0;i--){
        const j=below(i+1),u=xs[i],v=ys[i];xs[i]=xs[j];ys[i]=ys[j];xs[j]=u;ys[j]=v;
      }
    }else{
      freq.fill(0);
      for(let i=0;i<n;i++){
        let sum=-138,odd=-138;
        for(let k=0;k<6;k++){
          const j=k+below(45-k),num=pool[j];
          pool[j]=pool[k];pool[k]=num;
          sum+=num;odd+=45*(num&1);freq[num]++;
        }
        xs[i]=sum;ys[i]=odd;
      }
    }
    const m=summary(shuffle?t+trials:t);
    for(let k=0;k<matrix.length;k++)matrix[k][t-1]=m[k];
  }
  const results={};
  matrix.forEach((arr,i)=>{
    arr.sort();
    const tol=1e-9,lo=arr.filter(v=>v<=actual[i]+tol).length,hi=arr.filter(v=>v>=actual[i]-tol).length;
    const p=Math.min(1,2*(Math.min(lo,hi)+1)/(trials+1));
    results[names[i]]={observed:actual[i],median:(arr[trials/2-1]+arr[trials/2])/2,q025:arr[2499],q975:arr[97499],lo,hi,p,adjusted:Math.min(1,p*12)};
  });
  console.table(results);
  return results;
}
const fair=simulate(false),shuffled=simulate(true);
fs.writeFileSync('analysis/results.json',JSON.stringify({n,trials,seeds,fair,shuffled},null,2)+'\n');
