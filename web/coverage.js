// Count all losing outcomes exactly. For each pair store the third balls that
// would complete a winning triple, split into two 32-bit masks for numbers 1..45.
function bits(x) {
  x-=(x>>>1)&0x55555555;
  x=(x&0x33333333)+((x>>>2)&0x33333333);
  return (((x+(x>>>4))&0x0f0f0f0f)*0x01010101)>>>24;
}
export function countWins(tickets){
  const low=new Uint32Array(45*45), high=new Uint32Array(45*45);
  for(const row of tickets){
    let l=0,h=0;
    for(const x of row) if(x<=32) l|=1<<(x-1); else h|=1<<(x-33);
    for(const a of row) for(const b of row) if(a<b){
      const at=(a-1)*45+b-1;
      low[at]|=l; high[at]|=h;
    }
  }
  const prefix=new Uint16Array(5);
  function miss(depth,start,l,h){
    if(depth===5){
      const lo=start>=32 ? 0 : (-1<<start);
      const hi=(0x1fff<<Math.max(0,start-32))&0x1fff;
      return bits(lo&~l)+bits(hi&~h);
    }
    let n=0;
    for(let i=start;i<=39+depth;i++){
      if((i<32 ? l:h)&(1<<(i%32))) continue;
      let left=l,right=h;
      for(let j=0;j<depth;j++){
        const pair=prefix[j]+i;
        left|=low[pair];right|=high[pair];
      }
      prefix[depth]=i*45;
      n+=miss(depth+1,i+1,left,right);
    }
    return n;
  }
  return 8145060-miss(0,0,0,0);
}
