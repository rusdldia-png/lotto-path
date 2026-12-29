import {path} from './model.js';

// The reference follows the original 3D view's seeded 6/45 draw.
export function examplePath(count,seed=325159263){
  function below(n){
    const limit=Math.floor(4294967296/n)*n;
    do {seed^=seed<<13;seed^=seed>>>17;seed^=seed<<5;} while((seed>>>0)>=limit);
    return (seed>>>0)%n;
  }
  const rows=[];
  for(let i=0;i<count;i++){
    const pool=Array.from({length:45},(_,j)=>j+1);
    for(let j=0;j<6;j++){
      const k=j+below(45-j);
      [pool[j],pool[k]]=[pool[k],pool[j]];
    }
    rows.push([i+1,'',pool.slice(0,6)]);
  }
  return path(rows);
}

export function shape(s){
  const hits=new Int32Array(s.length),cells=new Set();
  let far=1,peak=1,max=-1;
  for(let i=1;i<s.length;i++){
    const {x,y}=s[i],d=Math.hypot(x,y);
    if(d>max+1e-10){far=i;max=d;}
    cells.add(Math.round(x/2)+','+Math.round(y/2));
    for(let j=1;j<i;j++){
      if((x-s[j].x)**2+(y-s[j].y)**2<=1+1e-10){hits[i]++;hits[j]++;}
    }
  }
  for(let i=2;i<s.length;i++) if(hits[i]>hits[peak])peak=i;
  return {far,peak,max,neighbors:hits[peak],cells:cells.size};
}

// Test a local next-step estimate. Never include an unknown step at or after i.
export function dotState(s,i=s.length-1){
  const cur=s[i],near=[];
  let x=0,y=0;
  for(let j=1;j<i;j++){
    if((s[j].x-cur.x)**2+(s[j].y-cur.y)**2>1+1e-10)continue;
    near.push(j);
    x+=s[j+1].x-s[j].x;y+=s[j+1].y-s[j].y;
  }
  if(!near.length)return {...cur,near};
  // 10 is an experimental smoothing weight. weights() still caps the tilt at 0.35.
  return {x:(10*cur.x*cur.rate-x)/(10+near.length),
          y:(10*cur.y*cur.rate-y)/(10+near.length), rate:1,near};
}

function panel(s,stats,ox,oy,scale,real){
  const point=(p)=>[(ox+p.x*scale).toFixed(2),(oy-p.y*scale).toFixed(2)];
  const parts=[], color=real?'#76e7cc':'#96b9f7';
  const group=Math.ceil((s.length-1)/8);
  for(let i=0;i<s.length-1;i+=group){
    const coords=s.slice(i,i+group+1).map(point).join(' ');
    parts.push('<polyline class="trace" stroke="'+color+'" opacity="'+(.35+.65*i/(s.length-1))+'" points="'+coords+'"/>');
  }
  const dot=(i,r,c,txt)=>{
    const [x,y]=point(s[i]);
    return '<circle cx="'+x+'" cy="'+y+'" r="'+r+'" fill="'+c+'" stroke="#112a33" stroke-width="1"><title>'+txt+'</title></circle>';
  };
  const pathDots=s.slice(1).map(p=>{const [x,y]=point(p);return 'M'+x+' '+y+'h.02';}).join('');
  parts.push('<path d="'+pathDots+'" stroke="'+color+'" stroke-linecap="round" stroke-width="1.35"/>');
  parts.push(dot(0,3.2,'#fff','시작'));
  if(stats.neighbors)parts.push(dot(stats.peak,4.2,'#dbabff','밀집점'));
  parts.push(dot(stats.far,4.2,'#ff9e78','최대 이탈'));
  parts.push(dot(s.length-1,4,'#c7fc75','마지막'));
  return parts.join('');
}

export function paint(graph,s,stats,ref,refStats,pair,replay){
  const all=pair?s.concat(ref):s;
  const xs=all.map(p=>p.x),ys=all.map(p=>p.y);
  const lo=Math.min(...xs),hi=Math.max(...xs),bottom=Math.min(...ys),top=Math.max(...ys);
  const width=pair?180:360;
  const scale=Math.min((width-20)/Math.max(1,hi-lo),146/Math.max(1,top-bottom));
  const ox=width/2-scale*(hi+lo)/2, oy=86+scale*(top+bottom)/2;
  const label=(x,t)=>'<text x="'+x+'" y="188" text-anchor="middle" font-size="12" font-weight="600" fill="#f2f7f7">'+t+'</text>';
  graph.innerHTML=panel(s,stats,ox,oy,scale,true)+label(width/2,'실제 · 최대 '+stats.max.toFixed(2))+
    (pair?'<path d="M180 6v187" stroke="#35515d"/>'+panel(ref,refStats,ox+180,oy,scale,false)+label(270,'무작위 · 최대 '+refStats.max.toFixed(2)):'');
  if(replay && !matchMedia('(prefers-reduced-motion: reduce)').matches){
    graph.querySelectorAll('.trace').forEach((line,i)=>{
      const len=line.getTotalLength();
      if(len>0)line.animate([{strokeDasharray:len+' '+len,strokeDashoffset:len},{strokeDasharray:len+' '+len,strokeDashoffset:0}],
        {duration:200,delay:(i%8)*190,fill:'backwards'});
    });
    graph.querySelectorAll('path[stroke-linecap],circle').forEach(e=>e.animate([{opacity:0},{opacity:0,offset:.9},{opacity:1}],{duration:1600}));
  }
}
