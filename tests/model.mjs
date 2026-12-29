import {readFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {total,winning,path,validate,backtest,tickets,randomCoverage,disjointCoverage} from '../web/model.js';
import {countWins} from '../web/coverage.js';
import {shape,examplePath,dotState} from '../web/shape.js';
const rows=validate(JSON.parse(readFileSync(new URL('../data/draws.json',import.meta.url))).draws);
const frozen=rows.slice(0,1256),states=path(frozen);
assert.deepEqual(frozen.at(-1),[1256,'2026-12-26',[9,10,15,21,23,40],28]);
assert.ok(Math.abs(backtest(frozen,states)-0.023892769563508)<1e-12);
const profile=shape(states),adjusted=states.map((s,i)=>dotState(states,i));
assert.deepEqual([profile.far,profile.peak,profile.neighbors,profile.cells],[1115,34,31,166]);
assert.deepEqual(adjusted.at(-1).near,[1093,1164,1175]);
assert.ok(Math.abs(shape(examplePath(1256)).max-41.79922281419)<1e-9);
assert.ok(Math.abs(backtest(frozen,adjusted)-0.0238851584213913)<1e-12);
assert.deepEqual(dotState(states.slice(0,900)),adjusted[899]);
assert.equal(new Set(tickets(adjusted.at(-1),5,true).flat()).size,30);
assert.equal(countWins([]),0);
assert.equal(countWins([[1,2,3,4,5,6]]),winning);
assert.equal(countWins([[1,2,3,4,5,6],[1,2,3,4,5,6]]),winning);
assert.ok(Math.abs(randomCoverage(5)-0.11362357327424643)<1e-12);
assert.equal(Math.round(disjointCoverage(5)*total),966650);
assert.throws(()=>validate(rows.slice(1)));
assert.throws(()=>tickets(null,8,true));
for (const state of [null,states.at(-1)]) {
  for (let n=1;n<=7;n++){
    const list=tickets(state,n,true);
    assert.equal(new Set(list.flat()).size,n*6);
    assert.equal(countWins(list),Math.round(disjointCoverage(n)*total));
  }
  const list=tickets(state,100);
  assert.equal(new Set(list.map(nums=>nums.join(','))).size,100);
  assert.ok(list.every(t=>t.length===6 && t.every((v,i)=>v>=1 && v<=45 && (!i || v>t[i-1]))));
}
// Cross-check the bitmask counter against direct enumeration for overlapping games.
const sample=[[1,5,17,21,36,41],[1,5,8,21,30,41],[1,2,4,8,16,32],[32,33,37,39,44,45],[3,5,17,25,34,44]];
const flags=sample.map(row=>Array.from({length:46},(_,v)=>Number(row.includes(v))));
let wins=0,draws=0;
for(let a=1;a<=40;a++) for(let b=a+1;b<=41;b++) for(let c=b+1;c<=42;c++)
for(let d=c+1;d<=43;d++) for(let e=d+1;e<=44;e++) for(let f=e+1;f<=45;f++) {
  draws++;
  for(const m of flags) if(m[a]+m[b]+m[c]+m[d]+m[e]+m[f]>=3){wins++;break;}
}
assert.equal(draws,total);
assert.equal(wins,countWins(sample));
console.log('PASS | 8,145,060 draws, 1–7 disjoint tickets, overlapping tickets, data, weights and history.');
